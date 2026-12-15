using OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;
using OlgaxBook.Application.BusinessManagement.Dashboard.Services;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class DashboardOverviewServiceTests
{
    private sealed class FakeCurrentUser(Guid? userId) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email => "viewer@olgax.test";
        public bool IsAuthenticated => UserId.HasValue;
    }

    private sealed class FakeAuthorizationService(BusinessRole role, Guid userId)
        : IBusinessAuthorizationService
    {
        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
        {
            if (!BusinessPermissionMatrix.HasPermission(role, permission))
            {
                throw new ForbiddenException("Forbidden");
            }

            return Task.FromResult(new ActiveBusinessMembership(businessId, userId, role));
        }

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => AuthorizeAsync(businessId, BusinessPermissions.BusinessAccess, cancellationToken);

        public void EnsureResourceBelongsToBusiness(
            Guid expectedBusinessId,
            Guid? resourceBusinessId,
            string resourceName = "resource")
        {
        }
    }

    private sealed class FakeDashboardRepository(
        DashboardBusinessInfo? business,
        DashboardViewerInfo viewer) : IDashboardOverviewRepository
    {
        public Guid? CapturedStaffFilter { get; private set; }
        public DateTimeOffset? CapturedRangeStartUtc { get; private set; }
        public DateTimeOffset? CapturedRangeEndUtc { get; private set; }
        public List<DashboardAppointmentData> Appointments { get; } = [];
        public decimal SettledRevenueAmount { get; set; }
        public DashboardSetupStateData SetupState { get; set; } = new(2, 1, 5, true, true);
        public List<DashboardRecentAuditData> AuditLogs { get; } = [];

        public Task<DashboardBusinessInfo?> GetBusinessInfoAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(business?.Id == businessId ? business : null);

        public Task<DashboardViewerInfo> GetViewerInfoAsync(
            Guid businessId,
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(viewer);

        public Task<IReadOnlyList<DashboardAppointmentData>> GetAppointmentsInRangeAsync(
            Guid businessId,
            DateTimeOffset fromUtcInclusive,
            DateTimeOffset toUtcExclusive,
            Guid? staffMemberIdFilter,
            CancellationToken cancellationToken = default)
        {
            CapturedRangeStartUtc = fromUtcInclusive;
            CapturedRangeEndUtc = toUtcExclusive;
            CapturedStaffFilter = staffMemberIdFilter;
            return Task.FromResult<IReadOnlyList<DashboardAppointmentData>>(Appointments);
        }

        public Task<IReadOnlyList<DashboardAppointmentData>> GetUpcomingAppointmentsAsync(
            Guid businessId,
            DateTimeOffset fromUtcInclusive,
            Guid? staffMemberIdFilter,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<DashboardAppointmentData>>(
                Appointments.Take(limit).ToList());

        public Task<decimal> GetSettledRevenueAsync(
            Guid businessId,
            DateTimeOffset fromUtcInclusive,
            DateTimeOffset toUtcExclusive,
            CancellationToken cancellationToken = default)
            => Task.FromResult(SettledRevenueAmount);

        public Task<DashboardSetupStateData> GetSetupStateAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(SetupState);

        public Task<IReadOnlyList<DashboardRecentAuditData>> GetRecentAuditLogsAsync(
            Guid businessId,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<DashboardRecentAuditData>>(
                AuditLogs.Take(limit).ToList());
    }

    [Fact]
    public async Task GetOverviewAsync_AsOwner_ReturnsFullMetricsAndTimeZoneAlignedCounts()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        // 2026-12-15 in Asia/Colombo (+05:30): 2026-12-15 00:30 local == 2026-12-14 19:00 UTC
        var colomboEarlyMorningUtc = new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero);

        var repo = new FakeDashboardRepository(
            new DashboardBusinessInfo(businessId, "Bloom & Co. Studio", "Asia/Colombo", "LKR", true),
            new DashboardViewerInfo("Senu", "Senu Dissanayaka", null))
        {
            SettledRevenueAmount = 15000m,
            SetupState = new DashboardSetupStateData(4, 2, 10, true, false),
        };

        repo.Appointments.Add(new DashboardAppointmentData(
            Guid.NewGuid(),
            "Nimali Silva",
            IsGuest: false,
            colomboEarlyMorningUtc,
            colomboEarlyMorningUtc.AddHours(1),
            AppointmentStatus.Confirmed,
            6000m,
            "LKR",
            [new DashboardAppointmentServiceData("Haircut", "Amaya")],
            [new DashboardPaymentData(2000m, PaymentTransactionStatus.Succeeded, 0m)]));

        repo.AuditLogs.Add(new DashboardRecentAuditData(
            Guid.NewGuid(),
            "Updated",
            "BusinessSetting",
            DateTimeOffset.UtcNow.AddMinutes(-10)));

        var service = new DashboardOverviewService(
            repo,
            new FakeAuthorizationService(BusinessRole.Owner, userId),
            new FakeCurrentUser(userId));

        var result = await service.GetOverviewAsync(businessId, new DateOnly(2026, 12, 15));

        Assert.Equal("Owner", result.ViewerRole);
        Assert.Null(repo.CapturedStaffFilter);
        Assert.Equal(1, result.TodayAppointmentCount);
        Assert.Equal(1, result.StatusBreakdown.Confirmed);
        Assert.NotNull(result.SettledRevenue);
        Assert.Equal(15000m, result.SettledRevenue.Today.Amount);
        Assert.Equal("LKR", result.SettledRevenue.Today.Currency);
        Assert.NotNull(result.ActiveCounts);
        Assert.Equal(4, result.ActiveCounts.Services);
        Assert.NotNull(result.SetupProgress);
        Assert.Equal(4, result.SetupProgress.CompletedCount);
        Assert.NotNull(result.RecentActivity);
        Assert.Single(result.RecentActivity);
        Assert.NotNull(result.BookingTrend);
        Assert.Equal(7, result.BookingTrend.Count);
        Assert.Single(result.UpcomingAppointments);
        Assert.Equal("partiallyPaid", result.UpcomingAppointments[0].PaymentStatus);
    }

    [Fact]
    public async Task GetOverviewAsync_AsStaff_ScopesScheduleAndHidesBusinessWideTotals()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var repo = new FakeDashboardRepository(
            new DashboardBusinessInfo(businessId, "Bloom & Co. Studio", "Asia/Colombo", "LKR", true),
            new DashboardViewerInfo("Amaya", "Amaya Perera", staffId))
        {
            SettledRevenueAmount = 99000m,
        };

        var service = new DashboardOverviewService(
            repo,
            new FakeAuthorizationService(BusinessRole.Staff, userId),
            new FakeCurrentUser(userId));

        var result = await service.GetOverviewAsync(businessId, new DateOnly(2026, 12, 15));

        Assert.Equal("Staff", result.ViewerRole);
        Assert.Equal(staffId, repo.CapturedStaffFilter);
        Assert.Null(result.ActiveCounts);
        Assert.Null(result.SettledRevenue);
        Assert.Null(result.SetupProgress);
        Assert.Null(result.RecentActivity);
        Assert.Null(result.BookingTrend);
    }
}
