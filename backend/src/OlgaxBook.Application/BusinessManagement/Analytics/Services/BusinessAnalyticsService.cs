using System.Globalization;
using System.Text;

using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.BusinessManagement.Analytics.Services;

/// <summary>
/// Implements Module 5 revenue analytics (<c>M5-F02</c>), service &amp; staff performance (<c>M5-F03</c>),
/// trend series (<c>M5-F07</c>), and operational CSV exports (<c>M5-F08</c>).
/// </summary>
public sealed class BusinessAnalyticsService : IBusinessAnalyticsService
{
    public const int DefaultLookbackDays = 29;
    public const int MaxRangeDays = 366;

    private readonly IBusinessAnalyticsRepository _repository;
    private readonly TimeProvider _timeProvider;

    public BusinessAnalyticsService(
        IBusinessAnalyticsRepository repository,
        TimeProvider? timeProvider = null)
    {
        _repository = repository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<AnalyticsOverviewResponse> GetOverviewAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);
        var appointments = await _repository.GetAppointmentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var total = appointments.Count;
        var completed = appointments.Count(a => a.Status == AppointmentStatus.Completed);
        var confirmed = appointments.Count(a => a.Status == AppointmentStatus.Confirmed);
        var pending = appointments.Count(a => a.Status == AppointmentStatus.Pending);
        var cancelled = appointments.Count(a => a.Status == AppointmentStatus.Cancelled);
        var noShow = appointments.Count(a => a.Status == AppointmentStatus.NoShow);

        var dayCount = Math.Max(1, context.EndDate.DayNumber - context.StartDate.DayNumber + 1);
        var dailyAvg = Math.Round((decimal)total / dayCount, 1, MidpointRounding.AwayFromZero);

        var weekendCount = appointments.Count(a =>
        {
            var localDate = ToLocalDate(a.StartAt, context.TimeZone);
            return localDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        });

        var peakDayGroup = appointments
            .GroupBy(a => ToLocalDate(a.StartAt, context.TimeZone))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .FirstOrDefault();

        var publicCount = appointments.Count(a => a.BookingSource == BookingSource.PublicBooking);
        var staffCount = appointments.Count(a => a.BookingSource == BookingSource.InternalStaff);

        return new AnalyticsOverviewResponse(
            BusinessId: businessId,
            StartDate: context.StartDate,
            EndDate: context.EndDate,
            TimeZoneId: context.TimeZoneId,
            Currency: context.DefaultCurrency,
            TotalBookings: total,
            CompletedBookings: completed,
            ConfirmedBookings: confirmed,
            PendingBookings: pending,
            CancelledBookings: cancelled,
            NoShowBookings: noShow,
            CompletionRatePercent: ComputeRatePercent(completed, total),
            CancellationOrNoShowRatePercent: ComputeRatePercent(cancelled + noShow, total),
            DailyAverageBookings: dailyAvg,
            WeekendSharePercent: ComputeRatePercent(weekendCount, total),
            PeakDayDate: peakDayGroup?.Key,
            PeakDayBookings: peakDayGroup?.Count() ?? 0,
            StatusDistribution:
            [
                new("Completed", completed, ComputeRatePercent(completed, total)),
                new("Confirmed", confirmed, ComputeRatePercent(confirmed, total)),
                new("Pending", pending, ComputeRatePercent(pending, total)),
                new("Cancelled / No-Show", cancelled + noShow, ComputeRatePercent(cancelled + noShow, total))
            ],
            BookingSources:
            [
                new("public_booking", "Online Booking Page", publicCount, ComputeRatePercent(publicCount, total)),
                new("internal_staff", "In-House / Staff Entry", staffCount, ComputeRatePercent(staffCount, total))
            ]);
    }

    public async Task<RevenueAnalyticsResponse> GetRevenueAnalyticsAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);

        var appointments = await _repository.GetAppointmentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);
        var payments = await _repository.GetPaymentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);
        var refunds = await _repository.GetRefundsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var currencies = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in payments) currencies.Add(NormalizeCurrency(p.Currency, context.DefaultCurrency));
        foreach (var r in refunds) currencies.Add(NormalizeCurrency(r.Currency, context.DefaultCurrency));
        foreach (var a in appointments) currencies.Add(NormalizeCurrency(a.Currency, context.DefaultCurrency));
        if (currencies.Count == 0)
        {
            currencies.Add(context.DefaultCurrency);
        }

        var currencySummaries = new List<CurrencyRevenueSummary>(currencies.Count);
        foreach (var currency in currencies)
        {
            var scopedPayments = payments
                .Where(p => NormalizeCurrency(p.Currency, context.DefaultCurrency) == currency)
                .ToList();
            var scopedRefunds = refunds
                .Where(r => NormalizeCurrency(r.Currency, context.DefaultCurrency) == currency)
                .ToList();
            var scopedAppointments = appointments
                .Where(a => NormalizeCurrency(a.Currency, context.DefaultCurrency) == currency)
                .ToList();

            var succeededPayments = scopedPayments
                .Where(p => p.PaymentStatus == PaymentTransactionStatus.Succeeded)
                .ToList();

            var grossCollected = succeededPayments.Sum(p => p.Amount);
            var depositsCollected = succeededPayments
                .Where(p => p.PaymentType == PaymentType.Deposit)
                .Sum(p => p.Amount);
            var balanceCollected = succeededPayments
                .Where(p => p.PaymentType == PaymentType.Balance)
                .Sum(p => p.Amount);
            var fullCollected = succeededPayments
                .Where(p => p.PaymentType == PaymentType.Full)
                .Sum(p => p.Amount);

            var succeededRefunds = scopedRefunds
                .Where(r => r.Status == RefundStatus.Succeeded)
                .ToList();
            var totalRefunded = succeededRefunds.Sum(r => r.Amount);
            var netCollected = grossCollected - totalRefunded;

            var pendingAmount = scopedPayments
                .Where(p => p.PaymentStatus == PaymentTransactionStatus.Pending)
                .Sum(p => p.Amount);
            var failedAmount = scopedPayments
                .Where(p => p.PaymentStatus == PaymentTransactionStatus.Failed)
                .Sum(p => p.Amount);

            var activeAppointments = scopedAppointments
                .Where(a => a.Status is not AppointmentStatus.Cancelled and not AppointmentStatus.NoShow)
                .ToList();
            var unpaidBooked = activeAppointments
                .Sum(a => Math.Max(0m, a.TotalAmount - a.SettledNetAmount));

            currencySummaries.Add(new CurrencyRevenueSummary(
                Currency: currency,
                GrossCollected: grossCollected,
                DepositsCollected: depositsCollected,
                BalanceCollected: balanceCollected,
                FullPaymentsCollected: fullCollected,
                TotalRefunded: totalRefunded,
                NetCollected: netCollected,
                PendingPaymentAmount: pendingAmount,
                FailedPaymentAmount: failedAmount,
                UnpaidBookedAmount: unpaidBooked,
                SucceededPaymentCount: succeededPayments.Count,
                RefundCount: succeededRefunds.Count,
                BookedAppointmentCount: activeAppointments.Count));
        }

        var methodBreakdown = payments
            .Where(p => p.PaymentStatus == PaymentTransactionStatus.Succeeded)
            .GroupBy(p => new
            {
                Method = FormatPaymentMethod(p.PaymentMethod),
                Currency = NormalizeCurrency(p.Currency, context.DefaultCurrency)
            })
            .Select(g => new PaymentMethodBreakdownItem(
                PaymentMethod: g.Key.Method,
                Currency: g.Key.Currency,
                SucceededCount: g.Count(),
                SucceededAmount: g.Sum(x => x.Amount)))
            .OrderBy(x => x.Currency, StringComparer.Ordinal)
            .ThenByDescending(x => x.SucceededAmount)
            .ToList();

        return new RevenueAnalyticsResponse(
            BusinessId: businessId,
            StartDate: context.StartDate,
            EndDate: context.EndDate,
            TimeZoneId: context.TimeZoneId,
            DefaultCurrency: context.DefaultCurrency,
            Currencies: currencySummaries,
            PaymentMethods: methodBreakdown);
    }

    public async Task<ServicePerformanceAnalyticsResponse> GetServicePerformanceAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);
        var lines = await _repository.GetAppointmentLinesInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var items = lines
            .GroupBy(l => new
            {
                l.ServiceId,
                Name = string.IsNullOrWhiteSpace(l.ServiceNameSnapshot) ? "Unnamed service" : l.ServiceNameSnapshot.Trim(),
                l.IsCatalogServiceActive
            })
            .Select(g =>
            {
                var bookingCount = g.Count();
                var completedCount = g.Count(x => x.AppointmentStatus == AppointmentStatus.Completed);
                var cancelledCount = g.Count(x => x.AppointmentStatus == AppointmentStatus.Cancelled);
                var noShowCount = g.Count(x => x.AppointmentStatus == AppointmentStatus.NoShow);
                var totalMinutes = g.Sum(x => x.DurationMinutesSnapshot);
                var bookedValue = g
                    .Where(x => x.AppointmentStatus is not AppointmentStatus.Cancelled and not AppointmentStatus.NoShow)
                    .Sum(x => x.UnitPriceSnapshot);

                return new ServicePerformanceItem(
                    ServiceId: g.Key.ServiceId,
                    ServiceName: g.Key.Name,
                    IsCatalogActive: g.Key.IsCatalogServiceActive,
                    BookingCount: bookingCount,
                    CompletedCount: completedCount,
                    CancelledCount: cancelledCount,
                    NoShowCount: noShowCount,
                    CompletionRatePercent: ComputeRatePercent(completedCount, bookingCount),
                    TotalDurationMinutes: totalMinutes,
                    BookedSnapshotValue: bookedValue,
                    Currency: context.DefaultCurrency);
            })
            .OrderByDescending(x => x.BookedSnapshotValue)
            .ThenByDescending(x => x.BookingCount)
            .ThenBy(x => x.ServiceName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ServicePerformanceAnalyticsResponse(
            BusinessId: businessId,
            StartDate: context.StartDate,
            EndDate: context.EndDate,
            TimeZoneId: context.TimeZoneId,
            Currency: context.DefaultCurrency,
            TotalServicesTracked: items.Select(x => x.ServiceId).Distinct().Count(),
            TotalServiceLines: lines.Count,
            TotalBookedSnapshotValue: items.Sum(x => x.BookedSnapshotValue),
            Items: items);
    }

    public async Task<StaffPerformanceAnalyticsResponse> GetStaffPerformanceAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);
        var lines = await _repository.GetAppointmentLinesInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var items = lines
            .GroupBy(l => l.StaffMemberId)
            .Select(g =>
            {
                var sample = g.First();
                var lineCount = g.Count();
                var uniqueAppointments = g.Select(x => x.AppointmentId).Distinct().Count();
                var completedCount = g
                    .Where(x => x.AppointmentStatus == AppointmentStatus.Completed)
                    .Select(x => x.AppointmentId)
                    .Distinct()
                    .Count();
                var cancelledCount = g
                    .Where(x => x.AppointmentStatus == AppointmentStatus.Cancelled)
                    .Select(x => x.AppointmentId)
                    .Distinct()
                    .Count();
                var noShowCount = g
                    .Where(x => x.AppointmentStatus == AppointmentStatus.NoShow)
                    .Select(x => x.AppointmentId)
                    .Distinct()
                    .Count();
                var scheduledMinutes = g
                    .Where(x => x.AppointmentStatus is not AppointmentStatus.Cancelled and not AppointmentStatus.NoShow)
                    .Sum(x => x.DurationMinutesSnapshot);
                var bookedValue = g
                    .Where(x => x.AppointmentStatus is not AppointmentStatus.Cancelled and not AppointmentStatus.NoShow)
                    .Sum(x => x.UnitPriceSnapshot);

                return new StaffPerformanceItem(
                    StaffMemberId: g.Key,
                    StaffName: string.IsNullOrWhiteSpace(sample.StaffFullName) ? "Staff member" : sample.StaffFullName.Trim(),
                    JobTitle: sample.StaffJobTitle,
                    IsActive: sample.IsStaffActive,
                    AssignedServiceLineCount: lineCount,
                    UniqueAppointmentCount: uniqueAppointments,
                    CompletedCount: completedCount,
                    CancelledCount: cancelledCount,
                    NoShowCount: noShowCount,
                    CompletionRatePercent: ComputeRatePercent(completedCount, uniqueAppointments),
                    TotalScheduledMinutes: scheduledMinutes,
                    BookedSnapshotValue: bookedValue,
                    Currency: context.DefaultCurrency);
            })
            .OrderByDescending(x => x.BookedSnapshotValue)
            .ThenByDescending(x => x.UniqueAppointmentCount)
            .ThenBy(x => x.StaffName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new StaffPerformanceAnalyticsResponse(
            BusinessId: businessId,
            StartDate: context.StartDate,
            EndDate: context.EndDate,
            TimeZoneId: context.TimeZoneId,
            Currency: context.DefaultCurrency,
            TotalStaffTracked: items.Count,
            TotalServiceLines: lines.Count,
            TotalBookedSnapshotValue: items.Sum(x => x.BookedSnapshotValue),
            Items: items);
    }

    public async Task<AnalyticsTrendsResponse> GetTrendsAsync(
        Guid businessId,
        AnalyticsTrendsQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(
            businessId,
            new AnalyticsDateRangeQuery(query.StartDate, query.EndDate),
            query.Granularity ?? "day",
            cancellationToken);

        var appointments = await _repository.GetAppointmentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);
        var payments = await _repository.GetPaymentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);
        var refunds = await _repository.GetRefundsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var buckets = BuildTrendBuckets(context.StartDate, context.EndDate, context.Granularity);
        var points = new List<AnalyticsTrendPoint>(buckets.Count);

        foreach (var (bucketStart, bucketEnd, label) in buckets)
        {
            var bucketAppointments = appointments
                .Where(a =>
                {
                    var localDate = ToLocalDate(a.StartAt, context.TimeZone);
                    return localDate >= bucketStart && localDate <= bucketEnd;
                })
                .ToList();

            var settledRevenue = payments
                .Where(p =>
                    p.PaymentStatus == PaymentTransactionStatus.Succeeded &&
                    NormalizeCurrency(p.Currency, context.DefaultCurrency) == context.DefaultCurrency &&
                    IsInBucket(p.EffectiveAt, context.TimeZone, bucketStart, bucketEnd))
                .Sum(p => p.Amount);

            var refundedAmount = refunds
                .Where(r =>
                    r.Status == RefundStatus.Succeeded &&
                    NormalizeCurrency(r.Currency, context.DefaultCurrency) == context.DefaultCurrency &&
                    IsInBucket(r.CreatedAt, context.TimeZone, bucketStart, bucketEnd))
                .Sum(r => r.Amount);

            points.Add(new AnalyticsTrendPoint(
                BucketStart: bucketStart,
                BucketEnd: bucketEnd,
                Label: label,
                AppointmentCount: bucketAppointments.Count,
                CompletedCount: bucketAppointments.Count(a => a.Status == AppointmentStatus.Completed),
                CancelledOrNoShowCount: bucketAppointments.Count(a =>
                    a.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow),
                SettledRevenue: settledRevenue,
                RefundedAmount: refundedAmount,
                NetRevenue: settledRevenue - refundedAmount));
        }

        return new AnalyticsTrendsResponse(
            BusinessId: businessId,
            StartDate: context.StartDate,
            EndDate: context.EndDate,
            TimeZoneId: context.TimeZoneId,
            Currency: context.DefaultCurrency,
            Granularity: context.Granularity,
            Points: points);
    }

    public async Task<CsvReportFileResult> ExportAppointmentsCsvAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);
        var appointments = await _repository.GetAppointmentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("AppointmentId,StartLocal,EndLocal,Status,BookingSource,Customer,Services,Staff,Currency,TotalAmount,SettledNetAmount,UnpaidBalance");

        foreach (var item in appointments)
        {
            var startLocal = TimeZoneInfo.ConvertTime(item.StartAt, context.TimeZone)
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            var endLocal = TimeZoneInfo.ConvertTime(item.EndAt, context.TimeZone)
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            var unpaid = item.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow
                ? 0m
                : Math.Max(0m, item.TotalAmount - item.SettledNetAmount);

            var row = new[]
            {
                item.AppointmentId.ToString(),
                startLocal,
                endLocal,
                item.Status.ToString(),
                item.BookingSource.ToString(),
                item.CustomerName,
                item.ServiceSummary ?? string.Empty,
                item.StaffSummary ?? string.Empty,
                NormalizeCurrency(item.Currency, context.DefaultCurrency),
                item.TotalAmount.ToString("F2", CultureInfo.InvariantCulture),
                item.SettledNetAmount.ToString("F2", CultureInfo.InvariantCulture),
                unpaid.ToString("F2", CultureInfo.InvariantCulture)
            };

            sb.AppendLine(string.Join(",", row.Select(FormatCsvCell)));
        }

        var fileName = $"appointments-{context.StartDate:yyyyMMdd}-{context.EndDate:yyyyMMdd}.csv";
        return CreateCsvResult(fileName, sb.ToString());
    }

    public async Task<CsvReportFileResult> ExportPaymentsCsvAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default)
    {
        var context = await ResolveContextAsync(businessId, query, granularity: null, cancellationToken);
        var payments = await _repository.GetPaymentsInRangeAsync(
            businessId, context.StartUtc, context.EndExclusiveUtc, cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("PaymentId,AppointmentId,RecordedAtLocal,Customer,PaymentType,PaymentMethod,Status,Currency,Amount");

        foreach (var item in payments)
        {
            var localTimestamp = TimeZoneInfo.ConvertTime(item.EffectiveAt, context.TimeZone)
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

            var row = new[]
            {
                item.PaymentId.ToString(),
                item.AppointmentId.ToString(),
                localTimestamp,
                item.CustomerName,
                item.PaymentType.ToString(),
                FormatPaymentMethod(item.PaymentMethod),
                item.PaymentStatus.ToString(),
                NormalizeCurrency(item.Currency, context.DefaultCurrency),
                item.Amount.ToString("F2", CultureInfo.InvariantCulture)
            };

            sb.AppendLine(string.Join(",", row.Select(FormatCsvCell)));
        }

        var fileName = $"payments-{context.StartDate:yyyyMMdd}-{context.EndDate:yyyyMMdd}.csv";
        return CreateCsvResult(fileName, sb.ToString());
    }

    private async Task<ResolvedAnalyticsContext> ResolveContextAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        string? granularity,
        CancellationToken cancellationToken)
    {
        var business = await _repository.GetBusinessInfoAsync(businessId, cancellationToken)
            ?? throw new NotFoundException($"Business '{businessId}' was not found.");

        var timeZone = ResolveTimeZone(business.TimeZoneId);
        var todayLocal = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), timeZone).DateTime);

        var endDate = query.EndDate ?? todayLocal;
        var startDate = query.StartDate ?? endDate.AddDays(-DefaultLookbackDays);

        var errors = new ValidationErrorBuilder();
        if (startDate > endDate)
        {
            errors.Add("startDate", "Start date must be less than or equal to end date.");
        }
        else if (endDate.DayNumber - startDate.DayNumber + 1 > MaxRangeDays)
        {
            errors.Add("endDate", $"Date range cannot exceed {MaxRangeDays} days.");
        }

        var normalizedGranularity = (granularity ?? "day").Trim().ToLowerInvariant();
        if (granularity is not null &&
            normalizedGranularity is not ("day" or "week" or "month"))
        {
            errors.Add("granularity", "Granularity must be one of: day, week, month.");
        }

        errors.ThrowIfHasErrors("One or more analytics query parameters are invalid.");

        var startUtc = ToUtcOffset(startDate, TimeOnly.MinValue, timeZone);
        var endExclusiveUtc = ToUtcOffset(endDate.AddDays(1), TimeOnly.MinValue, timeZone);
        var defaultCurrency = string.IsNullOrWhiteSpace(business.DefaultCurrency)
            ? "LKR"
            : business.DefaultCurrency.Trim().ToUpperInvariant();

        return new ResolvedAnalyticsContext(
            StartDate: startDate,
            EndDate: endDate,
            StartUtc: startUtc,
            EndExclusiveUtc: endExclusiveUtc,
            TimeZone: timeZone,
            TimeZoneId: timeZone.Id,
            DefaultCurrency: defaultCurrency,
            Granularity: normalizedGranularity);
    }

    private static DateOnly ToLocalDate(DateTimeOffset instant, TimeZoneInfo timeZone)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    private static bool IsInBucket(
        DateTimeOffset instant,
        TimeZoneInfo timeZone,
        DateOnly bucketStart,
        DateOnly bucketEnd)
    {
        var localDate = ToLocalDate(instant, timeZone);
        return localDate >= bucketStart && localDate <= bucketEnd;
    }

    private static List<(DateOnly Start, DateOnly End, string Label)> BuildTrendBuckets(
        DateOnly startDate,
        DateOnly endDate,
        string granularity)
    {
        var buckets = new List<(DateOnly Start, DateOnly End, string Label)>();

        if (granularity == "day")
        {
            for (var cursor = startDate; cursor <= endDate; cursor = cursor.AddDays(1))
            {
                buckets.Add((cursor, cursor, cursor.ToString("MMM dd", CultureInfo.InvariantCulture)));
            }

            return buckets;
        }

        if (granularity == "week")
        {
            var cursor = startDate;
            while (cursor <= endDate)
            {
                var daysUntilSunday = ((int)DayOfWeek.Sunday - (int)cursor.DayOfWeek + 7) % 7;
                var candidateEnd = cursor.AddDays(daysUntilSunday);
                var bucketEnd = candidateEnd > endDate ? endDate : candidateEnd;
                var label = $"{cursor:MMM dd}–{bucketEnd:MMM dd}";
                buckets.Add((cursor, bucketEnd, label));
                cursor = bucketEnd.AddDays(1);
            }

            return buckets;
        }

        var monthCursor = startDate;
        while (monthCursor <= endDate)
        {
            var lastDayOfMonth = new DateOnly(
                monthCursor.Year,
                monthCursor.Month,
                DateTime.DaysInMonth(monthCursor.Year, monthCursor.Month));
            var bucketEnd = lastDayOfMonth > endDate ? endDate : lastDayOfMonth;
            buckets.Add((monthCursor, bucketEnd, monthCursor.ToString("MMM yyyy", CultureInfo.InvariantCulture)));
            monthCursor = bucketEnd.AddDays(1);
        }

        return buckets;
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static DateTimeOffset ToUtcOffset(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        var offset = timeZone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    private static string NormalizeCurrency(string? currency, string fallback)
        => string.IsNullOrWhiteSpace(currency) ? fallback : currency.Trim().ToUpperInvariant();

    private static decimal ComputeRatePercent(int numerator, int denominator)
        => denominator == 0
            ? 0m
            : Math.Round((decimal)numerator * 100m / denominator, 1, MidpointRounding.AwayFromZero);

    private static string FormatPaymentMethod(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Cash",
        PaymentMethod.CardTerminal => "Card Terminal",
        PaymentMethod.BankTransfer => "Bank Transfer",
        PaymentMethod.OnlineGateway => "Online Gateway",
        _ => method.ToString()
    };

    private static string FormatCsvCell(string value)
    {
        var safe = value;
        if (safe.Length > 0 &&
            (safe[0] is '=' or '+' or '@' or '\t' or '\r' ||
             (safe[0] == '-' && !decimal.TryParse(safe, NumberStyles.Number, CultureInfo.InvariantCulture, out _))))
        {
            safe = "'" + safe;
        }

        if (safe.IndexOfAny([',', '"', '\r', '\n']) >= 0)
        {
            safe = "\"" + safe.Replace("\"", "\"\"") + "\"";
        }

        return safe;
    }

    private static CsvReportFileResult CreateCsvResult(string fileName, string content)
    {
        var utf8Bom = Encoding.UTF8.GetPreamble();
        var bodyBytes = Encoding.UTF8.GetBytes(content);
        var combined = new byte[utf8Bom.Length + bodyBytes.Length];
        Buffer.BlockCopy(utf8Bom, 0, combined, 0, utf8Bom.Length);
        Buffer.BlockCopy(bodyBytes, 0, combined, utf8Bom.Length, bodyBytes.Length);

        return new CsvReportFileResult(
            FileName: fileName,
            ContentType: "text/csv; charset=utf-8",
            ContentBytes: combined);
    }

    private sealed record ResolvedAnalyticsContext(
        DateOnly StartDate,
        DateOnly EndDate,
        DateTimeOffset StartUtc,
        DateTimeOffset EndExclusiveUtc,
        TimeZoneInfo TimeZone,
        string TimeZoneId,
        string DefaultCurrency,
        string Granularity);
}
