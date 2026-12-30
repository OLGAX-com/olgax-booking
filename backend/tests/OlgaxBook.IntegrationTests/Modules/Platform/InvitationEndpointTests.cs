using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class InvitationEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private const string Accept = "/api/v1/invitations/accept";
    private const string Email = "invitee@example.test";
    private readonly Inbox _mail = new();
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _owner = null!;
    private Guid _business;
    private string Invite => $"/api/v1/businesses/{_business}/members/invitations";

    private sealed class Inbox : IEmailSender
    {
        public string Token { get; private set; } = "";
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Token = message.HtmlBody.Split("#token=")[1].Split('"')[0];
            return Task.CompletedTask;
        }
    }

    private async Task<HttpClient> RegisterAsync(string email)
    {
        var client = _app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterUserRequest("Tester", email, "Password123"));
        response.EnsureSuccessStatusCode();
        var user = (await response.Content.ReadFromJsonAsync<UserResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            TestAuthHelper.CreateBearerToken(user.Id, email));
        return client;
    }

    public async Task InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
        _app = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(_mail)));
        _owner = await RegisterAsync("owner@example.test");
        _business = await CreateBusinessAsync("salon");
    }

    private async Task<Guid> CreateBusinessAsync(string slug)
    {
        var response = await _owner.PostAsJsonAsync("/api/v1/businesses",
            new { name = "Test Salon", slug, timeZone = "Asia/Colombo", currency = "LKR" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<Guid> StaffAsync(Guid businessId)
    {
        var id = Guid.NewGuid();
        await fixture.ExecuteDbContextAsync(async db =>
        {
            db.StaffMembers.Add(new StaffMember { Id = id, BusinessId = businessId, FullName = "Staff Test" });
            await db.SaveChangesAsync();
        });
        return id;
    }

    public async Task DisposeAsync()
    {
        _owner?.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task RegisterAndAccept_LinksStaff_HashesToken_AndPreventsReplay()
    {
        var staffMemberId = await StaffAsync(_business);
        var request = new { email = Email, role = "staff", staffMemberId };
        var sent = await _owner.PostAsJsonAsync(Invite, request);
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        Assert.Equal(64, _mail.Token.Length);
        Assert.DoesNotContain(_mail.Token, await sent.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await _owner.PostAsJsonAsync(Invite, request)).StatusCode);
        using var guest = _app.CreateClient();
        var accept = new { token = _mail.Token, fullName = "New Member", password = "Password123" };
        (await guest.PostAsJsonAsync("/api/v1/invitations/preview", new { accept.token })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await guest.PostAsJsonAsync(Accept, accept with { password = "weak" })).StatusCode);
        var results = await Task.WhenAll(guest.PostAsJsonAsync(Accept, accept), guest.PostAsJsonAsync(Accept, accept));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await guest.PostAsJsonAsync("/api/v1/invitations/preview", new { accept.token })).StatusCode);
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var invite = await db.BusinessInvitations.SingleAsync();
            Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_mail.Token))), invite.TokenHash);
            Assert.NotNull(invite.AcceptedAt);
            var account = await db.Users.SingleAsync(u => u.Email == Email);
            Assert.Equal(account.Id, (await db.StaffMembers.SingleAsync()).UserId);
            Assert.True(await db.BusinessMemberships.AnyAsync(m => m.BusinessId == _business && m.UserId == account.Id));
            Assert.Equal(2, await db.BusinessAuditLogs.CountAsync(l => l.EntityId == invite.Id));
        });
        Assert.Equal(HttpStatusCode.Conflict,
            (await _owner.PostAsJsonAsync(Invite, request with { email = "other@example.test" })).StatusCode);
    }

    [Fact]
    public async Task ExistingUser_MustMatchEmail_AndCanReactivateOneMembership()
    {
        using var member = await RegisterAsync(Email);
        var request = new { email = Email, role = "admin" };
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Invite, request)).StatusCode);
        (await _owner.PostAsJsonAsync(Invite, request)).EnsureSuccessStatusCode();
        var body = new { token = _mail.Token };
        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.PostAsJsonAsync(Accept, body)).StatusCode);
        var accepted = await member.PostAsJsonAsync(Accept, body);
        accepted.EnsureSuccessStatusCode();
        var id = (await accepted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await _owner.PostAsJsonAsync(Invite, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Invite,
            new { email = "other@example.test", role = "owner" })).StatusCode);
        (await _owner.DeleteAsync($"/api/v1/businesses/{_business}/members/{id}")).EnsureSuccessStatusCode();
        (await _owner.PostAsJsonAsync(Invite, request)).EnsureSuccessStatusCode();
        (await member.PostAsJsonAsync(Accept, new { token = _mail.Token })).EnsureSuccessStatusCode();
        Assert.Null(await fixture.ExecuteDbContextAsync(db => db.BusinessMemberships
            .Where(m => m.Id == id).Select(m => m.RevokedAt).SingleAsync()));
    }

    [Fact]
    public async Task CrossBusinessStaff_AndExpiredTokens_AreRejected()
    {
        var otherStaff = await StaffAsync(await CreateBusinessAsync("second-salon"));
        var request = new { email = Email, role = "staff" };
        Assert.Equal(HttpStatusCode.BadRequest, (await _owner.PostAsJsonAsync(Invite,
            new { request.email, request.role, staffMemberId = otherStaff })).StatusCode);
        (await _owner.PostAsJsonAsync(Invite, request)).EnsureSuccessStatusCode();
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            await db.BusinessInvitations.Where(i => i.BusinessId == _business)
                .ExecuteUpdateAsync(set => set.SetProperty(i => i.CreatedAt, now.AddDays(-8))
                    .SetProperty(i => i.ExpiresAt, now.AddDays(-1)));
        });
        using var guest = _app.CreateClient();
        var response = await guest.PostAsJsonAsync(Accept,
            new { token = _mail.Token, fullName = "Expired", password = "Password123" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("expired", await response.Content.ReadAsStringAsync());
        Assert.False(await fixture.ExecuteDbContextAsync(db => db.Users.AnyAsync(u => u.Email == Email)));
        Assert.Equal(HttpStatusCode.Created, (await _owner.PostAsJsonAsync(Invite, request)).StatusCode);
    }
}
