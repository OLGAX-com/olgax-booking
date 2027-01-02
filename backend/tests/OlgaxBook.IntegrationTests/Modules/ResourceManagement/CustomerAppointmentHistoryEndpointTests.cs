using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class CustomerAppointmentHistoryEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly MultiBusinessTestScenario _actors = MultiBusinessTestScenario.Create();
    private readonly Guid _customer = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _empty = Guid.NewGuid();
    private readonly Guid _foreign = Guid.NewGuid();
    private readonly Guid _staff = Guid.NewGuid();
    private readonly Guid _secondStaff = Guid.NewGuid();
    private readonly Guid _assigned = Guid.NewGuid();
    private readonly TestActor _unlinked = new(Guid.NewGuid(), "unlinked@example.test", "Staff");
    private string PathFor(Guid customer) =>
        $"/api/v1/businesses/{_actors.BusinessAId}/customers/{customer}/appointments";

    public Task DisposeAsync() => Task.CompletedTask;

    public async Task InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var business = _actors.BusinessAId;
            var otherBusiness = _actors.BusinessBId;
            var now = DateTimeOffset.UtcNow;
            foreach (var id in new[] { business, otherBusiness })
            {
                db.Businesses.Add(new Business
                {
                    Id = id, Name = "Studio", Slug = $"studio-{id:N}", TimeZone = "Asia/Colombo", Currency = "LKR"
                });
            }

            void Member(TestActor actor, Guid id, BusinessRole role)
            {
                db.Users.Add(new ApplicationUser
                {
                    Id = actor.UserId, Email = actor.Email, UserName = actor.Email, FullName = actor.RoleLabel,
                    NormalizedEmail = actor.Email.ToUpperInvariant(), NormalizedUserName = actor.Email.ToUpperInvariant(),
                    SecurityStamp = Guid.NewGuid().ToString("N"), IsActive = true
                });
                db.BusinessMemberships.Add(new BusinessMembership
                {
                    Id = Guid.NewGuid(), BusinessId = id, UserId = actor.UserId, Role = role, JoinedAt = now
                });
            }

            Member(_actors.OwnerA, business, BusinessRole.Owner);
            Member(_actors.AdminA, business, BusinessRole.Admin);
            Member(_actors.StaffA, business, BusinessRole.Staff);
            Member(_unlinked, business, BusinessRole.Staff);
            Member(_actors.OwnerB, otherBusiness, BusinessRole.Owner);
            foreach (var id in new[] { _customer, _other, _empty, _foreign })
            {
                db.BusinessCustomers.Add(new BusinessCustomer
                {
                    Id = id, BusinessId = id == _foreign ? otherBusiness : business,
                    FullName = "Same Name", Notes = "Private profile note"
                });
            }

            db.StaffMembers.AddRange(
                new StaffMember { Id = _staff, BusinessId = business, FullName = "Alex", UserId = _actors.StaffA.UserId },
                new StaffMember { Id = _secondStaff, BusinessId = business, FullName = "Sam" });

            var service = new Service
            {
                Id = Guid.NewGuid(), BusinessId = business, Name = "Cut", DurationMinutes = 30, Price = 1000
            };
            db.Services.Add(service);

            void Book(Guid id, Guid customer, Guid staff, DateTimeOffset start, int count = 1)
            {
                db.Appointments.Add(new Appointment
                {
                    Id = id, BusinessId = business, BusinessCustomerId = customer,
                    StartAt = start, EndAt = start.AddMinutes(30 * count),
                    Status = start < now ? AppointmentStatus.Completed : AppointmentStatus.Confirmed,
                    BookingSource = BookingSource.InternalStaff, TotalAmount = service.Price * count, Currency = "LKR"
                });
                for (var i = 1; i <= count; i++)
                {
                    db.AppointmentServices.Add(new AppointmentService
                    {
                        Id = Guid.NewGuid(), BusinessId = business, AppointmentId = id, ServiceId = service.Id,
                        StaffMemberId = staff, SequenceOrder = i, ServiceNameSnapshot = service.Name,
                        DurationMinutesSnapshot = service.DurationMinutes, UnitPriceSnapshot = service.Price,
                        StartAt = start.AddMinutes(30 * (i - 1)), EndAt = start.AddMinutes(30 * i)
                    });
                }
            }

            Book(_assigned, _customer, _staff, now.AddDays(-1), 2);
            Book(Guid.NewGuid(), _customer, _secondStaff, now.AddDays(1));
            Book(Guid.NewGuid(), _other, _secondStaff, now.AddDays(2));
            await db.SaveChangesAsync();
            service.Name = "New catalogue name";
            service.DurationMinutes = 45;
            service.Price = 2000;
            await db.SaveChangesAsync();
        });
    }

    private static async Task<PagedResponse<AppointmentListItemResponse>> ReadAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Private profile note", content);
        return Assert.IsType<PagedResponse<AppointmentListItemResponse>>(
            JsonSerializer.Deserialize<PagedResponse<AppointmentListItemResponse>>(content, Json));
    }

    [Fact]
    public async Task ManagersSeeOnlyRouteCustomer_WithPastAndUpcomingSnapshotsAndStablePaging()
    {
        foreach (var actor in new[] { _actors.OwnerA, _actors.AdminA })
        {
            using var client = actor.CreateClient(fixture.Factory);
            var path = PathFor(_customer);
            var page = await ReadAsync(client, $"{path}?customerId={_other}&sortBy=startsAtUtc&sortDirection=desc");
            Assert.Equal(2, page.TotalCount);
            Assert.All(page.Items, item => Assert.Equal(_customer, item.Customer.Id));
            Assert.Equal(AppointmentStatus.Confirmed, page.Items[0].Status);
            var past = page.Items[1];
            Assert.Equal(AppointmentStatus.Completed, past.Status);
            Assert.Equal(_assigned, past.Id);
            Assert.Equal(new[] { 1, 2 }, past.Services.Select(s => s.SequenceOrder));
            Assert.All(past.Services, segment =>
            {
                Assert.Equal("Cut", segment.ServiceName);
                Assert.Equal(30, segment.DurationMinutes);
                Assert.Equal(1000m, segment.UnitPrice.Amount);
                Assert.Equal("LKR", segment.UnitPrice.Currency);
            });
            var second = await ReadAsync(client, $"{path}?page=2&pageSize=1&sortDirection=desc");
            Assert.Equal(2, second.TotalPages);
            Assert.Equal(past.Id, Assert.Single(second.Items).Id);
            Assert.Empty((await ReadAsync(client, PathFor(_empty))).Items);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(PathFor(_foreign))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(PathFor(Guid.NewGuid()))).StatusCode);
        }
    }

    [Fact]
    public async Task EqualStartTimes_UseAppointmentIdToKeepPagesStable()
    {
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var start = DateTimeOffset.UtcNow.AddDays(3);
            foreach (var booking in db.Appointments.Where(a => a.BusinessCustomerId == _customer))
            {
                var duration = booking.EndAt - booking.StartAt;
                booking.StartAt = start;
                booking.EndAt = start + duration;
                booking.Status = AppointmentStatus.Confirmed;
            }
            foreach (var segment in db.AppointmentServices.Where(s => s.Appointment.BusinessCustomerId == _customer))
            {
                segment.StartAt = start.AddMinutes(30 * (segment.SequenceOrder - 1));
                segment.EndAt = segment.StartAt.AddMinutes(30);
            }
            await db.SaveChangesAsync();
        });

        using var owner = _actors.OwnerA.CreateClient(fixture.Factory);
        var path = $"{PathFor(_customer)}?pageSize=1&sortBy=startsAtUtc&sortDirection=desc";
        var first = Assert.Single((await ReadAsync(owner, $"{path}&page=1")).Items);
        var second = Assert.Single((await ReadAsync(owner, $"{path}&page=2")).Items);
        Assert.Equal(first.StartsAtUtc, second.StartsAtUtc);
        Assert.True(first.Id.CompareTo(second.Id) < 0);
    }

    [Fact]
    public async Task StaffScopeCannotBeOverridden_AndIsRecheckedAfterReassignment()
    {
        using var client = _actors.StaffA.CreateClient(fixture.Factory);
        var path = PathFor(_customer);
        var page = await ReadAsync(client, $"{path}?staffMemberId={_secondStaff}");
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(_assigned, Assert.Single(page.Items).Id);
        foreach (var id in new[] { _other, _empty, _foreign, Guid.NewGuid() })
        {
            var hidden = await ReadAsync(client, PathFor(id));
            Assert.Empty(hidden.Items);
            Assert.Equal(0, hidden.TotalCount);
        }
        using var unlinked = _unlinked.CreateClient(fixture.Factory);
        Assert.Empty((await ReadAsync(unlinked, path)).Items);
        await fixture.ExecuteDbContextAsync(async db =>
        {
            foreach (var segment in db.AppointmentServices.Where(s => s.AppointmentId == _assigned))
                segment.StaffMemberId = _secondStaff;
            await db.SaveChangesAsync();
        });
        Assert.Empty((await ReadAsync(client, path)).Items);
    }

    [Fact]
    public async Task AnonymousAndNonMemberRequestsAreDenied()
    {
        using var anonymous = fixture.Factory.CreateClient();
        using var outsider = _actors.OwnerB.CreateClient(fixture.Factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(PathFor(_customer))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(PathFor(_customer))).StatusCode);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("sortBy=customerId")]
    [InlineData("sortDirection=random")]
    public async Task InvalidPagingOrSorting_ReturnsValidationProblem(string query)
    {
        using var owner = _actors.OwnerA.CreateClient(fixture.Factory);
        var response = await owner.GetAsync($"{PathFor(_customer)}?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("errors", out _));
    }
}
