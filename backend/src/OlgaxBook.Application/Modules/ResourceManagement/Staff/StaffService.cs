using System.Text.RegularExpressions;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Application.Modules.ResourceManagement.Staff;

/// <summary>
/// Implements business-scoped staff CRUD, referenced soft-deactivation, public-safe staff
/// listing, and same-business <see cref="IStaffLinkingService"/> (<c>M3-F03</c>).
/// </summary>
public sealed partial class StaffService : IStaffService, IStaffLinkingService
{
    public const int MaxFullNameLength = 200;
    public const int MaxEmailLength = 256;
    public const int MaxPhoneLength = 50;
    public const int MaxJobTitleLength = 150;
    public const int MaxSearchLength = 200;

    private const string StaffNotFoundMessage = "Staff member was not found.";
    private const string StaffNotFoundCode = "STAFF_MEMBER_NOT_FOUND";
    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/staff</c>.
    /// </summary>
    public static readonly SortWhitelist<StaffMember> StaffSortWhitelist =
        SortWhitelist.For<StaffMember>()
            .Add("fullName", staff => staff.FullName)
            .Add("jobTitle", staff => staff.JobTitle)
            .Add("createdAt", staff => staff.CreatedAt)
            .WithDefault("fullName", SortDirection.Asc)
            .WithTieBreaker(staff => staff.Id, SortDirection.Asc)
            .Build();

    private readonly IStaffStore _store;

    public StaffService(IStaffStore store)
    {
        _store = store;
    }

    public async Task<PagedResponse<StaffMemberResponse>> ListAsync(
        Guid businessId,
        ListStaffQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        StaffSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        if (!string.IsNullOrWhiteSpace(query.Search) && query.Search.Trim().Length > MaxSearchLength)
        {
            errors.Add("search", $"Search term must not exceed {MaxSearchLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return await _store.ListAsync(businessId, query, cancellationToken);
    }

    public async Task<StaffMemberResponse> GetByIdAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var staff = await _store.GetByIdAsync(businessId, staffMemberId, cancellationToken);
        if (staff is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return staff;
    }

    public async Task<StaffMemberResponse> CreateAsync(
        Guid businessId,
        CreateStaffMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fullName, email, phone, jobTitle) = ValidateAndNormalize(
            request.FullName,
            request.Email,
            request.Phone,
            request.JobTitle);

        var created = await _store.CreateAsync(
            businessId,
            fullName,
            email,
            phone,
            jobTitle,
            cancellationToken);

        if (created is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        return created;
    }

    public async Task<StaffMemberResponse> UpdateAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fullName, email, phone, jobTitle) = ValidateAndNormalize(
            request.FullName,
            request.Email,
            request.Phone,
            request.JobTitle);

        var updated = await _store.UpdateAsync(
            businessId,
            staffMemberId,
            fullName,
            email,
            phone,
            jobTitle,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return updated;
    }

    public async Task<StaffMemberResponse> UpdateStatusAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updated = await _store.UpdateStatusAsync(
            businessId,
            staffMemberId,
            request.IsActive,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return updated;
    }

    public async Task DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var outcome = await _store.DeleteOrDeactivateAsync(businessId, staffMemberId, cancellationToken);
        if (outcome == DeleteStaffOutcome.NotFound)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }
    }

    public async Task<IReadOnlyList<PublicStaffMemberResponse>> ListPublicActiveAsync(
        Guid businessId,
        Guid? serviceId = null,
        CancellationToken cancellationToken = default)
    {
        var staff = await _store.ListPublicActiveAsync(businessId, serviceId, cancellationToken);
        if (staff is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        return staff;
    }

    public async Task<StaffMemberResponse> LinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw AppValidationException.ForField("userId", "User ID is required.");
        }

        var linked = await _store.LinkUserAsync(businessId, staffMemberId, userId, cancellationToken);
        if (linked is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return linked;
    }

    public async Task<StaffMemberResponse> UnlinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var unlinked = await _store.UnlinkUserAsync(businessId, staffMemberId, cancellationToken);
        if (unlinked is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return unlinked;
    }

    public Task<StaffMemberResponse?> FindByUserIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return Task.FromResult<StaffMemberResponse?>(null);
        }

        return _store.FindByUserIdAsync(businessId, userId, cancellationToken);
    }

    private static (string FullName, string? Email, string? Phone, string? JobTitle) ValidateAndNormalize(
        string? rawFullName,
        string? rawEmail,
        string? rawPhone,
        string? rawJobTitle)
    {
        var errors = new ValidationErrorBuilder();

        errors.ValidateRequiredText(rawFullName, "fullName", "Full name", MaxFullNameLength);

        var normalizedEmail = NormalizeOptionalText(rawEmail);
        if (normalizedEmail is not null)
        {
            if (normalizedEmail.Length > MaxEmailLength)
            {
                errors.Add("email", $"Email address must not exceed {MaxEmailLength} characters.");
            }
            else if (!EmailPattern().IsMatch(normalizedEmail))
            {
                errors.Add("email", "Please provide a valid email address.");
            }
        }

        var normalizedPhone = NormalizeOptionalText(rawPhone);
        if (normalizedPhone is not null && normalizedPhone.Length > MaxPhoneLength)
        {
            errors.Add("phone", $"Phone number must not exceed {MaxPhoneLength} characters.");
        }

        var normalizedJobTitle = NormalizeOptionalText(rawJobTitle);
        if (normalizedJobTitle is not null && normalizedJobTitle.Length > MaxJobTitleLength)
        {
            errors.Add("jobTitle", $"Job title must not exceed {MaxJobTitleLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return (
            rawFullName!.Trim(),
            normalizedEmail,
            normalizedPhone,
            normalizedJobTitle);
    }

    private static string? NormalizeOptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
