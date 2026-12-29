using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Application.Modules.ResourceManagement.Services;

/// <summary>
/// Implements business-scoped service catalog CRUD, referenced soft-deactivation,
/// and public active catalog retrieval (<c>M3-F01</c>).
/// </summary>
public sealed class ServiceCatalogService : IServiceCatalogService
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 2000;
    public const int MaxSearchLength = 200;
    public const decimal MaxPrice = 9_999_999_999.99m;

    private const string ServiceNotFoundMessage = "Service was not found.";
    private const string ServiceNotFoundCode = "SERVICE_NOT_FOUND";
    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/services</c>.
    /// </summary>
    public static readonly SortWhitelist<Service> ServiceSortWhitelist =
        SortWhitelist.For<Service>()
            .Add("name", service => service.Name)
            .Add("durationMinutes", service => service.DurationMinutes)
            .Add("price", service => service.Price)
            .Add("createdAt", service => service.CreatedAt)
            .WithDefault("name", SortDirection.Asc)
            .WithTieBreaker(service => service.Id, SortDirection.Asc)
            .Build();

    private readonly IServiceCatalogStore _store;

    public ServiceCatalogService(IServiceCatalogStore store)
    {
        _store = store;
    }

    public async Task<PagedResponse<ServiceResponse>> ListAsync(
        Guid businessId,
        ListServicesQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        ServiceSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        if (!string.IsNullOrWhiteSpace(query.Search) && query.Search.Trim().Length > MaxSearchLength)
        {
            errors.Add("search", $"Search term must not exceed {MaxSearchLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return await _store.ListAsync(businessId, query, cancellationToken);
    }

    public async Task<ServiceResponse> GetByIdAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default)
    {
        var service = await _store.GetByIdAsync(businessId, serviceId, cancellationToken);
        if (service is null)
        {
            throw new NotFoundException(ServiceNotFoundMessage, ServiceNotFoundCode);
        }

        return service;
    }

    public async Task<ServiceResponse> CreateAsync(
        Guid businessId,
        CreateServiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (name, description, durationMinutes, price) = ValidateAndNormalize(
            request.Name,
            request.Description,
            request.DurationMinutes,
            request.Price);

        var created = await _store.CreateAsync(
            businessId,
            name,
            description,
            durationMinutes,
            price,
            cancellationToken);

        if (created is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        return created;
    }

    public async Task<ServiceResponse> UpdateAsync(
        Guid businessId,
        Guid serviceId,
        UpdateServiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (name, description, durationMinutes, price) = ValidateAndNormalize(
            request.Name,
            request.Description,
            request.DurationMinutes,
            request.Price);

        var updated = await _store.UpdateAsync(
            businessId,
            serviceId,
            name,
            description,
            durationMinutes,
            price,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException(ServiceNotFoundMessage, ServiceNotFoundCode);
        }

        return updated;
    }

    public async Task<ServiceResponse> UpdateStatusAsync(
        Guid businessId,
        Guid serviceId,
        UpdateServiceStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updated = await _store.UpdateStatusAsync(
            businessId,
            serviceId,
            request.IsActive,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException(ServiceNotFoundMessage, ServiceNotFoundCode);
        }

        return updated;
    }

    public async Task DeleteAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default)
    {
        var outcome = await _store.DeleteOrDeactivateAsync(businessId, serviceId, cancellationToken);
        if (outcome == DeleteServiceOutcome.NotFound)
        {
            throw new NotFoundException(ServiceNotFoundMessage, ServiceNotFoundCode);
        }
    }

    public async Task<IReadOnlyList<PublicServiceResponse>> ListPublicActiveAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        var services = await _store.ListPublicActiveAsync(businessId, cancellationToken);
        if (services is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        return services;
    }

    private static (string Name, string? Description, int DurationMinutes, decimal Price) ValidateAndNormalize(
        string? rawName,
        string? rawDescription,
        int durationMinutes,
        decimal price)
    {
        var errors = new ValidationErrorBuilder();

        errors.ValidateRequiredText(rawName, "name", "Service name", MaxNameLength);

        var normalizedDescription = string.IsNullOrWhiteSpace(rawDescription)
            ? null
            : rawDescription.Trim();

        if (normalizedDescription is not null && normalizedDescription.Length > MaxDescriptionLength)
        {
            errors.Add(
                "description",
                $"Description must not exceed {MaxDescriptionLength} characters.");
        }

        errors.ValidatePositive(durationMinutes, "durationMinutes", "Duration");
        errors.ValidateNonNegative(price, "price", "Price");

        if (price > MaxPrice)
        {
            errors.Add("price", $"Price must not exceed {MaxPrice:0.00}.");
        }
        else if (price >= 0m && decimal.Round(price, 2, MidpointRounding.AwayFromZero) != price)
        {
            errors.Add("price", "Price can have at most 2 decimal places.");
        }

        errors.ThrowIfHasErrors();

        return (
            rawName!.Trim(),
            normalizedDescription,
            durationMinutes,
            price);
    }
}
