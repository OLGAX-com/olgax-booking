using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class PublicBusinessesEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(HttpClient Client, Guid BusinessId)> CreateOwnerWithBusinessAsync(
        string email,
        string name,
        string slug)
    {
        using var anon = fixture.Factory.CreateClient();
        var regResponse = await anon.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Public Business Owner", email, "Password123"));
        regResponse.EnsureSuccessStatusCode();
        var owner = (await regResponse.Content.ReadFromJsonAsync<UserResponse>())!;

        var authed = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, owner.Id, owner.Email);
        var createBiz = await authed.PostAsJsonAsync(
            "/api/v1/businesses",
            new { name, slug, timeZone = "Asia/Colombo", currency = "LKR" });
        createBiz.EnsureSuccessStatusCode();
        var businessId = (await createBiz.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        return (authed, businessId);
    }

    [Fact]
    public async Task GetBySlug_IsAnonymous_CaseInsensitive_AndReturnsOnlyPublicSafeFields()
    {
        var (ownerClient, businessId) = await CreateOwnerWithBusinessAsync(
            "pubbiz-slug@example.test",
            "Bloom Studio",
            "bloom-studio");
        using var _ = ownerClient;
        using var anonClient = fixture.Factory.CreateClient();

        var response = await anonClient.GetAsync("/api/v1/public/businesses/by-slug/Bloom-Studio");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        var propertyNames = root.EnumerateObject()
            .Select(p => p.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[] { "currency", "id", "name", "publicBookingEnabled", "slug", "timeZone" },
            propertyNames);

        Assert.Equal(businessId, root.GetProperty("id").GetGuid());
        Assert.Equal("Bloom Studio", root.GetProperty("name").GetString());
        Assert.Equal("bloom-studio", root.GetProperty("slug").GetString());
        Assert.Equal("Asia/Colombo", root.GetProperty("timeZone").GetString());
        Assert.Equal("LKR", root.GetProperty("currency").GetString());
        Assert.True(root.GetProperty("publicBookingEnabled").GetBoolean());
    }

    [Fact]
    public async Task GetById_ReflectsPublicBookingEnabledSetting()
    {
        var (ownerClient, businessId) = await CreateOwnerWithBusinessAsync(
            "pubbiz-settings@example.test",
            "Harbor Wellness",
            "harbor-wellness");
        using var _ = ownerClient;
        using var anonClient = fixture.Factory.CreateClient();

        // Default is enabled
        var initial = await anonClient.GetFromJsonAsync<PublicBusinessSummaryResponse>(
            $"/api/v1/public/businesses/{businessId}");
        Assert.NotNull(initial);
        Assert.True(initial.PublicBookingEnabled);

        // Disable public booking in business settings
        var updateResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(
                    PublicBookingEnabled: false,
                    MinLeadTimeMinutes: 60,
                    MaxAdvanceDays: 30,
                    SlotIntervalMinutes: 30,
                    CancellationNoticeHours: 24,
                    RequireDeposit: false),
                new NotificationPoliciesDto(
                    EmailEnabled: true,
                    SendConfirmationEmail: true,
                    SendReminderEmail: true,
                    ReminderLeadHours: 24)));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await anonClient.GetFromJsonAsync<PublicBusinessSummaryResponse>(
            $"/api/v1/public/businesses/{businessId}");
        Assert.NotNull(updated);
        Assert.False(updated.PublicBookingEnabled);

        var bySlug = await anonClient.GetFromJsonAsync<PublicBusinessSummaryResponse>(
            "/api/v1/public/businesses/by-slug/harbor-wellness");
        Assert.NotNull(bySlug);
        Assert.False(bySlug.PublicBookingEnabled);
    }

    [Fact]
    public async Task PublicEndpoints_Return404_ForUnknownOrInactiveBusiness()
    {
        var (ownerClient, businessId) = await CreateOwnerWithBusinessAsync(
            "pubbiz-inactive@example.test",
            "Inactive Studio",
            "inactive-studio");
        using var _ = ownerClient;
        using var anonClient = fixture.Factory.CreateClient();

        // Unknown slug & unknown ID
        foreach (var path in new[]
                 {
                     "/api/v1/public/businesses/by-slug/does-not-exist",
                     $"/api/v1/public/businesses/{Guid.NewGuid()}"
                 })
        {
            var notFound = await anonClient.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            using var doc = JsonDocument.Parse(await notFound.Content.ReadAsStringAsync());
            Assert.Equal(
                GetPublicBusinessHandler.BusinessNotFoundCode,
                doc.RootElement.GetProperty("code").GetString());
        }

        // Deactivate business
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var business = await db.Businesses.SingleAsync(b => b.Id == businessId);
            business.IsActive = false;
            await db.SaveChangesAsync();
        });

        foreach (var path in new[]
                 {
                     "/api/v1/public/businesses/by-slug/inactive-studio",
                     $"/api/v1/public/businesses/{businessId}"
                 })
        {
            var inactiveResp = await anonClient.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, inactiveResp.StatusCode);
            using var doc = JsonDocument.Parse(await inactiveResp.Content.ReadAsStringAsync());
            Assert.Equal(
                GetPublicBusinessHandler.BusinessNotFoundCode,
                doc.RootElement.GetProperty("code").GetString());
        }
    }
}
