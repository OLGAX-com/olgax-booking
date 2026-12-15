using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class CustomersEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public CustomersEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CrudLifecycle_CreateGetUpdateListSearchAndSort_WorksEndToEnd()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("cust-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Salon One", "salon-one");

        // Create
        var createResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("  Nimal Perera ", " Nimal@Example.COM ", " 0771234567 ", " Prefers morning "));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(created);
        Assert.Equal($"/api/v1/businesses/{business.Id}/customers/{created.Id}", createResponse.Headers.Location?.OriginalString);
        Assert.Equal("Nimal Perera", created.FullName);
        Assert.Equal("Nimal@Example.COM", created.Email);
        Assert.Equal("0771234567", created.Phone);
        Assert.Equal("Prefers morning", created.Notes);

        // Create second customer for sorting & search
        var secondResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Amal Silva", "amal@example.com", "0719876543", null));
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        // GetById
        var getResponse = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/customers/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);

        // Update
        var updateResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers/{created.Id}",
            new UpdateCustomerRequest("Nimal K. Perera", "nimal.k@example.com", "0770000000", "Updated note"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Nimal K. Perera", updated.FullName);
        Assert.Equal("nimal.k@example.com", updated.Email);

        // List with descending sort
        var listResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/customers?page=1&pageSize=10&sortBy=fullName&sortDirection=desc");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var page = await listResponse.Content.ReadFromJsonAsync<PagedResponse<BusinessCustomerResponse>>(ApiJsonOptions);
        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal("Nimal K. Perera", page.Items[0].FullName);
        Assert.Equal("Amal Silva", page.Items[1].FullName);

        // Search
        var searchResponse = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/customers?search=071987");
        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        var searchPage = await searchResponse.Content.ReadFromJsonAsync<PagedResponse<BusinessCustomerResponse>>(ApiJsonOptions);
        Assert.NotNull(searchPage);
        Assert.Single(searchPage.Items);
        Assert.Equal("Amal Silva", searchPage.Items[0].FullName);
    }

    [Fact]
    public async Task CreateCustomer_WithMultipleNullAndWhitespaceEmails_SucceedsInSameBusiness()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("walkin-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Walkin Shop", "walkin-shop");

        var first = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Walk-in One", null, null, null));
        var second = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Walk-in Two", "   ", "0771112222", null));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var secondBody = await second.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(secondBody);
        Assert.Null(secondBody.Email);
    }

    [Fact]
    public async Task DuplicateNonNullEmail_Returns409InSameBusiness_AndSucceedsInDifferentBusiness()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("dup-owner@olgax.test");
        var businessA = await CreateBusinessAsync(ownerClient, "Biz A", "biz-a");
        var businessB = await CreateBusinessAsync(ownerClient, "Biz B", "biz-b");

        var firstA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/customers",
            new CreateCustomerRequest("Guest A", "guest@olgax.test", null, null));
        Assert.Equal(HttpStatusCode.Created, firstA.StatusCode);

        // Same business, different casing -> 409 Conflict
        var dupA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/customers",
            new CreateCustomerRequest("Guest A Duplicate", "GUEST@OLGAX.TEST", null, null));
        Assert.Equal(HttpStatusCode.Conflict, dupA.StatusCode);
        Assert.Equal("application/problem+json", dupA.Content.Headers.ContentType?.MediaType);

        // Different business, same email -> 201 Created
        var firstB = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessB.Id}/customers",
            new CreateCustomerRequest("Guest B", "guest@olgax.test", null, null));
        Assert.Equal(HttpStatusCode.Created, firstB.StatusCode);
    }

    [Fact]
    public async Task CrossBusinessCustomerAccess_Returns404NotFound()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("iso-owner@olgax.test");
        var businessA = await CreateBusinessAsync(ownerClient, "Tenant A", "tenant-a");
        var businessB = await CreateBusinessAsync(ownerClient, "Tenant B", "tenant-b");

        var createInA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/customers",
            new CreateCustomerRequest("Customer A", "cust-a@olgax.test", null, null));
        var customerA = await createInA.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(customerA);

        var crossGet = await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/customers/{customerA.Id}");
        Assert.Equal(HttpStatusCode.NotFound, crossGet.StatusCode);

        var crossPut = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessB.Id}/customers/{customerA.Id}",
            new UpdateCustomerRequest("Tampered", null, null, null));
        Assert.Equal(HttpStatusCode.NotFound, crossPut.StatusCode);
    }

    [Fact]
    public async Task StaffAndOutsider_Receive403Forbidden_AndUnauthenticatedReceives401()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("cust-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("cust-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("cust-rbac-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "RBAC Clinic", "rbac-clinic");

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

        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync($"/api/v1/businesses/{business.Id}/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.GetAsync($"/api/v1/businesses/{business.Id}/customers")).StatusCode);

        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync($"/api/v1/businesses/{business.Id}/customers")).StatusCode);
    }

    [Fact]
    public async Task ResolveOrCreateCustomerAsync_ReusesExistingCustomerWithoutOverwritingAndAllowsNullEmailWalkIns()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("d7-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "D7 Studio", "d7-studio");

        using var scope = _fixture.Factory.Services.CreateScope();
        var customerService = scope.ServiceProvider.GetRequiredService<IBusinessCustomerService>();

        var initial = await customerService.ResolveOrCreateCustomerAsync(
            business.Id,
            fullName: "Kasun Fernando",
            email: "kasun@olgax.test",
            phone: "0771111111",
            requireEmail: true);

        // Repeat booking with uppercase email & different name/phone -> reuses without overwriting
        var reused = await customerService.ResolveOrCreateCustomerAsync(
            business.Id,
            fullName: "Kasun Changed",
            email: "  KASUN@OLGAX.TEST ",
            phone: "0779999999",
            requireEmail: true);

        Assert.Equal(initial.Id, reused.Id);
        Assert.Equal("Kasun Fernando", reused.FullName);
        Assert.Equal("0771111111", reused.Phone);

        // Walk-in bookings with null email create distinct customers
        var walkIn1 = await customerService.ResolveOrCreateCustomerAsync(
            business.Id,
            fullName: "Walkin One",
            email: null,
            phone: null,
            requireEmail: false);
        var walkIn2 = await customerService.ResolveOrCreateCustomerAsync(
            business.Id,
            fullName: "Walkin Two",
            email: "  ",
            phone: null,
            requireEmail: false);

        Assert.NotEqual(walkIn1.Id, walkIn2.Id);
        Assert.Null(walkIn1.Email);
        Assert.Null(walkIn2.Email);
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
