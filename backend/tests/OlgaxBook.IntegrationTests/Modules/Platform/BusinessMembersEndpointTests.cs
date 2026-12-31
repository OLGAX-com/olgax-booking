using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class BusinessMembersEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private HttpClient _owner = null!;
    private Guid _businessId;
    private Guid _ownerId;
    private string Path => $"/api/v1/businesses/{_businessId}/members";

    private async Task<UserResponse> RegisterAsync(string email)
    {
        using var client = fixture.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterUserRequest("Member Test", email, "Password123"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!;
    }

    public async Task InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
        var user = await RegisterAsync("owner@example.test");
        _owner = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, user.Id, user.Email);
        _businessId = await CreateBusinessAsync("first-salon");
        _ownerId = await fixture.ExecuteDbContextAsync(db => db.BusinessMemberships
            .Where(m => m.BusinessId == _businessId).Select(m => m.Id).SingleAsync());
    }

    private async Task<Guid> CreateBusinessAsync(string slug)
    {
        var response = await _owner.PostAsJsonAsync("/api/v1/businesses",
            new { name = "Salon", slug, timeZone = "Asia/Colombo", currency = "LKR" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    public Task DisposeAsync()
    {
        _owner?.Dispose();
        return Task.CompletedTask;
    }

    private async Task<(Guid Id, HttpClient Client)> AddAsync(BusinessRole role)
    {
        var user = await RegisterAsync($"member-{role}@example.test");
        var id = Guid.NewGuid();
        await fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = id, BusinessId = _businessId, UserId = user.Id, Role = role,
                JoinedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
        return (id, TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, user.Id, user.Email));
    }

    [Fact]
    public async Task LastOwner_CannotBeDemotedSuspendedOrRevoked()
    {
        var path = $"{Path}/{_ownerId}";
        Assert.Equal(HttpStatusCode.Conflict, (await _owner.PatchAsJsonAsync(path, new { role = "admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _owner.PatchAsJsonAsync(path, new { status = "suspended" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _owner.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _owner.PatchAsJsonAsync(path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _owner.PatchAsJsonAsync(path, new { role = "unknown" })).StatusCode);
        Assert.False(await fixture.ExecuteDbContextAsync(db => db.BusinessAuditLogs.AnyAsync(l => l.EntityId == _ownerId)));
    }

    [Fact]
    public async Task Admin_ManagesOrdinaryMembers_ButCannotGrantOrModifyOwnership()
    {
        var (adminId, admin) = await AddAsync(BusinessRole.Admin);
        var (staffId, staff) = await AddAsync(BusinessRole.Staff);
        using var anonymous = fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.DeleteAsync($"{Path}/{adminId}")).StatusCode);
        var page = await admin.GetFromJsonAsync<JsonElement>($"{Path}?pageSize=1");
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"{Path}/{_ownerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.PatchAsJsonAsync($"{Path}/{_ownerId}", new { role = "staff" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.PatchAsJsonAsync($"{Path}/{adminId}", new { role = "owner" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await admin.PatchAsJsonAsync($"{Path}/{staffId}", new { role = "admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(Path)).StatusCode);
    }

    [Fact]
    public async Task Transfer_RevocationAndReactivation_UseLiveAccessAndOneMembership()
    {
        var (id, second) = await AddAsync(BusinessRole.Admin);
        var target = $"{Path}/{id}";
        Assert.Equal(HttpStatusCode.OK, (await _owner.PatchAsJsonAsync(target, new { role = "owner" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await second.DeleteAsync($"{Path}/{_ownerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await second.DeleteAsync(target)).StatusCode);
        var restored = await second.PatchAsJsonAsync($"{Path}/{_ownerId}", new { status = "active" });
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _owner.GetAsync(Path)).StatusCode);
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var row = await db.BusinessMemberships.SingleAsync(m => m.Id == _ownerId);
            Assert.Null(row.RevokedAt);
            Assert.Equal(2, await db.BusinessMemberships.CountAsync(m => m.BusinessId == _businessId));
            var changes = await db.BusinessAuditLogs.Where(l => l.BusinessId == _businessId &&
                l.EntityType == "BusinessMembership").ToListAsync();
            Assert.Equal(3, changes.Count);
            Assert.Contains(changes, l => l.EntityId == _ownerId && l.Action == "Revoked");
        });
    }

    [Fact]
    public async Task Membership_FromAnotherWorkspace_IsNotFound()
    {
        var other = await CreateBusinessAsync("other-salon");
        var path = $"/api/v1/businesses/{other}/members/{_ownerId}";
        Assert.Equal(HttpStatusCode.NotFound, (await _owner.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _owner.PatchAsJsonAsync(path, new { role = "admin" })).StatusCode);
    }

    [Fact]
    public async Task ConcurrentOwnerRemoval_LeavesOneActiveOwner()
    {
        var (id, second) = await AddAsync(BusinessRole.Owner);
        var results = await Task.WhenAll(_owner.DeleteAsync($"{Path}/{_ownerId}"), second.DeleteAsync($"{Path}/{id}"));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await fixture.ExecuteDbContextAsync(db => db.BusinessMemberships.CountAsync(m =>
            m.BusinessId == _businessId && m.Role == BusinessRole.Owner && m.Status == BusinessMembershipStatus.Active)));
    }
}
