using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class BusinessProfileHandlersTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "owner@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeAuthorizationService(
        ActiveBusinessMembership? membership,
        Exception? exceptionToThrow = null) : IBusinessAuthorizationService
    {
        public string? LastAuthorizedPermission { get; private set; }

        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
        {
            LastAuthorizedPermission = permission;

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            if (membership is null)
            {
                throw new ForbiddenException("Forbidden");
            }

            return Task.FromResult(membership);
        }

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => AuthorizeAsync(businessId, BusinessPermissions.BusinessAccess, cancellationToken);

        public void EnsureResourceBelongsToBusiness(
            Guid expectedBusinessId,
            Guid? resourceBusinessId,
            string resourceName = "resource")
        {
            if (resourceBusinessId is null || resourceBusinessId.Value != expectedBusinessId)
            {
                throw new NotFoundException($"The requested {resourceName} was not found.");
            }
        }
    }

    private sealed class FakeBusinessProfileStore : IBusinessProfileStore
    {
        public Guid? CapturedBusinessId { get; private set; }
        public Guid? CapturedActorUserId { get; private set; }
        public string? CapturedName { get; private set; }
        public string? CapturedSlug { get; private set; }
        public string? CapturedTimeZone { get; private set; }
        public string? CapturedCurrency { get; private set; }
        public bool? CapturedIsActive { get; private set; }

        public Task<BusinessProfileResponse> GetAsync(
            Guid businessId,
            BusinessRole callerRole,
            CancellationToken cancellationToken = default)
        {
            CapturedBusinessId = businessId;
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new BusinessProfileResponse(
                businessId,
                "Salon X",
                "salon-x",
                "Asia/Colombo",
                "LKR",
                IsActive: true,
                callerRole,
                now.AddDays(-7),
                now));
        }

        public Task<BusinessProfileResponse> UpdateAsync(
            Guid businessId,
            Guid? actorUserId,
            BusinessRole callerRole,
            string name,
            string normalizedSlug,
            string timeZone,
            string normalizedCurrency,
            CancellationToken cancellationToken = default)
        {
            CapturedBusinessId = businessId;
            CapturedActorUserId = actorUserId;
            CapturedName = name;
            CapturedSlug = normalizedSlug;
            CapturedTimeZone = timeZone;
            CapturedCurrency = normalizedCurrency;

            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new BusinessProfileResponse(
                businessId,
                name,
                normalizedSlug,
                timeZone,
                normalizedCurrency,
                IsActive: true,
                callerRole,
                now.AddDays(-7),
                now));
        }

        public Task<BusinessProfileResponse> UpdateStatusAsync(
            Guid businessId,
            Guid? actorUserId,
            BusinessRole callerRole,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            CapturedBusinessId = businessId;
            CapturedActorUserId = actorUserId;
            CapturedIsActive = isActive;

            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new BusinessProfileResponse(
                businessId,
                "Salon X",
                "salon-x",
                "Asia/Colombo",
                "LKR",
                isActive,
                callerRole,
                now.AddDays(-7),
                now));
        }
    }

    [Fact]
    public async Task GetProfile_AuthorizesBusinessAccessAndReturnsProfile()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Staff));
        var store = new FakeBusinessProfileStore();
        var handler = new GetBusinessProfileHandler(auth, store);

        var result = await handler.HandleAsync(businessId);

        Assert.Equal(BusinessPermissions.BusinessAccess, auth.LastAuthorizedPermission);
        Assert.Equal(businessId, result.Id);
        Assert.Equal(BusinessRole.Staff, result.Role);
    }

    [Fact]
    public async Task UpdateProfile_WithValidRequest_AuthorizesBusinessManageAndNormalizesInputs()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Owner));
        var store = new FakeBusinessProfileStore();
        var handler = new UpdateBusinessProfileHandler(new FakeCurrentUser(userId), auth, store);

        var result = await handler.HandleAsync(
            businessId,
            new UpdateBusinessProfileRequest(
                Name: "  Salon X Colombo  ",
                Slug: "  Salon-X-Colombo ",
                TimeZone: " Asia/Colombo ",
                Currency: "lkr"));

        Assert.Equal(BusinessPermissions.BusinessManage, auth.LastAuthorizedPermission);
        Assert.Equal(userId, store.CapturedActorUserId);
        Assert.Equal("Salon X Colombo", result.Name);
        Assert.Equal("salon-x-colombo", result.Slug);
        Assert.Equal("Asia/Colombo", result.TimeZone);
        Assert.Equal("LKR", result.Currency);
    }

    [Fact]
    public async Task UpdateProfile_WithReservedSlugOrInvalidTimeZone_ThrowsValidationErrorBeforeStore()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Admin));
        var store = new FakeBusinessProfileStore();
        var handler = new UpdateBusinessProfileHandler(new FakeCurrentUser(userId), auth, store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(
                businessId,
                new UpdateBusinessProfileRequest(
                    Name: "",
                    Slug: "settings",
                    TimeZone: "Invalid/Zone",
                    Currency: "USD")));

        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("slug"));
        Assert.True(ex.Errors.ContainsKey("timeZone"));
        Assert.True(ex.Errors.ContainsKey("currency"));
        Assert.Null(store.CapturedBusinessId);
    }

    [Fact]
    public async Task UpdateStatus_AsOwner_AuthorizesOwnersManageAndUpdatesIsActive()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Owner));
        var store = new FakeBusinessProfileStore();
        var handler = new UpdateBusinessStatusHandler(new FakeCurrentUser(userId), auth, store);

        var result = await handler.HandleAsync(businessId, new UpdateBusinessStatusRequest(false));

        Assert.Equal(BusinessPermissions.OwnersManage, auth.LastAuthorizedPermission);
        Assert.Equal(userId, store.CapturedActorUserId);
        Assert.False(result.IsActive);
        Assert.False(store.CapturedIsActive);
    }

    [Fact]
    public async Task UpdateStatus_WhenNonOwnerForbidden_ThrowsForbiddenBeforeStore()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            membership: null,
            exceptionToThrow: new ForbiddenException("Forbidden"));
        var store = new FakeBusinessProfileStore();
        var handler = new UpdateBusinessStatusHandler(new FakeCurrentUser(userId), auth, store);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.HandleAsync(businessId, new UpdateBusinessStatusRequest(false)));

        Assert.Equal(BusinessPermissions.OwnersManage, auth.LastAuthorizedPermission);
        Assert.Null(store.CapturedBusinessId);
    }
}
