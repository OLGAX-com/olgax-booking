using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Validation;

/// <summary>
/// Real PostgreSQL 17 integration tests verifying insert/update uniqueness, case/whitespace normalization,
/// update self-exclusion, multi-tenant isolation, and concurrent duplicate protection across modules.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class InsertUpdateValidationTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public InsertUpdateValidationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Services_NameUniqueness_EnforcedPerBusinessCaseInsensitiveAndExcludesSelfOnUpdate()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("val-svc-a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("val-svc-b@olgax.test");

        var bizA = await CreateBusinessAsync(ownerAClient, "Salon A", "val-svc-biz-a");
        var bizB = await CreateBusinessAsync(ownerBClient, "Salon B", "val-svc-biz-b");

        // 1. Valid insert
        var createA1 = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services",
            new CreateServiceRequest("Haircut", "Basic cut", 30, 1500m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createA1.StatusCode);
        var svcA1 = await createA1.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(svcA1);

        // 2. Exact duplicate insert -> 409
        var dupExact = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services",
            new CreateServiceRequest("Haircut", "Duplicate", 45, 2000m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupExact.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await dupExact.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("SERVICE_NAME_ALREADY_EXISTS", doc.RootElement.GetProperty("code").GetString());
        }

        // 3. Case-insensitive + whitespace-trimmed duplicate -> 409
        var dupCaseWs = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services",
            new CreateServiceRequest("  HAIRCUT  ", "Trim/case variant", 30, 1500m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupCaseWs.StatusCode);

        // 4. Same name in a DIFFERENT business -> 201 Allowed
        var createB1 = await ownerBClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizB.Id}/services",
            new CreateServiceRequest("Haircut", "Other business cut", 30, 2000m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createB1.StatusCode);

        // 5. Create second unique service in Biz A
        var createA2 = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services",
            new CreateServiceRequest("Coloring", "Full color", 90, 6000m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createA2.StatusCode);
        var svcA2 = await createA2.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(svcA2);

        // 6. Valid update keeping own name (different casing allowed) -> 200
        var selfUpdate = await ownerAClient.PutAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services/{svcA1.Id}",
            new UpdateServiceRequest("Haircut", "Updated description", 45, 1800m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, selfUpdate.StatusCode);

        // 7. Updating svcA2 to collide with svcA1's name -> 409
        var collideUpdate = await ownerAClient.PutAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services/{svcA2.Id}",
            new UpdateServiceRequest("  haircut ", "Collide", 60, 3000m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, collideUpdate.StatusCode);

        // 8. Valid update changing svcA2 to a new unique name -> 200
        var validRename = await ownerAClient.PutAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/services/{svcA2.Id}",
            new UpdateServiceRequest("Balayage", "Renamed", 120, 9000m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, validRename.StatusCode);
    }

    [Fact]
    public async Task Services_ConcurrentDuplicateInsertion_YieldsOne201AndOne409No500()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("val-svc-race@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Race Salon", "val-svc-race-biz");

        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpStatusCode> SendAsync(TaskCompletionSource ready, string name)
        {
            ready.TrySetResult();
            await gate.Task;
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{biz.Id}/services",
                new CreateServiceRequest(name, null, 30, 1000m),
                ApiJsonOptions);
            return resp.StatusCode;
        }

        var t1 = Task.Run(() => SendAsync(ready1, "Signature Facial"));
        var t2 = Task.Run(() => SendAsync(ready2, "  signature facial  "));

        await Task.WhenAll(ready1.Task, ready2.Task);
        gate.TrySetResult();

        var results = await Task.WhenAll(t1, t2);
        Assert.Single(results, s => s == HttpStatusCode.Created);
        Assert.Single(results, s => s == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Staff_EmailUniqueness_AllowsMultipleNullsEnforcesPerBusinessAndExcludesSelfOnUpdate()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("val-stf-a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("val-stf-b@olgax.test");

        var bizA = await CreateBusinessAsync(ownerAClient, "Staff Biz A", "val-stf-biz-a");
        var bizB = await CreateBusinessAsync(ownerBClient, "Staff Biz B", "val-stf-biz-b");

        // 1. Multiple staff without email (null) -> both 201
        var nullEmail1 = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff",
            new CreateStaffMemberRequest("Alex", null, null, "Stylist"),
            ApiJsonOptions);
        var nullEmail2 = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff",
            new CreateStaffMemberRequest("Alex", null, null, "Barber"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, nullEmail1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, nullEmail2.StatusCode);

        // 2. Valid staff with email
        var createA1 = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff",
            new CreateStaffMemberRequest("Nadia", "nadia@salon.com", null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createA1.StatusCode);
        var staffA1 = await createA1.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staffA1);

        // 3. Duplicate email (case/whitespace variant) -> 409
        var dupEmail = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff",
            new CreateStaffMemberRequest("Nadia Copy", "  NADIA@SALON.COM ", null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupEmail.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await dupEmail.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("STAFF_EMAIL_ALREADY_EXISTS", doc.RootElement.GetProperty("code").GetString());
        }

        // 4. Same email in DIFFERENT business -> 201 Allowed
        var createB1 = await ownerBClient.PostAsJsonAsync(
            $"/api/v1/businesses/{bizB.Id}/staff",
            new CreateStaffMemberRequest("Nadia", "nadia@salon.com", null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createB1.StatusCode);

        // 5. Update self keeping own email -> 200
        var selfUpdate = await ownerAClient.PutAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff/{staffA1.Id}",
            new UpdateStaffMemberRequest("Nadia Silva", "nadia@salon.com", "+94770001111", "Senior"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, selfUpdate.StatusCode);

        // 6. Updating another staff member to Nadia's email -> 409
        var otherStaff = await nullEmail1.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(otherStaff);
        var collideUpdate = await ownerAClient.PutAsJsonAsync(
            $"/api/v1/businesses/{bizA.Id}/staff/{otherStaff.Id}",
            new UpdateStaffMemberRequest("Alex", "NADIA@salon.com", null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, collideUpdate.StatusCode);
    }

    [Fact]
    public async Task Staff_ConcurrentDuplicateEmailInsertion_YieldsOne201AndOne409No500()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("val-stf-race@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Race Staff Biz", "val-stf-race-biz");

        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpStatusCode> SendAsync(TaskCompletionSource ready, string email)
        {
            ready.TrySetResult();
            await gate.Task;
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{biz.Id}/staff",
                new CreateStaffMemberRequest("Staff Race", email, null, null),
                ApiJsonOptions);
            return resp.StatusCode;
        }

        var t1 = Task.Run(() => SendAsync(ready1, "dupstaff@olgax.test"));
        var t2 = Task.Run(() => SendAsync(ready2, "  DUPSTAFF@OLGAX.TEST "));

        await Task.WhenAll(ready1.Task, ready2.Task);
        gate.TrySetResult();

        var results = await Task.WhenAll(t1, t2);
        Assert.Single(results, s => s == HttpStatusCode.Created);
        Assert.Single(results, s => s == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task StaffExceptions_RejectsSameTypeOverlap_AllowsCrossTypeOverlap()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("val-exc@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Exception Biz", "val-exc-biz");

        var staffResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff",
            new CreateStaffMemberRequest("Kasun", null, null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, staffResp.StatusCode);
        var staff = await staffResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff);

        var baseStart = DateTimeOffset.UtcNow.AddDays(5);

        // 1. ExtraAvailability 09:00-17:00 -> 201
        var extraResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(baseStart, baseStart.AddHours(8), StaffAvailabilityExceptionType.ExtraAvailability, "Overtime"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, extraResp.StatusCode);

        // 2. Overlapping Blocked 12:00-13:00 inside ExtraAvailability -> 201 Allowed (Blocked takes precedence)
        var blockedResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(baseStart.AddHours(3), baseStart.AddHours(4), StaffAvailabilityExceptionType.Blocked, "Lunch"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, blockedResp.StatusCode);

        // 3. Overlapping Blocked 12:30-14:00 -> 409 STAFF_EXCEPTION_OVERLAP
        var overlapResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(baseStart.AddHours(3.5), baseStart.AddHours(5), StaffAvailabilityExceptionType.Blocked, "Conflict"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, overlapResp.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await overlapResp.Content.ReadAsStreamAsync());
        Assert.Equal("STAFF_EXCEPTION_OVERLAP", doc.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task BusinessHolidays_ConcurrentDuplicateDate_YieldsOne201AndOne409No500()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("val-hol-race@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Holiday Biz", "val-hol-biz");
        var holidayDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));

        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpStatusCode> SendAsync(TaskCompletionSource ready)
        {
            ready.TrySetResult();
            await gate.Task;
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{biz.Id}/holidays",
                new CreateBusinessHolidayRequest(holidayDate, "Public Holiday"),
                ApiJsonOptions);
            return resp.StatusCode;
        }

        var t1 = Task.Run(() => SendAsync(ready1));
        var t2 = Task.Run(() => SendAsync(ready2));

        await Task.WhenAll(ready1.Task, ready2.Task);
        gate.TrySetResult();

        var results = await Task.WhenAll(t1, t2);
        Assert.Single(results, s => s == HttpStatusCode.Created);
        Assert.Single(results, s => s == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task BusinessSettings_ConcurrentFirstWriteUpsert_SucceedsWithout500()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("val-set-race@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Settings Biz", "val-set-biz");

        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpStatusCode> SendAsync(TaskCompletionSource ready, int slotMinutes)
        {
            ready.TrySetResult();
            await gate.Task;
            var resp = await ownerClient.PutAsJsonAsync(
                $"/api/v1/businesses/{biz.Id}/settings",
                new UpdateBusinessSettingsRequest(
                    new BookingPoliciesDto(true, 60, 90, slotMinutes, 24, false),
                    new NotificationPoliciesDto(true, true, true, 24)),
                ApiJsonOptions);
            return resp.StatusCode;
        }

        var t1 = Task.Run(() => SendAsync(ready1, 30));
        var t2 = Task.Run(() => SendAsync(ready2, 15));

        await Task.WhenAll(ready1.Task, ready2.Task);
        gate.TrySetResult();

        var results = await Task.WhenAll(t1, t2);
        Assert.All(results, s => Assert.Equal(HttpStatusCode.OK, s));
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(string email)
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Test User", email, "Password123"));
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
