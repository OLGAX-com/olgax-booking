using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class CustomerAppointmentHistoryServiceTests
{
    private readonly Guid _business = Guid.NewGuid();
    private readonly Guid _customer = Guid.NewGuid();

    [Theory]
    [InlineData(BusinessRole.Owner)]
    [InlineData(BusinessRole.Admin)]
    [InlineData(BusinessRole.Staff)]
    public async Task List_ForwardsRoutePagingAndCancellation_WithoutOverridingAssignmentScope(BusinessRole role)
    {
        using var source = new CancellationTokenSource();
        var dependencies = new Dependencies(role);
        var request = new CustomerAppointmentHistoryQuery
        {
            Page = 3, PageSize = 10, SortBy = "startsAtUtc", SortDirection = "desc"
        };

        var result = await dependencies.Service.ListAsync(_business, _customer, request, source.Token);

        Assert.Equal(_business, dependencies.AuthorizedBusiness);
        if (role == BusinessRole.Staff)
            Assert.Null(dependencies.Lookup);
        else
            Assert.Equal((_business, _customer), dependencies.Lookup);

        Assert.Equal(_business, dependencies.QueryBusiness);
        Assert.Equal(source.Token, dependencies.Token);
        Assert.Equal(new ListAppointmentsQuery
        {
            CustomerId = _customer, Page = 3, PageSize = 10, SortBy = "startsAtUtc", SortDirection = "desc"
        }, dependencies.Query);
        Assert.Same(dependencies.Result, result);
    }

    [Fact]
    public async Task MissingCustomer_ForManager_StopsBeforeAppointmentQuery()
    {
        var dependencies = new Dependencies(BusinessRole.Admin) { Missing = true };
        await Assert.ThrowsAsync<NotFoundException>(() =>
            dependencies.Service.ListAsync(_business, _customer, new()));
        Assert.Null(dependencies.Query);
    }

    [Fact]
    public async Task AccessDenied_StopsBeforeEitherLookup()
    {
        var dependencies = new Dependencies(null);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            dependencies.Service.ListAsync(_business, _customer, new()));
        Assert.Null(dependencies.Lookup);
        Assert.Null(dependencies.Query);
    }

    private sealed class Dependencies(BusinessRole? role) :
        IBusinessAuthorizationService, IBusinessCustomerService, IAppointmentQueryService
    {
        public CustomerAppointmentHistoryService Service => new(this, this, this);
        public Guid AuthorizedBusiness { get; private set; }
        public bool Missing { get; init; }
        public (Guid, Guid)? Lookup { get; private set; }
        public Guid QueryBusiness { get; private set; }
        public CancellationToken Token { get; private set; }
        public ListAppointmentsQuery? Query { get; private set; }
        public PagedResponse<AppointmentListItemResponse> Result { get; } =
            PagedResponse<AppointmentListItemResponse>.Empty(3, 10);

        public Task<ActiveBusinessMembership> AuthorizeAsync(Guid businessId, string permission, CancellationToken token)
        {
            Assert.Equal(BusinessPermissions.AppointmentsAccess, permission);
            AuthorizedBusiness = businessId;
            return Task.FromResult(new ActiveBusinessMembership(businessId, Guid.NewGuid(),
                role ?? throw new ForbiddenException()));
        }

        public Task<BusinessCustomerResponse> GetByIdAsync(Guid businessId, Guid customerId, CancellationToken token)
        {
            Lookup = (businessId, customerId);
            if (Missing) throw new NotFoundException("Missing");
            return Task.FromResult(new BusinessCustomerResponse(customerId, businessId, null, "Guest",
                null, null, null, default, default));
        }

        public Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
            Guid businessId, ListAppointmentsQuery query, CancellationToken token)
        {
            QueryBusiness = businessId;
            Query = query;
            Token = token;
            return Task.FromResult(Result);
        }

        Task<AppointmentDetailResponse> IAppointmentQueryService.GetByIdAsync(Guid id, Guid appointment, CancellationToken token)
            => throw new NotSupportedException();
        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(Guid id, CancellationToken token)
            => throw new NotSupportedException();
        public void EnsureResourceBelongsToBusiness(Guid id, Guid? resource, string name)
            => throw new NotSupportedException();
        public Task<PagedResponse<BusinessCustomerResponse>> ListAsync(Guid id, ListCustomersQuery query, CancellationToken token)
            => throw new NotSupportedException();
        public Task<BusinessCustomerResponse> CreateAsync(Guid id, CreateCustomerRequest request, CancellationToken token)
            => throw new NotSupportedException();
        public Task<BusinessCustomerResponse> UpdateAsync(Guid id, Guid customer, UpdateCustomerRequest request, CancellationToken token)
            => throw new NotSupportedException();
        public Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(Guid id, string name, string? email,
            string? phone, bool required, CancellationToken token) => throw new NotSupportedException();
        public Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(Guid id, string name, string? email,
            string? phone, bool required, Guid? linkUserId, CancellationToken token) => throw new NotSupportedException();
    }
}
