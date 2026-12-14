using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Smoke;

[Collection(PostgresTestCollection.Name)]
public sealed class ApiSmokeTests
{
    private readonly ApiTestFactory _factory;

    public ApiSmokeTests(PostgresTestFixture fixture)
    {
        _factory = fixture.Factory;
    }

    [Fact]
    public async Task Health_Returns200Ok_WhenDatabaseIsReachable()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = payload.RootElement;

        Assert.Equal("Healthy", root.GetProperty("status").GetString());
        Assert.Equal("Connected", root.GetProperty("database").GetString());
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetails()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(ApiTestFactory.AuthProbeRoute);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = payload.RootElement;

        Assert.Equal(401, root.GetProperty("status").GetInt32());
        Assert.Equal("Unauthorized", root.GetProperty("title").GetString());
        Assert.True(
            root.TryGetProperty("traceId", out var traceId)
            && !string.IsNullOrWhiteSpace(traceId.GetString()));
    }

    [Fact]
    public async Task ProtectedEndpoint_WithValidJwt_Returns200AndResolvesCurrentUser()
    {
        var scenario = MultiBusinessTestScenario.Create();
        var actor = scenario.OwnerA;

        using var client = actor.CreateClient(_factory);

        var response = await client.GetAsync(ApiTestFactory.AuthProbeRoute);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var probe = await response.Content.ReadFromJsonAsync<AuthProbeResponse>();
        Assert.NotNull(probe);
        Assert.True(probe.IsAuthenticated);
        Assert.Equal(actor.UserId, probe.UserId);
        Assert.Equal(actor.Email, probe.Email);
    }
}
