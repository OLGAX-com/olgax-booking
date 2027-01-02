using System.Text.RegularExpressions;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

/// <summary>
/// Implements business-scoped customer CRUD and deterministic <c>D7</c> guest deduplication.
/// </summary>
public sealed partial class BusinessCustomerService : IBusinessCustomerService
{
    public const int MaxFullNameLength = 200;
    public const int MaxEmailLength = 256;
    public const int MaxPhoneLength = 50;
    public const int MaxNotesLength = 2000;
    public const int MaxSearchLength = 200;

    private const string CustomerNotFoundMessage = "Customer was not found.";
    private const string CustomerNotFoundCode = "CUSTOMER_NOT_FOUND";

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/customers</c>.
    /// </summary>
    public static readonly SortWhitelist<BusinessCustomer> CustomerSortWhitelist =
        SortWhitelist.For<BusinessCustomer>()
            .Add("fullName", customer => customer.FullName)
            .Add("email", customer => customer.Email)
            .Add("createdAt", customer => customer.CreatedAt)
            .WithDefault("fullName", SortDirection.Asc)
            .WithTieBreaker(customer => customer.Id, SortDirection.Asc)
            .Build();

    private readonly IBusinessCustomerStore _store;

    public BusinessCustomerService(IBusinessCustomerStore store)
    {
        _store = store;
    }

    public async Task<PagedResponse<BusinessCustomerResponse>> ListAsync(
        Guid businessId,
        ListCustomersQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        CustomerSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        if (!string.IsNullOrWhiteSpace(query.Search) && query.Search.Trim().Length > MaxSearchLength)
        {
            errors.Add("search", $"Search term must not exceed {MaxSearchLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return await _store.ListAsync(businessId, query, cancellationToken);
    }

    public async Task<BusinessCustomerResponse> GetByIdAsync(
        Guid businessId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        var customer = await _store.GetByIdAsync(businessId, customerId, cancellationToken);
        if (customer is null)
        {
            throw new NotFoundException(CustomerNotFoundMessage, CustomerNotFoundCode);
        }

        return customer;
    }

    public async Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fullName, displayEmail, normalizedEmail, phone, notes) = ValidateAndNormalize(
            request.FullName,
            request.Email,
            request.Phone,
            request.Notes,
            requireEmail: false);

        return await _store.CreateAsync(
            businessId,
            fullName,
            displayEmail,
            normalizedEmail,
            phone,
            notes,
            cancellationToken);
    }

    public async Task<BusinessCustomerResponse> UpdateAsync(
        Guid businessId,
        Guid customerId,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fullName, displayEmail, normalizedEmail, phone, notes) = ValidateAndNormalize(
            request.FullName,
            request.Email,
            request.Phone,
            request.Notes,
            requireEmail: false);

        var updated = await _store.UpdateAsync(
            businessId,
            customerId,
            fullName,
            displayEmail,
            normalizedEmail,
            phone,
            notes,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException(CustomerNotFoundMessage, CustomerNotFoundCode);
        }

        return updated;
    }

    public Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        bool requireEmail,
        CancellationToken cancellationToken = default)
        => ResolveOrCreateCustomerAsync(
            businessId,
            fullName,
            email,
            phone,
            requireEmail,
            linkUserId: null,
            cancellationToken);

    public async Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        bool requireEmail,
        Guid? linkUserId,
        CancellationToken cancellationToken = default)
    {
        var (trimmedFullName, displayEmail, normalizedEmail, normalizedPhone, _) =
            ValidateAndNormalize(fullName, email, phone, rawNotes: null, requireEmail);

        if (normalizedEmail is not null)
        {
            var existing = await _store.FindByNormalizedEmailAsync(
                businessId,
                normalizedEmail,
                cancellationToken);

            // Per D7: reuse existing record without overwriting FullName or Phone.
            if (existing is not null)
            {
                if (linkUserId.HasValue && existing.UserId is null)
                {
                    var linked = await _store.LinkUserIfUnlinkedAsync(
                        businessId,
                        existing.Id,
                        linkUserId.Value,
                        cancellationToken);
                    return linked ?? existing;
                }

                return existing;
            }
        }

        try
        {
            return await _store.CreateAsync(
                businessId,
                trimmedFullName,
                displayEmail,
                normalizedEmail,
                normalizedPhone,
                notes: null,
                linkUserId,
                cancellationToken);
        }
        catch (ConflictException) when (normalizedEmail is not null)
        {
            var concurrentWinner = await _store.FindByNormalizedEmailAsync(
                businessId,
                normalizedEmail,
                cancellationToken);

            if (concurrentWinner is not null)
            {
                if (linkUserId.HasValue && concurrentWinner.UserId is null)
                {
                    var linked = await _store.LinkUserIfUnlinkedAsync(
                        businessId,
                        concurrentWinner.Id,
                        linkUserId.Value,
                        cancellationToken);
                    return linked ?? concurrentWinner;
                }

                return concurrentWinner;
            }

            throw;
        }
    }

    /// <summary>
    /// Canonical <c>D7</c> email normalizer: trims whitespace, converts blank/whitespace to
    /// <see langword="null"/>, and produces a lowercase <c>NormalizedEmail</c> for lookup/uniqueness.
    /// </summary>
    public static (string? DisplayEmail, string? NormalizedEmail) NormalizeEmail(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return (null, null);
        }

        var trimmed = rawEmail.Trim();
        return (trimmed, trimmed.ToLowerInvariant());
    }

    private static (
        string FullName,
        string? DisplayEmail,
        string? NormalizedEmail,
        string? Phone,
        string? Notes) ValidateAndNormalize(
        string? rawFullName,
        string? rawEmail,
        string? rawPhone,
        string? rawNotes,
        bool requireEmail)
    {
        var errors = new ValidationErrorBuilder();

        errors.ValidateRequiredText(rawFullName, "fullName", "Full name", MaxFullNameLength);

        var (displayEmail, normalizedEmail) = NormalizeEmail(rawEmail);
        if (displayEmail is null)
        {
            if (requireEmail)
            {
                errors.Add("email", "Email address is required.");
            }
        }
        else if (displayEmail.Length > MaxEmailLength)
        {
            errors.Add("email", $"Email address must not exceed {MaxEmailLength} characters.");
        }
        else if (!EmailPattern().IsMatch(displayEmail))
        {
            errors.Add("email", "Please provide a valid email address.");
        }

        var normalizedPhone = NormalizeOptionalText(rawPhone);
        if (normalizedPhone is not null && normalizedPhone.Length > MaxPhoneLength)
        {
            errors.Add("phone", $"Phone number must not exceed {MaxPhoneLength} characters.");
        }

        var normalizedNotes = NormalizeOptionalText(rawNotes);
        if (normalizedNotes is not null && normalizedNotes.Length > MaxNotesLength)
        {
            errors.Add("notes", $"Notes must not exceed {MaxNotesLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return (
            rawFullName!.Trim(),
            displayEmail,
            normalizedEmail,
            normalizedPhone,
            normalizedNotes);
    }

    private static string? NormalizeOptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
