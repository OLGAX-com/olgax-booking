using System.Text;

using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;
using OlgaxBook.Application.BusinessManagement.Analytics.Services;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class BusinessAnalyticsServiceTests
{
    private static readonly Guid BusinessId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeAnalyticsRepository : IBusinessAnalyticsRepository
    {
        public AnalyticsBusinessInfo? BusinessInfo { get; set; } = new(
            BusinessId,
            "Serene Salon",
            "Asia/Colombo",
            "LKR");

        public IReadOnlyList<AnalyticsAppointmentRow> Appointments { get; set; } = [];
        public IReadOnlyList<AnalyticsAppointmentLineRow> Lines { get; set; } = [];
        public IReadOnlyList<AnalyticsPaymentRow> Payments { get; set; } = [];
        public IReadOnlyList<AnalyticsRefundRow> Refunds { get; set; } = [];

        public Task<AnalyticsBusinessInfo?> GetBusinessInfoAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(businessId == BusinessInfo?.BusinessId ? BusinessInfo : null);

        public Task<IReadOnlyList<AnalyticsAppointmentRow>> GetAppointmentsInRangeAsync(
            Guid businessId,
            DateTimeOffset startUtc,
            DateTimeOffset endExclusiveUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Appointments);

        public Task<IReadOnlyList<AnalyticsAppointmentLineRow>> GetAppointmentLinesInRangeAsync(
            Guid businessId,
            DateTimeOffset startUtc,
            DateTimeOffset endExclusiveUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Lines);

        public Task<IReadOnlyList<AnalyticsPaymentRow>> GetPaymentsInRangeAsync(
            Guid businessId,
            DateTimeOffset startUtc,
            DateTimeOffset endExclusiveUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Payments);

        public Task<IReadOnlyList<AnalyticsRefundRow>> GetRefundsInRangeAsync(
            Guid businessId,
            DateTimeOffset startUtc,
            DateTimeOffset endExclusiveUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Refunds);
    }

    [Fact]
    public async Task GetRevenueAnalyticsAsync_SeparatesCurrenciesAndExcludesPendingFailedPayments()
    {
        var appt1 = Guid.NewGuid();
        var appt2 = Guid.NewGuid();
        var cancelledAppt = Guid.NewGuid();

        var repo = new FakeAnalyticsRepository
        {
            Appointments =
            [
                new(appt1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), AppointmentStatus.Completed, BookingSource.PublicBooking, "LKR", 5000m, 4500m, "Nethmi", "Haircut", "Kasun"),
                new(appt2, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), AppointmentStatus.Confirmed, BookingSource.InternalStaff, "LKR", 3000m, 1000m, "Dinithi", "Facial", "Amaya"),
                new(cancelledAppt, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), AppointmentStatus.Cancelled, BookingSource.PublicBooking, "LKR", 2000m, 0m, "Sahan", "Spa", "Kasun")
            ],
            Payments =
            [
                new(Guid.NewGuid(), appt1, 2000m, "LKR", PaymentType.Deposit, PaymentTransactionStatus.Succeeded, PaymentMethod.Cash, DateTimeOffset.UtcNow, "Nethmi"),
                new(Guid.NewGuid(), appt1, 3000m, "LKR", PaymentType.Balance, PaymentTransactionStatus.Succeeded, PaymentMethod.CardTerminal, DateTimeOffset.UtcNow, "Nethmi"),
                new(Guid.NewGuid(), appt2, 1000m, "LKR", PaymentType.Deposit, PaymentTransactionStatus.Succeeded, PaymentMethod.BankTransfer, DateTimeOffset.UtcNow, "Dinithi"),
                new(Guid.NewGuid(), appt2, 2000m, "LKR", PaymentType.Balance, PaymentTransactionStatus.Pending, PaymentMethod.Cash, DateTimeOffset.UtcNow, "Dinithi"),
                new(Guid.NewGuid(), appt2, 500m, "LKR", PaymentType.Full, PaymentTransactionStatus.Failed, PaymentMethod.CardTerminal, DateTimeOffset.UtcNow, "Dinithi"),
                new(Guid.NewGuid(), Guid.NewGuid(), 100m, "USD", PaymentType.Full, PaymentTransactionStatus.Succeeded, PaymentMethod.CardTerminal, DateTimeOffset.UtcNow, "Alex")
            ],
            Refunds =
            [
                new(Guid.NewGuid(), Guid.NewGuid(), 500m, "LKR", RefundStatus.Succeeded, DateTimeOffset.UtcNow),
                new(Guid.NewGuid(), Guid.NewGuid(), 250m, "LKR", RefundStatus.Pending, DateTimeOffset.UtcNow)
            ]
        };

        var service = new BusinessAnalyticsService(repo, new FixedTimeProvider(DateTimeOffset.UtcNow));

        var result = await service.GetRevenueAnalyticsAsync(
            BusinessId,
            new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15)));

        Assert.Equal(2, result.Currencies.Count);

        var lkr = Assert.Single(result.Currencies, c => c.Currency == "LKR");
        Assert.Equal(6000m, lkr.GrossCollected);
        Assert.Equal(3000m, lkr.DepositsCollected);
        Assert.Equal(3000m, lkr.BalanceCollected);
        Assert.Equal(0m, lkr.FullPaymentsCollected);
        Assert.Equal(500m, lkr.TotalRefunded);
        Assert.Equal(5500m, lkr.NetCollected);
        Assert.Equal(2000m, lkr.PendingPaymentAmount);
        Assert.Equal(500m, lkr.FailedPaymentAmount);
        Assert.Equal(2500m, lkr.UnpaidBookedAmount); // (5000-4500) + (3000-1000), ignoring cancelled
        Assert.Equal(3, lkr.SucceededPaymentCount);
        Assert.Equal(1, lkr.RefundCount);
        Assert.Equal(2, lkr.BookedAppointmentCount);

        var usd = Assert.Single(result.Currencies, c => c.Currency == "USD");
        Assert.Equal(100m, usd.GrossCollected);
        Assert.Equal(100m, usd.NetCollected);
    }

    [Fact]
    public async Task GetServiceAndStaffPerformanceAsync_UsesSnapshotsAndPreservesInactiveStaff()
    {
        var serviceId = Guid.NewGuid();
        var activeStaffId = Guid.NewGuid();
        var inactiveStaffId = Guid.NewGuid();
        var appt1 = Guid.NewGuid();
        var appt2 = Guid.NewGuid();
        var appt3 = Guid.NewGuid();

        var repo = new FakeAnalyticsRepository
        {
            Lines =
            [
                new(appt1, serviceId, "Signature Haircut", true, activeStaffId, "Kasun Perera", "Senior Stylist", true, 45, 2500m, AppointmentStatus.Completed),
                new(appt2, serviceId, "Signature Haircut", true, activeStaffId, "Kasun Perera", "Senior Stylist", true, 45, 2500m, AppointmentStatus.Cancelled),
                new(appt3, serviceId, "Signature Haircut", true, inactiveStaffId, "Former Stylist", "Stylist", false, 45, 3000m, AppointmentStatus.Completed)
            ]
        };

        var service = new BusinessAnalyticsService(repo);
        var query = new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15));

        var servicesReport = await service.GetServicePerformanceAsync(BusinessId, query);
        var row = Assert.Single(servicesReport.Items);
        Assert.Equal(3, row.BookingCount);
        Assert.Equal(2, row.CompletedCount);
        Assert.Equal(1, row.CancelledCount);
        Assert.Equal(66.7m, row.CompletionRatePercent);
        Assert.Equal(5500m, row.BookedSnapshotValue); // appt1 + appt3 (cancelled excluded)

        var staffReport = await service.GetStaffPerformanceAsync(BusinessId, query);
        Assert.Equal(2, staffReport.Items.Count);
        var inactive = Assert.Single(staffReport.Items, s => s.StaffMemberId == inactiveStaffId);
        Assert.False(inactive.IsActive);
        Assert.Equal("Former Stylist", inactive.StaffName);
        Assert.Equal(3000m, inactive.BookedSnapshotValue);
        Assert.Equal(100.0m, inactive.CompletionRatePercent);
    }

    [Fact]
    public async Task GetRevenueAnalyticsAsync_ThrowsValidationWhenRangeInvalidOrBusinessMissing()
    {
        var repo = new FakeAnalyticsRepository();
        var service = new BusinessAnalyticsService(repo);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.GetRevenueAnalyticsAsync(
                BusinessId,
                new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 10))));
        Assert.True(ex.Errors.ContainsKey("startDate"));

        var maxRangeEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.GetRevenueAnalyticsAsync(
                BusinessId,
                new AnalyticsDateRangeQuery(new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31))));
        Assert.True(maxRangeEx.Errors.ContainsKey("endDate"));

        var granEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.GetTrendsAsync(
                BusinessId,
                new AnalyticsTrendsQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "hourly")));
        Assert.True(granEx.Errors.ContainsKey("granularity"));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetRevenueAnalyticsAsync(
                Guid.NewGuid(),
                new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5))));
    }

    [Fact]
    public async Task GetTrendsAsync_BuildsContinuousDailyBucketsInBusinessTimezone()
    {
        // Dec 10 19:00 UTC == Dec 11 00:30 Asia/Colombo (+05:30)
        var colomboDec11Instant = new DateTimeOffset(2026, 12, 10, 19, 0, 0, TimeSpan.Zero);

        var repo = new FakeAnalyticsRepository
        {
            Appointments =
            [
                new(Guid.NewGuid(), colomboDec11Instant, colomboDec11Instant.AddHours(1), AppointmentStatus.Completed, BookingSource.PublicBooking, "LKR", 4000m, 4000m, "Nethmi", "Facial", "Amaya")
            ],
            Payments =
            [
                new(Guid.NewGuid(), Guid.NewGuid(), 4000m, "LKR", PaymentType.Full, PaymentTransactionStatus.Succeeded, PaymentMethod.Cash, colomboDec11Instant, "Nethmi")
            ],
            Refunds =
            [
                new(Guid.NewGuid(), Guid.NewGuid(), 500m, "LKR", RefundStatus.Succeeded, colomboDec11Instant)
            ]
        };

        var service = new BusinessAnalyticsService(repo);
        var trends = await service.GetTrendsAsync(
            BusinessId,
            new AnalyticsTrendsQuery(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12), "day"));

        Assert.Equal(3, trends.Points.Count);
        Assert.Equal(0, trends.Points[0].AppointmentCount);
        Assert.Equal(1, trends.Points[1].AppointmentCount);
        Assert.Equal(4000m, trends.Points[1].SettledRevenue);
        Assert.Equal(500m, trends.Points[1].RefundedAmount);
        Assert.Equal(3500m, trends.Points[1].NetRevenue);
        Assert.Equal(0, trends.Points[2].AppointmentCount);
    }

    [Fact]
    public async Task ExportCsvAsync_EscapesCommasAndNeutralizesFormulaInjection()
    {
        var repo = new FakeAnalyticsRepository
        {
            Appointments =
            [
                new(
                    Guid.NewGuid(),
                    new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
                    AppointmentStatus.Completed,
                    BookingSource.PublicBooking,
                    "LKR",
                    2500m,
                    2500m,
                    "=CMD()",
                    "Haircut, Blowdry",
                    "Kasun")
            ]
        };

        var service = new BusinessAnalyticsService(repo);
        var csv = await service.ExportAppointmentsCsvAsync(
            BusinessId,
            new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 15)));

        Assert.Equal("text/csv; charset=utf-8", csv.ContentType);
        Assert.Equal("appointments-20261215-20261215.csv", csv.FileName);

        var text = Encoding.UTF8.GetString(csv.ContentBytes);
        Assert.Contains("'=CMD()", text);
        Assert.Contains("\"Haircut, Blowdry\"", text);
    }

    [Fact]
    public async Task GetOverviewAsync_ComputesStatusDistributionPeakDayAndBookingSources()
    {
        var sat = new DateTimeOffset(2026, 12, 12, 5, 0, 0, TimeSpan.Zero); // 10:30 Asia/Colombo Saturday
        var mon = new DateTimeOffset(2026, 12, 14, 5, 0, 0, TimeSpan.Zero); // Monday

        var repo = new FakeAnalyticsRepository
        {
            Appointments =
            [
                new(Guid.NewGuid(), sat, sat.AddHours(1), AppointmentStatus.Completed, BookingSource.PublicBooking, "LKR", 3500m, 3500m, "Nethmi", "Haircut", "Kasun"),
                new(Guid.NewGuid(), sat, sat.AddHours(1), AppointmentStatus.Confirmed, BookingSource.PublicBooking, "LKR", 6500m, 2000m, "Dinithi", "Facial", "Amaya"),
                new(Guid.NewGuid(), mon, mon.AddHours(1), AppointmentStatus.Cancelled, BookingSource.InternalStaff, "LKR", 3500m, 0m, "Kavinda", "Haircut", "Kasun")
            ]
        };

        var service = new BusinessAnalyticsService(repo);
        var overview = await service.GetOverviewAsync(
            BusinessId,
            new AnalyticsDateRangeQuery(new DateOnly(2026, 12, 12), new DateOnly(2026, 12, 14)));

        Assert.Equal(3, overview.TotalBookings);
        Assert.Equal(1, overview.CompletedBookings);
        Assert.Equal(1, overview.ConfirmedBookings);
        Assert.Equal(1, overview.CancelledBookings);
        Assert.Equal(new DateOnly(2026, 12, 12), overview.PeakDayDate);
        Assert.Equal(2, overview.PeakDayBookings);
        Assert.Equal(66.7m, overview.WeekendSharePercent);
        Assert.Equal(1.0m, overview.DailyAverageBookings);

        var publicSource = Assert.Single(overview.BookingSources, s => s.SourceKey == "public_booking");
        Assert.Equal(2, publicSource.Count);
    }
}
