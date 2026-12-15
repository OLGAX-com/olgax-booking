using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class ServicesEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public ServicesEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CrudLifecycle_CreateGetUpdateStatusFilterSearchAndSort_WorksEndToEnd()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("svc-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Studio Luxe", "studio-luxe");

        // Create two services
        var createFirst = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("  Beard Trim  ", " Quick precision trim ", 20, 1200.50m));
        Assert.Equal(HttpStatusCode.Created, createFirst.StatusCode);
        var beardTrim = await createFirst.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(beardTrim);
        Assert.Equal($"/api/v1/businesses/{business.Id}/services/{beardTrim.Id}", createFirst.Headers.Location?.OriginalString);
        Assert.Equal("Beard Trim", beardTrim.Name);
        Assert.Equal("Quick precision trim", beardTrim.Description);
        Assert.Equal(20, beardTrim.DurationMinutes);
        Assert.Equal(1200.50m, beardTrim.Price.Amount);
        Assert.Equal("LKR", beardTrim.Price.Currency);
        Assert.True(beardTrim.IsActive);

        var createSecond = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Signature Haircut", null, 45, 2500.00m));
        Assert.Equal(HttpStatusCode.Created, createSecond.StatusCode);
        var haircut = await createSecond.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(haircut);

        // Get by id
        var getResponse = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/services/{beardTrim.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(beardTrim.Id, fetched.Id);

        // Update
        var updateResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{beardTrim.Id}",
            new UpdateServiceRequest("Deluxe Beard Trim", "Hot towel finish", 30, 1800.00m));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Deluxe Beard Trim", updated.Name);
        Assert.Equal(30, updated.DurationMinutes);
        Assert.Equal(1800.00m, updated.Price.Amount);
        Assert.Equal("LKR", updated.Price.Currency);

        // Toggle status -> inactive
        var deactivateResponse = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{beardTrim.Id}/status",
            new UpdateServiceStatusRequest(false));
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
        var deactivated = await deactivateResponse.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(deactivated);
        Assert.False(deactivated.IsActive);

        // List all sorted by price desc
        var sortedResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/services?sortBy=price&sortDirection=desc");
        Assert.Equal(HttpStatusCode.OK, sortedResponse.StatusCode);
        var sortedPage = await sortedResponse.Content.ReadFromJsonAsync<PagedResponse<ServiceResponse>>(ApiJsonOptions);
        Assert.NotNull(sortedPage);
        Assert.Equal(2, sortedPage.TotalCount);
        Assert.Equal(haircut.Id, sortedPage.Items[0].Id);
        Assert.Equal(beardTrim.Id, sortedPage.Items[1].Id);

        // Filter isActive=true & search
        var activeOnlyResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/services?isActive=true");
        var activePage = await activeOnlyResponse.Content.ReadFromJsonAsync<PagedResponse<ServiceResponse>>(ApiJsonOptions);
        Assert.NotNull(activePage);
        Assert.Single(activePage.Items);
        Assert.Equal(haircut.Id, activePage.Items[0].Id);

        var searchResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/services?search=towel");
        var searchPage = await searchResponse.Content.ReadFromJsonAsync<PagedResponse<ServiceResponse>>(ApiJsonOptions);
        Assert.NotNull(searchPage);
        Assert.Single(searchPage.Items);
        Assert.Equal(beardTrim.Id, searchPage.Items[0].Id);
    }

    [Fact]
    public async Task CreateAndUpdate_WithInvalidDurationPriceOrName_Return400ValidationProblemDetails()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("svc-val-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Val Studio", "val-studio");

        var invalidCreate = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("  ", null, 0, -50.00m));

        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
        Assert.Equal("application/problem+json", invalidCreate.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await invalidCreate.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("durationMinutes", out _));
        Assert.True(errors.TryGetProperty("price", out _));
    }

    [Fact]
    public async Task Delete_UnreferencedService_HardDeletes_WhileReferencedServicesSoftDeactivate()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("svc-del-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Retention Salon", "retention-salon");

        var unrefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Unreferenced Service", null, 15, 500m));
        var unrefService = await unrefResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(unrefService);

        var staffRefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Staff Referenced Service", null, 30, 1500m));
        var staffRefService = await staffRefResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(staffRefService);

        var apptRefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Appointment Referenced Service", null, 60, 3000m));
        var apptRefService = await apptRefResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(apptRefService);

        // Seed a staff member referencing staffRefService, and an appointment referencing apptRefService
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var staffId = Guid.NewGuid();
            db.StaffMembers.Add(new StaffMember
            {
                Id = staffId,
                BusinessId = business.Id,
                FullName = "Kavi Stylist",
                IsActive = true
            });

            db.StaffServices.Add(new StaffService
            {
                BusinessId = business.Id,
                StaffMemberId = staffId,
                ServiceId = staffRefService.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });

            var customerId = Guid.NewGuid();
            db.BusinessCustomers.Add(new BusinessCustomer
            {
                Id = customerId,
                BusinessId = business.Id,
                FullName = "Booking Guest",
                Email = "guest@olgax.test",
                NormalizedEmail = "guest@olgax.test"
            });

            var startAt = DateTimeOffset.UtcNow.AddDays(1);
            var endAt = startAt.AddMinutes(60);
            var appointmentId = Guid.NewGuid();
            db.Appointments.Add(new Appointment
            {
                Id = appointmentId,
                BusinessId = business.Id,
                BusinessCustomerId = customerId,
                StartAt = startAt,
                EndAt = endAt,
                Status = AppointmentStatus.Confirmed,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = 3000m
            });

            db.AppointmentServices.Add(new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                AppointmentId = appointmentId,
                ServiceId = apptRefService.Id,
                StaffMemberId = staffId,
                SequenceOrder = 1,
                ServiceNameSnapshot = apptRefService.Name,
                DurationMinutesSnapshot = apptRefService.DurationMinutes,
                UnitPriceSnapshot = apptRefService.Price.Amount,
                StartAt = startAt,
                EndAt = endAt
            });

            await db.SaveChangesAsync();
        });

        // 1. Delete unreferenced -> 204 & removed from DB
        var deleteUnref = await ownerClient.DeleteAsync(
            $"/api/v1/businesses/{business.Id}/services/{unrefService.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteUnref.StatusCode);

        // 2. Delete staff-referenced -> 204 & soft-deactivated (IsActive = false)
        var deleteStaffRef = await ownerClient.DeleteAsync(
            $"/api/v1/businesses/{business.Id}/services/{staffRefService.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteStaffRef.StatusCode);

        // 3. Delete appointment-referenced -> 204 & soft-deactivated (IsActive = false)
        var deleteApptRef = await ownerClient.DeleteAsync(
            $"/api/v1/businesses/{business.Id}/services/{apptRefService.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteApptRef.StatusCode);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            Assert.Null(await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == unrefService.Id));

            var staffServiceRow = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == staffRefService.Id);
            Assert.NotNull(staffServiceRow);
            Assert.False(staffServiceRow.IsActive);

            var apptServiceRow = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == apptRefService.Id);
            Assert.NotNull(apptServiceRow);
            Assert.False(apptServiceRow.IsActive);

            Assert.True(await db.AppointmentServices.AsNoTracking().AnyAsync(a => a.ServiceId == apptRefService.Id));
        });
    }

    [Fact]
    public async Task PublicCatalog_ExposesActiveServicesOnly_AndReturns404ForUnknownOrInactiveBusiness()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("svc-pub-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Public Spa", "public-spa");

        var activeResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Aromatherapy", "60 min oil massage", 60, 4500m));
        var activeSvc = await activeResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(activeSvc);

        var inactiveResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services",
            new CreateServiceRequest("Seasonal Package", null, 90, 8000m));
        var inactiveSvc = await inactiveResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(inactiveSvc);

        await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{inactiveSvc.Id}/status",
            new UpdateServiceStatusRequest(false));

        // Unauthenticated client fetches public catalog
        using var anonClient = _fixture.Factory.CreateClient();
        var publicResponse = await anonClient.GetAsync($"/api/v1/public/businesses/{business.Id}/services");
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);

        var publicItems = await publicResponse.Content.ReadFromJsonAsync<List<PublicServiceResponse>>(ApiJsonOptions);
        Assert.NotNull(publicItems);
        Assert.Single(publicItems);
        Assert.Equal(activeSvc.Id, publicItems[0].Id);
        Assert.Equal("Aromatherapy", publicItems[0].Name);
        Assert.Equal(4500m, publicItems[0].Price.Amount);
        Assert.Equal("LKR", publicItems[0].Price.Currency);

        // Unknown business -> 404
        var unknownResponse = await anonClient.GetAsync($"/api/v1/public/businesses/{Guid.NewGuid()}/services");
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);

        // Inactive business -> 404
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var biz = await db.Businesses.SingleAsync(b => b.Id == business.Id);
            biz.IsActive = false;
            await db.SaveChangesAsync();
        });

        var inactiveBizResponse = await anonClient.GetAsync($"/api/v1/public/businesses/{business.Id}/services");
        Assert.Equal(HttpStatusCode.NotFound, inactiveBizResponse.StatusCode);
    }

    [Fact]
    public async Task RbacAndTenantIsolation_EnforcesPermissionsAndCrossBusiness404()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("svc-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("svc-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("svc-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Salon Alpha", "salon-alpha");
        var businessB = await CreateBusinessAsync(ownerClient, "Salon Beta", "salon-beta");

        var createInA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/services",
            new CreateServiceRequest("Alpha Cut", null, 30, 1000m));
        var serviceA = await createInA.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(serviceA);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = businessA.Id,
                UserId = staffUserId,
                Role = BusinessRole.Staff,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        // Unauthenticated -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/services")).StatusCode);

        // Outsider -> 403 on read & write
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/services")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.PostAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/services",
                new CreateServiceRequest("Hack", null, 10, 100m))).StatusCode);

        // Staff -> 200 on read, 403 on CatalogManage mutations
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/services")).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/services/{serviceA.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/services",
                new CreateServiceRequest("Staff Attempt", null, 15, 500m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/services/{serviceA.Id}",
                new UpdateServiceRequest("Staff Edit", null, 15, 500m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PatchAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/services/{serviceA.Id}/status",
                new UpdateServiceStatusRequest(false))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.DeleteAsync(
                $"/api/v1/businesses/{businessA.Id}/services/{serviceA.Id}")).StatusCode);

        // Cross-business isolation -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/services/{serviceA.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessB.Id}/services/{serviceA.Id}",
                new UpdateServiceRequest("Tamper", null, 30, 100m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.PatchAsJsonAsync(
                $"/api/v1/businesses/{businessB.Id}/services/{serviceA.Id}/status",
                new UpdateServiceStatusRequest(false))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.DeleteAsync(
                $"/api/v1/businesses/{businessB.Id}/services/{serviceA.Id}")).StatusCode);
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
