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
public sealed class BusinessProfileEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<UserResponse> RegisterAsync(string email)
    {
        using var client = fixture.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterUserRequest("Profile Tester", email, "Password123"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!;
    }

    [Theory]
    [InlineData(BusinessRole.Owner)]
    [InlineData(BusinessRole.Admin)]
    [InlineData(BusinessRole.Staff)]
    public async Task Profile_EnforcesPermissions_AndAuditsOnlyActualChanges(BusinessRole role)
    {
        var owner = await RegisterAsync("owner@example.test");
        using var creator = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, owner.Id, owner.Email);
        var created = await creator.PostAsJsonAsync("/api/v1/businesses",
            new { name = "Salon", slug = "stable-link", timeZone = "Asia/Colombo", currency = "LKR" });
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var path = $"/api/v1/businesses/{id}";
        var actor = role == BusinessRole.Owner ? owner : await RegisterAsync("member@example.test");
        using var client = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, actor.Id, actor.Email);
        if (role != BusinessRole.Owner)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
            await fixture.ExecuteDbContextAsync(async db =>
            {
                var now = DateTimeOffset.UtcNow;
                db.BusinessMemberships.Add(new BusinessMembership
                {
                    Id = Guid.NewGuid(), BusinessId = id, UserId = actor.Id, Role = role,
                    JoinedAt = now, CreatedAt = now, UpdatedAt = now
                });
                await db.SaveChangesAsync();
            });
        }

        var initial = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal("Salon", initial.GetProperty("name").GetString());
        var update = new { name = "New Salon", slug = "changed", timeZone = "Europe/London", currency = "LKR" };
        if (role == BusinessRole.Staff)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(path, update)).StatusCode);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.PutAsJsonAsync(path, update with { timeZone = "Invalid/Zone" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.PutAsJsonAsync(path, update with { currency = "USD" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path, update)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path,
                new { update.name, update.timeZone, update.currency })).StatusCode);
        }

        var profile = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal("stable-link", profile.GetProperty("slug").GetString());
        Assert.Equal(role == BusinessRole.Staff ? "Salon" : "New Salon", profile.GetProperty("name").GetString());
        var logs = await fixture.ExecuteDbContextAsync(db => db.BusinessAuditLogs.AsNoTracking()
            .Where(log => log.BusinessId == id && log.EntityType == "Business" && log.Action == "Updated")
            .ToListAsync());
        if (role == BusinessRole.Staff)
        {
            Assert.Empty(logs);
            return;
        }
        var audit = Assert.Single(logs);
        Assert.Equal(actor.Id, audit.ActorUserId);
        Assert.Contains("timeZone", audit.Metadata);
        Assert.Contains("name", audit.Metadata);
        Assert.DoesNotContain("slug", audit.Metadata);
    }
}
