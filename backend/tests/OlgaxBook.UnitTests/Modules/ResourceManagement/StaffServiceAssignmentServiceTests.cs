using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class StaffServiceAssignmentServiceTests
{
    private sealed class FakeStaffServiceAssignmentStore : IStaffServiceAssignmentStore
    {
        public bool StaffExists { get; set; } = true;
        public HashSet<Guid> OwnedServiceIds { get; set; } = [];
        public IReadOnlyList<Guid>? CapturedDistinctServiceIds { get; private set; }

        public Task<StaffServicesResponse?> GetAssignedServicesAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
        {
            if (!StaffExists)
            {
                return Task.FromResult<StaffServicesResponse?>(null);
            }

            return Task.FromResult<StaffServicesResponse?>(new StaffServicesResponse(staffMemberId, []));
        }

        public Task<ReplaceStaffServicesStoreResult> ReplaceAssignedServicesAsync(
            Guid businessId,
            Guid staffMemberId,
            IReadOnlyList<Guid> distinctServiceIds,
            CancellationToken cancellationToken = default)
        {
            CapturedDistinctServiceIds = distinctServiceIds;

            if (!StaffExists)
            {
                return Task.FromResult(new ReplaceStaffServicesStoreResult(StaffFound: false, [], null));
            }

            var invalidIds = distinctServiceIds.Where(id => !OwnedServiceIds.Contains(id)).ToList();
            if (invalidIds.Count > 0)
            {
                return Task.FromResult(new ReplaceStaffServicesStoreResult(StaffFound: true, invalidIds, null));
            }

            var items = distinctServiceIds
                .Select(id => new AssignedServiceResponse(
                    id,
                    $"Service {id:N}",
                    30,
                    new MoneyResponse(1500m, "LKR"),
                    IsActive: true,
                    DateTimeOffset.UtcNow))
                .ToList();

            return Task.FromResult(new ReplaceStaffServicesStoreResult(
                StaffFound: true,
                [],
                new StaffServicesResponse(staffMemberId, items)));
        }
    }

    [Fact]
    public async Task ReplaceAssignedServicesAsync_DeduplicatesIdsAndReturnsUpdatedList()
    {
        var serviceA = Guid.NewGuid();
        var serviceB = Guid.NewGuid();
        var store = new FakeStaffServiceAssignmentStore
        {
            OwnedServiceIds = [serviceA, serviceB]
        };
        var sut = new StaffServiceAssignmentService(store);

        var result = await sut.ReplaceAssignedServicesAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ReplaceStaffServicesRequest([serviceA, serviceB, serviceA]));

        Assert.NotNull(store.CapturedDistinctServiceIds);
        Assert.Equal([serviceA, serviceB], store.CapturedDistinctServiceIds);
        Assert.Equal(2, result.Services.Count);
    }

    [Fact]
    public async Task ReplaceAssignedServicesAsync_WithNullOrEmptyGuid_ThrowsAppValidationException()
    {
        var sut = new StaffServiceAssignmentService(new FakeStaffServiceAssignmentStore());

        var nullEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.ReplaceAssignedServicesAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ReplaceStaffServicesRequest(null!)));
        Assert.True(nullEx.Errors.ContainsKey("serviceIds"));

        var emptyGuidEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.ReplaceAssignedServicesAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ReplaceStaffServicesRequest([Guid.NewGuid(), Guid.Empty])));
        Assert.True(emptyGuidEx.Errors.ContainsKey("serviceIds"));
    }

    [Fact]
    public async Task ReplaceAssignedServicesAsync_WithUnknownOrCrossBusinessService_ThrowsAppValidationException()
    {
        var ownedService = Guid.NewGuid();
        var crossBusinessService = Guid.NewGuid();
        var store = new FakeStaffServiceAssignmentStore
        {
            OwnedServiceIds = [ownedService]
        };
        var sut = new StaffServiceAssignmentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.ReplaceAssignedServicesAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ReplaceStaffServicesRequest([ownedService, crossBusinessService])));

        Assert.True(ex.Errors.ContainsKey("serviceIds"));
    }

    [Fact]
    public async Task GetAndReplace_WhenStaffMissing_ThrowNotFoundException()
    {
        var store = new FakeStaffServiceAssignmentStore { StaffExists = false };
        var sut = new StaffServiceAssignmentService(store);

        var getEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.GetAssignedServicesAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal("STAFF_MEMBER_NOT_FOUND", getEx.ErrorCode);

        var replaceEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.ReplaceAssignedServicesAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ReplaceStaffServicesRequest([])));
        Assert.Equal("STAFF_MEMBER_NOT_FOUND", replaceEx.ErrorCode);
    }

    [Fact]
    public async Task ReplaceAssignedServicesAsync_WithEmptyList_ClearsAssignmentsCleanly()
    {
        var sut = new StaffServiceAssignmentService(new FakeStaffServiceAssignmentStore());

        var result = await sut.ReplaceAssignedServicesAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ReplaceStaffServicesRequest([]));

        Assert.Empty(result.Services);
    }
}
