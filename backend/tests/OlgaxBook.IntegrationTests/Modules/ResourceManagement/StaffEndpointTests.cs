using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;
using StaffServiceEntity = OlgaxBook.Domain.Modules.ResourceManagement.Entities.StaffService;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class StaffEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public StaffEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CrudLifecycle_AllowsNullOptionalFields_AndSupportsUpdateStatusSearchAndSort()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("staff-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Studio Luxe", "studio-luxe");

        // Create with all optional fields null (no login UserId, Email, Phone, or JobTitle)
        var createNoPii = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("  Amal Stylist ", null, "   ", null));
        Assert.Equal(HttpStatusCode.Created, createNoPii.StatusCode);
        var amal = await createNoPii.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(amal);
        Assert.Equal($"/api/v1/businesses/{business.Id}/staff/{amal.Id}", createNoPii.Headers.Location?.OriginalString);
        Assert.Equal("Amal Stylist", amal.FullName);
        Assert.Null(amal.UserId);
        Assert.Null(amal.Email);
        Assert.Null(amal.Phone);
        Assert.Null(amal.JobTitle);
        Assert.True(amal.IsActive);

        // Create second staff member with full contact details
        var createSecond = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Zara Colorist", "zara@olgax.test", "0771234567", "Lead Colorist"));
        Assert.Equal(HttpStatusCode.Created, createSecond.StatusCode);
        var zara = await createSecond.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(zara);

        // Get by id
        var getResponse = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/staff/{amal.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(amal.Id, fetched.Id);

        // Update
        var updateResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{amal.Id}",
            new UpdateStaffMemberRequest("Amal Senior", "amal@olgax.test", "0710000000", "Master Barber"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Amal Senior", updated.FullName);
        Assert.Equal("Master Barber", updated.JobTitle);

        // Status toggle -> inactive
        var statusResponse = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{zara.Id}/status",
            new UpdateStaffStatusRequest(false));
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var deactivated = await statusResponse.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(deactivated);
        Assert.False(deactivated.IsActive);

        // List with sortBy=fullName desc, isActive filter & search
        var sortedResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff?sortBy=fullName&sortDirection=desc");
        Assert.Equal(HttpStatusCode.OK, sortedResponse.StatusCode);
        var sortedPage = await sortedResponse.Content.ReadFromJsonAsync<PagedResponse<StaffMemberResponse>>(ApiJsonOptions);
        Assert.NotNull(sortedPage);
        Assert.Equal(2, sortedPage.TotalCount);
        Assert.Equal(zara.Id, sortedPage.Items[0].Id);
        Assert.Equal(amal.Id, sortedPage.Items[1].Id);

        var activeSearchResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff?isActive=true&search=barber");
        var searchPage = await activeSearchResponse.Content.ReadFromJsonAsync<PagedResponse<StaffMemberResponse>>(ApiJsonOptions);
        Assert.NotNull(searchPage);
        Assert.Single(searchPage.Items);
        Assert.Equal(amal.Id, searchPage.Items[0].Id);
    }

    [Fact]
    public async Task Create_WithInvalidNameOrEmail_Returns400ValidationProblemDetails()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("staff-val-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Val Spa", "val-spa");

        var invalidResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest(" ", "bad-email", null, null));

        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);
        Assert.Equal("application/problem+json", invalidResp.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await invalidResp.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("fullName", out _));
        Assert.True(errors.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Delete_UnreferencedStaffHardDeletes_WhileReferencedStaffSoftDeactivates()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("staff-del-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Retention Studio", "retention-studio");

        var unrefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Temp Helper", null, null, null));
        var unrefStaff = await unrefResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(unrefStaff);

        var svcRefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Service Assigned Staff", null, null, null));
        var svcRefStaff = await svcRefResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(svcRefStaff);

        var apptRefResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Booked Staff", null, null, null));
        var apptRefStaff = await apptRefResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(apptRefStaff);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var serviceId = Guid.NewGuid();
            db.Services.Add(new Service
            {
                Id = serviceId,
                BusinessId = business.Id,
                Name = "Classic Cut",
                DurationMinutes = 30,
                Price = 1500m,
                IsActive = true
            });

            db.StaffServices.Add(new StaffServiceEntity
            {
                BusinessId = business.Id,
                StaffMemberId = svcRefStaff.Id,
                ServiceId = serviceId,
                CreatedAt = DateTimeOffset.UtcNow
            });

            var customerId = Guid.NewGuid();
            db.BusinessCustomers.Add(new BusinessCustomer
            {
                Id = customerId,
                BusinessId = business.Id,
                FullName = "Walkin Customer"
            });

            var startAt = DateTimeOffset.UtcNow.AddDays(1);
            var endAt = startAt.AddMinutes(30);
            var appointmentId = Guid.NewGuid();
            db.Appointments.Add(new Appointment
            {
                Id = appointmentId,
                BusinessId = business.Id,
                BusinessCustomerId = customerId,
                StartAt = startAt,
                EndAt = endAt,
                Status = AppointmentStatus.Completed,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = 1500m
            });

            db.AppointmentServices.Add(new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                AppointmentId = appointmentId,
                ServiceId = serviceId,
                StaffMemberId = apptRefStaff.Id,
                SequenceOrder = 1,
                ServiceNameSnapshot = "Classic Cut",
                DurationMinutesSnapshot = 30,
                UnitPriceSnapshot = 1500m,
                StartAt = startAt,
                EndAt = endAt
            });

            await db.SaveChangesAsync();
        });

        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{business.Id}/staff/{unrefStaff.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{business.Id}/staff/{svcRefStaff.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{business.Id}/staff/{apptRefStaff.Id}")).StatusCode);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            Assert.Null(await db.StaffMembers.AsNoTracking().SingleOrDefaultAsync(s => s.Id == unrefStaff.Id));

            var svcStaffRow = await db.StaffMembers.AsNoTracking().SingleOrDefaultAsync(s => s.Id == svcRefStaff.Id);
            Assert.NotNull(svcStaffRow);
            Assert.False(svcStaffRow.IsActive);

            var apptStaffRow = await db.StaffMembers.AsNoTracking().SingleOrDefaultAsync(s => s.Id == apptRefStaff.Id);
            Assert.NotNull(apptStaffRow);
            Assert.False(apptStaffRow.IsActive);

            Assert.True(await db.AppointmentServices.AsNoTracking().AnyAsync(a => a.StaffMemberId == apptRefStaff.Id));
        });
    }

    [Fact]
    public async Task PublicStaff_ExcludesPii_SupportsServiceFilter_AndReturns404ForInactiveBusiness()
    {
        var (ownerClient, ownerUserId) = await CreateAuthenticatedUserClientAsync("staff-pub-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Public Salon", "public-salon");

        var activeQualifiedResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Dinu Perera", "dinu@secret.test", "0779998888", "Senior Stylist"));
        var activeQualified = await activeQualifiedResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(activeQualified);

        var activeOtherResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Ruwan Silva", "ruwan@secret.test", "0711112222", "Massage Therapist"));
        var activeOther = await activeOtherResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(activeOther);

        var inactiveResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff",
            new CreateStaffMemberRequest("Former Staff", "former@secret.test", null, null));
        var inactiveStaff = await inactiveResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(inactiveStaff);

        await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{inactiveStaff.Id}/status",
            new UpdateStaffStatusRequest(false));

        Guid targetServiceId = Guid.Empty;
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            // Link ownerUserId to verify UserId is also never exposed publicly
            var staffEntity = await db.StaffMembers.SingleAsync(s => s.Id == activeQualified.Id);
            staffEntity.UserId = ownerUserId;

            targetServiceId = Guid.NewGuid();
            db.Services.Add(new Service
            {
                Id = targetServiceId,
                BusinessId = business.Id,
                Name = "Hair Coloring",
                DurationMinutes = 90,
                Price = 5000m,
                IsActive = true
            });

            db.StaffServices.Add(new StaffServiceEntity
            {
                BusinessId = business.Id,
                StaffMemberId = activeQualified.Id,
                ServiceId = targetServiceId,
                CreatedAt = DateTimeOffset.UtcNow
            });

            await db.SaveChangesAsync();
        });

        using var anonClient = _fixture.Factory.CreateClient();

        // 1. All active staff without PII
        var allPublicResp = await anonClient.GetAsync($"/api/v1/public/businesses/{business.Id}/staff");
        Assert.Equal(HttpStatusCode.OK, allPublicResp.StatusCode);

        var rawJson = await allPublicResp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(rawJson);
        Assert.Equal(2, doc.RootElement.GetArrayLength());
        foreach (var element in doc.RootElement.EnumerateArray())
        {
            Assert.True(element.TryGetProperty("id", out _));
            Assert.True(element.TryGetProperty("fullName", out _));
            Assert.True(element.TryGetProperty("jobTitle", out _));
            Assert.False(element.TryGetProperty("email", out _));
            Assert.False(element.TryGetProperty("phone", out _));
            Assert.False(element.TryGetProperty("userId", out _));
        }

        // 2. Filter by serviceId returns only active staff qualified for that service
        var filteredResp = await anonClient.GetAsync($"/api/v1/public/businesses/{business.Id}/staff?serviceId={targetServiceId}");
        Assert.Equal(HttpStatusCode.OK, filteredResp.StatusCode);
        var filteredItems = await filteredResp.Content.ReadFromJsonAsync<List<PublicStaffMemberResponse>>(ApiJsonOptions);
        Assert.NotNull(filteredItems);
        var single = Assert.Single(filteredItems);
        Assert.Equal(activeQualified.Id, single.Id);

        // 3. Inactive business -> 404
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var biz = await db.Businesses.SingleAsync(b => b.Id == business.Id);
            biz.IsActive = false;
            await db.SaveChangesAsync();
        });

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await anonClient.GetAsync($"/api/v1/public/businesses/{business.Id}/staff")).StatusCode);
    }

    [Fact]
    public async Task StaffLinkingService_EnforcesSameBusinessAndUniqueness_InPostgres()
    {
        var (ownerClient, ownerUserId) = await CreateAuthenticatedUserClientAsync("link-owner@olgax.test");
        var (_, secondUserId) = await CreateAuthenticatedUserClientAsync("link-member@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Link Alpha", "link-alpha");
        var businessB = await CreateBusinessAsync(ownerClient, "Link Beta", "link-beta");

        var staff1Resp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff",
            new CreateStaffMemberRequest("Staff One", null, null, null));
        var staff1 = await staff1Resp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff1);

        var staff2Resp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff",
            new CreateStaffMemberRequest("Staff Two", null, null, null));
        var staff2 = await staff2Resp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff2);

        using var scope = _fixture.Factory.Services.CreateScope();
        var linkingService = scope.ServiceProvider.GetRequiredService<IStaffLinkingService>();

        // 1. Cross-business attempt -> NotFoundException
        await Assert.ThrowsAsync<NotFoundException>(() =>
            linkingService.LinkUserAsync(businessB.Id, staff1.Id, ownerUserId));

        // 2. Link ownerUserId to staff1 in businessA -> succeeds
        var linked = await linkingService.LinkUserAsync(businessA.Id, staff1.Id, ownerUserId);
        Assert.Equal(ownerUserId, linked.UserId);

        // 3. Idempotent when linking same user again
        var idempotent = await linkingService.LinkUserAsync(businessA.Id, staff1.Id, ownerUserId);
        Assert.Equal(ownerUserId, idempotent.UserId);

        // 4. Linking another user to staff1 -> ConflictException (STAFF_ALREADY_LINKED)
        var staffConflict = await Assert.ThrowsAsync<ConflictException>(() =>
            linkingService.LinkUserAsync(businessA.Id, staff1.Id, secondUserId));
        Assert.Equal("STAFF_ALREADY_LINKED", staffConflict.ErrorCode);

        // 5. Linking ownerUserId to staff2 in same business -> ConflictException (USER_ALREADY_LINKED_TO_STAFF)
        var userConflict = await Assert.ThrowsAsync<ConflictException>(() =>
            linkingService.LinkUserAsync(businessA.Id, staff2.Id, ownerUserId));
        Assert.Equal("USER_ALREADY_LINKED_TO_STAFF", userConflict.ErrorCode);

        // 6. FindByUserId & Unlink
        var found = await linkingService.FindByUserIdAsync(businessA.Id, ownerUserId);
        Assert.NotNull(found);
        Assert.Equal(staff1.Id, found.Id);

        var unlinked = await linkingService.UnlinkUserAsync(businessA.Id, staff1.Id);
        Assert.Null(unlinked.UserId);
        Assert.Null(await linkingService.FindByUserIdAsync(businessA.Id, ownerUserId));
    }

    [Fact]
    public async Task RbacAndTenantIsolation_EnforcesPermissionsAndCrossBusiness404()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("staff-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("staff-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("staff-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Salon RBAC A", "salon-rbac-a");
        var businessB = await CreateBusinessAsync(ownerClient, "Salon RBAC B", "salon-rbac-b");

        var createInA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff",
            new CreateStaffMemberRequest("Member A", null, null, null));
        var staffA = await createInA.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staffA);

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

        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff")).StatusCode);

        // Staff -> 200 on read, 403 on CatalogManage writes
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff")).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff",
                new CreateStaffMemberRequest("Blocked", null, null, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}",
                new UpdateStaffMemberRequest("Blocked", null, null, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PatchAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/status",
                new UpdateStaffStatusRequest(false))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.DeleteAsync($"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}")).StatusCode);

        // Cross-business -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/staff/{staffA.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessB.Id}/staff/{staffA.Id}",
                new UpdateStaffMemberRequest("Tamper", null, null, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.DeleteAsync($"/api/v1/businesses/{businessB.Id}/staff/{staffA.Id}")).StatusCode);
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
