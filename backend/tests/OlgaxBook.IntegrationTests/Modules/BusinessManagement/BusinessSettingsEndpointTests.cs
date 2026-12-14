using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.BusinessManagement;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.BusinessManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class BusinessSettingsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public BusinessSettingsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetSettings_ForFreshBusiness_Returns200WithAuthoritativeDefaults()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("settings-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Serene Salon", "serene-salon");

        var response = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/settings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var settings = await response.Content.ReadFromJsonAsync<BusinessSettingsResponse>(ApiJsonOptions);
        Assert.NotNull(settings);
        Assert.Equal(business.Id, settings.BusinessId);
        Assert.Equal("Serene Salon", settings.BusinessName);
        Assert.Equal("Asia/Colombo", settings.BusinessTimeZone);
        Assert.Null(settings.UpdatedAtUtc);

        Assert.Equal(BusinessSettingsDefaults.PublicBookingEnabled, settings.BookingPolicies.PublicBookingEnabled);
        Assert.Equal(BusinessSettingsDefaults.MinLeadTimeMinutes, settings.BookingPolicies.MinLeadTimeMinutes);
        Assert.Equal(BusinessSettingsDefaults.MaxAdvanceDays, settings.BookingPolicies.MaxAdvanceDays);
        Assert.Equal(BusinessSettingsDefaults.SlotIntervalMinutes, settings.BookingPolicies.SlotIntervalMinutes);
        Assert.Equal(BusinessSettingsDefaults.CancellationNoticeHours, settings.BookingPolicies.CancellationNoticeHours);
        Assert.Equal(BusinessSettingsDefaults.RequireDeposit, settings.BookingPolicies.RequireDeposit);

        Assert.Equal(BusinessSettingsDefaults.EmailEnabled, settings.NotificationPolicies.EmailEnabled);
        Assert.Equal(BusinessSettingsDefaults.SendConfirmationEmail, settings.NotificationPolicies.SendConfirmationEmail);
        Assert.Equal(BusinessSettingsDefaults.SendReminderEmail, settings.NotificationPolicies.SendReminderEmail);
        Assert.Equal(BusinessSettingsDefaults.ReminderLeadHours, settings.NotificationPolicies.ReminderLeadHours);
    }

    [Fact]
    public async Task PutSettings_WithValidPayload_PersistsToPostgreSqlAndSubsequentGetReturnsUpdatedValues()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("settings-update@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Colombo Clinic", "colombo-clinic");

        var updateRequest = new UpdateBusinessSettingsRequest(
            new BookingPoliciesDto(
                PublicBookingEnabled: false,
                MinLeadTimeMinutes: 120,
                MaxAdvanceDays: 90,
                SlotIntervalMinutes: 45,
                CancellationNoticeHours: 48,
                RequireDeposit: true),
            new NotificationPoliciesDto(
                EmailEnabled: true,
                SendConfirmationEmail: true,
                SendReminderEmail: false,
                ReminderLeadHours: 12));

        var putResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            updateRequest);

        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var updated = await putResponse.Content.ReadFromJsonAsync<BusinessSettingsResponse>(ApiJsonOptions);
        Assert.NotNull(updated);
        Assert.NotNull(updated.UpdatedAtUtc);
        Assert.False(updated.BookingPolicies.PublicBookingEnabled);
        Assert.Equal(120, updated.BookingPolicies.MinLeadTimeMinutes);
        Assert.Equal(90, updated.BookingPolicies.MaxAdvanceDays);
        Assert.Equal(45, updated.BookingPolicies.SlotIntervalMinutes);
        Assert.Equal(48, updated.BookingPolicies.CancellationNoticeHours);
        Assert.True(updated.BookingPolicies.RequireDeposit);
        Assert.False(updated.NotificationPolicies.SendReminderEmail);
        Assert.Equal(12, updated.NotificationPolicies.ReminderLeadHours);

        var persistedRows = await _fixture.ExecuteDbContextAsync(db =>
            db.BusinessSettings.AsNoTracking()
                .Where(s => s.BusinessId == business.Id)
                .ToListAsync());
        Assert.NotEmpty(persistedRows);

        var getResponse = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/settings");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var reloaded = await getResponse.Content.ReadFromJsonAsync<BusinessSettingsResponse>(ApiJsonOptions);
        Assert.NotNull(reloaded);
        Assert.Equal(45, reloaded.BookingPolicies.SlotIntervalMinutes);
        Assert.True(reloaded.BookingPolicies.RequireDeposit);
        Assert.Equal(12, reloaded.NotificationPolicies.ReminderLeadHours);
    }

    [Fact]
    public async Task PutSettings_WithInvalidValues_Returns400ValidationProblemDetailsAndDoesNotPersist()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("settings-invalid@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Invalid Test Biz", "invalid-test-biz");

        var invalidRequest = new UpdateBusinessSettingsRequest(
            new BookingPoliciesDto(
                PublicBookingEnabled: true,
                MinLeadTimeMinutes: -5,
                MaxAdvanceDays: 0,
                SlotIntervalMinutes: 20,
                CancellationNoticeHours: 24,
                RequireDeposit: false),
            new NotificationPoliciesDto(
                EmailEnabled: true,
                SendConfirmationEmail: true,
                SendReminderEmail: true,
                ReminderLeadHours: 0));

        var response = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            invalidRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(400, payload.RootElement.GetProperty("status").GetInt32());
        Assert.True(payload.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.EnumerateObject().Any());

        var persistedCount = await _fixture.ExecuteDbContextAsync(db =>
            db.BusinessSettings.CountAsync(s => s.BusinessId == business.Id));
        Assert.Equal(0, persistedCount);
    }

    [Fact]
    public async Task GetAndPutSettings_ForStaffMemberOrOutsider_Return403Forbidden()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("rbac-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "RBAC Studio", "rbac-studio");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                UserId = staffUserId,
                Role = BusinessRole.Staff,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var staffGet = await staffClient.GetAsync($"/api/v1/businesses/{business.Id}/settings");
        Assert.Equal(HttpStatusCode.Forbidden, staffGet.StatusCode);

        var outsiderGet = await outsiderClient.GetAsync($"/api/v1/businesses/{business.Id}/settings");
        Assert.Equal(HttpStatusCode.Forbidden, outsiderGet.StatusCode);

        var updatePayload = new UpdateBusinessSettingsRequest(
            new BookingPoliciesDto(true, 60, 60, 30, 24, false),
            new NotificationPoliciesDto(true, true, true, 24));

        var staffPut = await staffClient.PutAsJsonAsync($"/api/v1/businesses/{business.Id}/settings", updatePayload);
        Assert.Equal(HttpStatusCode.Forbidden, staffPut.StatusCode);

        var outsiderPut = await outsiderClient.PutAsJsonAsync($"/api/v1/businesses/{business.Id}/settings", updatePayload);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderPut.StatusCode);
    }

    [Fact]
    public async Task GetSettings_WithoutAuthentication_Returns401ProblemDetails()
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var response = await anonClient.GetAsync($"/api/v1/businesses/{Guid.NewGuid()}/settings");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(string email)
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Settings User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var user = await registerResponse.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions);
        Assert.NotNull(user);

        var authedClient = TestAuthHelper.CreateAuthenticatedClient(_fixture.Factory, user.Id, user.Email);
        return (authedClient, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(
        HttpClient client,
        string name,
        string slug)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var business = await response.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions);
        Assert.NotNull(business);
        return business;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
