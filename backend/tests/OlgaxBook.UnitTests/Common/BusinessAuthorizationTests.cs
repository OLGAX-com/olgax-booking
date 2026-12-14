using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Common;

public sealed class BusinessAuthorizationTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "user@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeMembershipReader(ActiveBusinessMembership? membership)
        : IBusinessMembershipReader
    {
        public Task<ActiveBusinessMembership?> GetActiveMembershipAsync(
            Guid userId,
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            if (membership is not null
                && membership.UserId == userId
                && membership.BusinessId == businessId)
            {
                return Task.FromResult<ActiveBusinessMembership?>(membership);
            }

            return Task.FromResult<ActiveBusinessMembership?>(null);
        }
    }

    [Theory]
    // Owner has every permission (including Owner-only owners.manage)
    [InlineData(BusinessRole.Owner, BusinessPermissions.BusinessAccess, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.BusinessManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.MembersManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.OwnersManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.CatalogManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.CustomersManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.AppointmentsAccess, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.AppointmentsManage, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.AppointmentsManageAll, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.PaymentsRecord, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.PaymentsRefund, true)]
    [InlineData(BusinessRole.Owner, BusinessPermissions.AnalyticsView, true)]
    // Admin has operational + ordinary membership + refund permissions, but NOT owners.manage
    [InlineData(BusinessRole.Admin, BusinessPermissions.BusinessAccess, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.BusinessManage, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.MembersManage, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.OwnersManage, false)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.CatalogManage, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.CustomersManage, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.AppointmentsAccess, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.AppointmentsManage, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.AppointmentsManageAll, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.PaymentsRecord, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.PaymentsRefund, true)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.AnalyticsView, true)]
    // Staff can access workspace and assigned appointments only
    [InlineData(BusinessRole.Staff, BusinessPermissions.BusinessAccess, true)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AppointmentsAccess, true)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AppointmentsManage, true)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AppointmentsManageAll, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.BusinessManage, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.MembersManage, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.OwnersManage, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.CatalogManage, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.CustomersManage, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.PaymentsRecord, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.PaymentsRefund, false)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AnalyticsView, false)]
    // Unknown permissions fail closed
    [InlineData(BusinessRole.Owner, "unknown.permission", false)]
    [InlineData(BusinessRole.Owner, "", false)]
    public void BusinessPermissionMatrix_EnforcesApprovedD2Matrix(
        BusinessRole role,
        string permission,
        bool expectedAllowed)
    {
        var actual = BusinessPermissionMatrix.HasPermission(role, permission);

        Assert.Equal(expectedAllowed, actual);
    }

    [Fact]
    public async Task AuthorizeAsync_ThrowsUnauthorized_WhenUserIsNotAuthenticated()
    {
        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId: null, isAuthenticated: false),
            new FakeMembershipReader(null));

        await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            service.AuthorizeAsync(Guid.NewGuid(), BusinessPermissions.BusinessAccess));
    }

    [Fact]
    public async Task AuthorizeAsync_ThrowsForbidden_WhenCallerIsNotAnActiveMember()
    {
        var userId = Guid.NewGuid();
        var businessId = Guid.NewGuid();

        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId),
            new FakeMembershipReader(null));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.AuthorizeAsync(businessId, BusinessPermissions.BusinessAccess));
    }

    [Fact]
    public async Task AuthorizeAsync_ThrowsForbidden_WhenMembershipBelongsToDifferentBusiness()
    {
        var userId = Guid.NewGuid();
        var memberBusinessId = Guid.NewGuid();
        var otherBusinessId = Guid.NewGuid();

        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId),
            new FakeMembershipReader(new ActiveBusinessMembership(memberBusinessId, userId, BusinessRole.Owner)));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.AuthorizeAsync(otherBusinessId, BusinessPermissions.CatalogManage));
    }

    [Theory]
    [InlineData(BusinessRole.Staff, BusinessPermissions.CatalogManage)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.PaymentsRecord)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.PaymentsRefund)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AnalyticsView)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.OwnersManage)]
    public async Task AuthorizeAsync_ThrowsForbidden_WhenRoleLacksPermission(
        BusinessRole role,
        string requiredPermission)
    {
        var userId = Guid.NewGuid();
        var businessId = Guid.NewGuid();

        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId),
            new FakeMembershipReader(new ActiveBusinessMembership(businessId, userId, role)));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.AuthorizeAsync(businessId, requiredPermission));
    }

    [Theory]
    [InlineData(BusinessRole.Owner, BusinessPermissions.OwnersManage)]
    [InlineData(BusinessRole.Admin, BusinessPermissions.PaymentsRefund)]
    [InlineData(BusinessRole.Staff, BusinessPermissions.AppointmentsManage)]
    public async Task AuthorizeAsync_ReturnsActiveMembership_WhenRoleHasPermission(
        BusinessRole role,
        string requiredPermission)
    {
        var userId = Guid.NewGuid();
        var businessId = Guid.NewGuid();
        var expected = new ActiveBusinessMembership(businessId, userId, role);

        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId),
            new FakeMembershipReader(expected));

        var actual = await service.AuthorizeAsync(businessId, requiredPermission);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task RequireActiveMembershipAsync_SucceedsForAnyActiveMember()
    {
        var userId = Guid.NewGuid();
        var businessId = Guid.NewGuid();
        var expected = new ActiveBusinessMembership(businessId, userId, BusinessRole.Staff);

        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(userId),
            new FakeMembershipReader(expected));

        var actual = await service.RequireActiveMembershipAsync(businessId);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void EnsureResourceBelongsToBusiness_DoesNotThrow_WhenBusinessIdsMatch()
    {
        var businessId = Guid.NewGuid();
        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeMembershipReader(null));

        var ex = Record.Exception(() =>
            service.EnsureResourceBelongsToBusiness(businessId, businessId, "appointment"));

        Assert.Null(ex);
    }

    [Fact]
    public void EnsureResourceBelongsToBusiness_ThrowsNotFound_WhenResourceBelongsToAnotherBusiness()
    {
        var authorizedBusinessId = Guid.NewGuid();
        var otherBusinessId = Guid.NewGuid();
        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeMembershipReader(null));

        var ex = Assert.Throws<NotFoundException>(() =>
            service.EnsureResourceBelongsToBusiness(authorizedBusinessId, otherBusinessId, "service"));

        Assert.Equal("The requested service was not found.", ex.Message);
    }

    [Fact]
    public void EnsureResourceBelongsToBusiness_ThrowsNotFound_WhenResourceIsNull()
    {
        var authorizedBusinessId = Guid.NewGuid();
        var service = new BusinessAuthorizationService(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeMembershipReader(null));

        Assert.Throws<NotFoundException>(() =>
            service.EnsureResourceBelongsToBusiness(authorizedBusinessId, resourceBusinessId: null, "customer"));
    }
}
