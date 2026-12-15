using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.Services;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class ServiceCatalogServiceTests
{
    private sealed class FakeServiceCatalogStore : IServiceCatalogStore
    {
        public ServiceResponse? ExistingService { get; set; }
        public bool BusinessExists { get; set; } = true;
        public string Currency { get; set; } = "LKR";
        public DeleteServiceOutcome DeleteOutcome { get; set; } = DeleteServiceOutcome.HardDeleted;
        public IReadOnlyList<PublicServiceResponse>? PublicServices { get; set; } = [];

        public string? CapturedName { get; private set; }
        public string? CapturedDescription { get; private set; }
        public int? CapturedDurationMinutes { get; private set; }
        public decimal? CapturedPrice { get; private set; }
        public bool? CapturedStatus { get; private set; }

        public Task<PagedResponse<ServiceResponse>> ListAsync(
            Guid businessId,
            ListServicesQuery query,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResponse<ServiceResponse>.Create([], query, 0));

        public Task<ServiceResponse?> GetByIdAsync(
            Guid businessId,
            Guid serviceId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingService);

        public Task<ServiceResponse?> CreateAsync(
            Guid businessId,
            string name,
            string? description,
            int durationMinutes,
            decimal price,
            CancellationToken cancellationToken = default)
        {
            if (!BusinessExists)
            {
                return Task.FromResult<ServiceResponse?>(null);
            }

            CapturedName = name;
            CapturedDescription = description;
            CapturedDurationMinutes = durationMinutes;
            CapturedPrice = price;

            var now = DateTimeOffset.UtcNow;
            return Task.FromResult<ServiceResponse?>(new ServiceResponse(
                Guid.NewGuid(),
                businessId,
                name,
                description,
                durationMinutes,
                new MoneyResponse(price, Currency),
                IsActive: true,
                now,
                now));
        }

        public Task<ServiceResponse?> UpdateAsync(
            Guid businessId,
            Guid serviceId,
            string name,
            string? description,
            int durationMinutes,
            decimal price,
            CancellationToken cancellationToken = default)
        {
            if (ExistingService is null)
            {
                return Task.FromResult<ServiceResponse?>(null);
            }

            CapturedName = name;
            CapturedDescription = description;
            CapturedDurationMinutes = durationMinutes;
            CapturedPrice = price;

            return Task.FromResult<ServiceResponse?>(ExistingService with
            {
                Name = name,
                Description = description,
                DurationMinutes = durationMinutes,
                Price = new MoneyResponse(price, Currency),
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        public Task<ServiceResponse?> UpdateStatusAsync(
            Guid businessId,
            Guid serviceId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            if (ExistingService is null)
            {
                return Task.FromResult<ServiceResponse?>(null);
            }

            CapturedStatus = isActive;

            return Task.FromResult<ServiceResponse?>(ExistingService with
            {
                IsActive = isActive,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        public Task<DeleteServiceOutcome> DeleteOrDeactivateAsync(
            Guid businessId,
            Guid serviceId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(DeleteOutcome);

        public Task<IReadOnlyList<PublicServiceResponse>?> ListPublicActiveAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PublicServices);
    }

    [Fact]
    public async Task CreateAsync_TrimsNameAndNormalizesBlankDescription_AndAllowsZeroPrice()
    {
        var store = new FakeServiceCatalogStore();
        var service = new ServiceCatalogService(store);

        var created = await service.CreateAsync(
            Guid.NewGuid(),
            new CreateServiceRequest("  Free Consultation  ", "   ", 15, 0m));

        Assert.Equal("Free Consultation", store.CapturedName);
        Assert.Null(store.CapturedDescription);
        Assert.Equal(15, store.CapturedDurationMinutes);
        Assert.Equal(0m, store.CapturedPrice);
        Assert.Equal("LKR", created.Price.Currency);
        Assert.Equal(0m, created.Price.Amount);
        Assert.True(created.IsActive);
    }

    [Theory]
    [InlineData("", 30, 1500.00, "name")]
    [InlineData("   ", 30, 1500.00, "name")]
    [InlineData("Valid", 0, 1500.00, "durationMinutes")]
    [InlineData("Valid", -15, 1500.00, "durationMinutes")]
    [InlineData("Valid", 30, -0.01, "price")]
    [InlineData("Valid", 30, 10.125, "price")]
    public async Task CreateAsync_WithInvalidInputs_ThrowsAppValidationException(
        string name,
        int durationMinutes,
        double price,
        string expectedField)
    {
        var service = new ServiceCatalogService(new FakeServiceCatalogStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.CreateAsync(
                Guid.NewGuid(),
                new CreateServiceRequest(name, null, durationMinutes, (decimal)price)));

        Assert.True(ex.Errors.ContainsKey(expectedField));
    }

    [Fact]
    public async Task CreateAsync_WhenNameDescriptionOrPriceExceedMaxLimits_ThrowsAppValidationException()
    {
        var service = new ServiceCatalogService(new FakeServiceCatalogStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.CreateAsync(
                Guid.NewGuid(),
                new CreateServiceRequest(
                    new string('A', ServiceCatalogService.MaxNameLength + 1),
                    new string('D', ServiceCatalogService.MaxDescriptionLength + 1),
                    30,
                    ServiceCatalogService.MaxPrice + 1m)));

        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("description"));
        Assert.True(ex.Errors.ContainsKey("price"));
    }

    [Fact]
    public async Task ListAsync_WithInvalidPaginationOrUnwhitelistedSortBy_ThrowsAppValidationException()
    {
        var service = new ServiceCatalogService(new FakeServiceCatalogStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.ListAsync(
                Guid.NewGuid(),
                new ListServicesQuery
                {
                    Page = 0,
                    PageSize = 500,
                    SortBy = "description"
                }));

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
        Assert.True(ex.Errors.ContainsKey("sortBy"));
    }

    [Fact]
    public async Task GetUpdateStatusAndDelete_WhenMissing_ThrowNotFoundException()
    {
        var store = new FakeServiceCatalogStore
        {
            ExistingService = null,
            DeleteOutcome = DeleteServiceOutcome.NotFound,
            PublicServices = null
        };
        var service = new ServiceCatalogService(store);

        var getEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetByIdAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal("SERVICE_NOT_FOUND", getEx.ErrorCode);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateServiceRequest("Haircut", null, 30, 1000m)));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateStatusAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateServiceStatusRequest(false)));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteAsync(Guid.NewGuid(), Guid.NewGuid()));

        var publicEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.ListPublicActiveAsync(Guid.NewGuid()));
        Assert.Equal("BUSINESS_NOT_FOUND", publicEx.ErrorCode);
    }

    [Theory]
    [InlineData(DeleteServiceOutcome.HardDeleted)]
    [InlineData(DeleteServiceOutcome.SoftDeactivated)]
    public async Task DeleteAsync_WhenHardDeletedOrSoftDeactivated_CompletesWithoutError(
        DeleteServiceOutcome outcome)
    {
        var store = new FakeServiceCatalogStore { DeleteOutcome = outcome };
        var service = new ServiceCatalogService(store);

        await service.DeleteAsync(Guid.NewGuid(), Guid.NewGuid());
    }

    [Fact]
    public async Task ListPublicActiveAsync_WhenBusinessActive_ReturnsCatalog()
    {
        var expected = new[]
        {
            new PublicServiceResponse(
                Guid.NewGuid(),
                "Haircut",
                "Standard cut",
                30,
                new MoneyResponse(1500m, "LKR"))
        };
        var store = new FakeServiceCatalogStore { PublicServices = expected };
        var service = new ServiceCatalogService(store);

        var result = await service.ListPublicActiveAsync(Guid.NewGuid());

        Assert.Single(result);
        Assert.Equal("Haircut", result[0].Name);
        Assert.Equal("LKR", result[0].Price.Currency);
    }
}
