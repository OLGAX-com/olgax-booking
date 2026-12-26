using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.BusinessManagement.Analytics.Contracts;

/// <summary>
/// Validated date-range query for Analytics and CSV report endpoints (<c>M5-F02</c>, <c>M5-F03</c>, <c>M5-F08</c>).
/// </summary>
public sealed record AnalyticsDateRangeQuery(
    DateOnly? StartDate = null,
    DateOnly? EndDate = null);

/// <summary>
/// Validated time-series query for appointment and revenue trend charts (<c>M5-F07</c>).
/// </summary>
public sealed record AnalyticsTrendsQuery(
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    string? Granularity = null);

/// <summary>
/// Revenue and recorded payment breakdown strictly scoped to one currency (<c>D6</c>).
/// Excludes unverified revenue metrics such as profit margins or operating expenses.
/// </summary>
public sealed record CurrencyRevenueSummary(
    string Currency,
    decimal GrossCollected,
    decimal DepositsCollected,
    decimal BalanceCollected,
    decimal FullPaymentsCollected,
    decimal TotalRefunded,
    decimal NetCollected,
    decimal PendingPaymentAmount,
    decimal FailedPaymentAmount,
    decimal UnpaidBookedAmount,
    int SucceededPaymentCount,
    int RefundCount,
    int BookedAppointmentCount);

/// <summary>
/// Breakdown of succeeded recorded payments by offline payment method and currency (<c>M5-F02</c>).
/// </summary>
public sealed record PaymentMethodBreakdownItem(
    string PaymentMethod,
    string Currency,
    int SucceededCount,
    decimal SucceededAmount);

/// <summary>
/// Response DTO for <c>GET /api/v1/businesses/{businessId}/analytics/revenue</c> (<c>M5-F02</c>).
/// </summary>
public sealed record RevenueAnalyticsResponse(
    Guid BusinessId,
    DateOnly StartDate,
    DateOnly EndDate,
    string TimeZoneId,
    string DefaultCurrency,
    IReadOnlyList<CurrencyRevenueSummary> Currencies,
    IReadOnlyList<PaymentMethodBreakdownItem> PaymentMethods);

/// <summary>
/// Service performance row built from historical <c>AppointmentService</c> booking-time snapshots (<c>M5-F03</c>).
/// </summary>
public sealed record ServicePerformanceItem(
    Guid ServiceId,
    string ServiceName,
    bool IsCatalogActive,
    int BookingCount,
    int CompletedCount,
    int CancelledCount,
    int NoShowCount,
    decimal CompletionRatePercent,
    int TotalDurationMinutes,
    decimal BookedSnapshotValue,
    string Currency);

/// <summary>
/// Response DTO for <c>GET /api/v1/businesses/{businessId}/analytics/services</c> (<c>M5-F03</c>).
/// </summary>
public sealed record ServicePerformanceAnalyticsResponse(
    Guid BusinessId,
    DateOnly StartDate,
    DateOnly EndDate,
    string TimeZoneId,
    string Currency,
    int TotalServicesTracked,
    int TotalServiceLines,
    decimal TotalBookedSnapshotValue,
    IReadOnlyList<ServicePerformanceItem> Items);

/// <summary>
/// Staff performance row aggregated across assigned <c>AppointmentService</c> lines (<c>M5-F03</c>, <c>D5</c>, <c>D8</c>).
/// </summary>
public sealed record StaffPerformanceItem(
    Guid StaffMemberId,
    string StaffName,
    string? JobTitle,
    bool IsActive,
    int AssignedServiceLineCount,
    int UniqueAppointmentCount,
    int CompletedCount,
    int CancelledCount,
    int NoShowCount,
    decimal CompletionRatePercent,
    int TotalScheduledMinutes,
    decimal BookedSnapshotValue,
    string Currency);

/// <summary>
/// Response DTO for <c>GET /api/v1/businesses/{businessId}/analytics/staff</c> (<c>M5-F03</c>).
/// </summary>
public sealed record StaffPerformanceAnalyticsResponse(
    Guid BusinessId,
    DateOnly StartDate,
    DateOnly EndDate,
    string TimeZoneId,
    string Currency,
    int TotalStaffTracked,
    int TotalServiceLines,
    decimal TotalBookedSnapshotValue,
    IReadOnlyList<StaffPerformanceItem> Items);

/// <summary>
/// Single time-series bucket for appointment volume and settled revenue trends (<c>M5-F07</c>).
/// </summary>
public sealed record AnalyticsTrendPoint(
    DateOnly BucketStart,
    DateOnly BucketEnd,
    string Label,
    int AppointmentCount,
    int CompletedCount,
    int CancelledOrNoShowCount,
    decimal SettledRevenue,
    decimal RefundedAmount,
    decimal NetRevenue);

/// <summary>
/// Response DTO for <c>GET /api/v1/businesses/{businessId}/analytics/trends</c> (<c>M5-F07</c>).
/// </summary>
public sealed record AnalyticsTrendsResponse(
    Guid BusinessId,
    DateOnly StartDate,
    DateOnly EndDate,
    string TimeZoneId,
    string Currency,
    string Granularity,
    IReadOnlyList<AnalyticsTrendPoint> Points);

/// <summary>
/// Booking status slice for the Figma <c>(D04)</c> status distribution donut chart.
/// </summary>
public sealed record BookingStatusDistributionItem(
    string Status,
    int Count,
    decimal Percentage);

/// <summary>
/// Booking channel slice comparing public web vs internal staff bookings (<c>D04</c>).
/// </summary>
public sealed record BookingSourceBreakdownItem(
    string SourceKey,
    string Label,
    int Count,
    decimal Percentage);

/// <summary>
/// Consolidated overview response powering the Figma <c>(D04)</c> Booking Statistics &amp; Analytics view.
/// </summary>
public sealed record AnalyticsOverviewResponse(
    Guid BusinessId,
    DateOnly StartDate,
    DateOnly EndDate,
    string TimeZoneId,
    string Currency,
    int TotalBookings,
    int CompletedBookings,
    int ConfirmedBookings,
    int PendingBookings,
    int CancelledBookings,
    int NoShowBookings,
    decimal CompletionRatePercent,
    decimal CancellationOrNoShowRatePercent,
    decimal DailyAverageBookings,
    decimal WeekendSharePercent,
    DateOnly? PeakDayDate,
    int PeakDayBookings,
    IReadOnlyList<BookingStatusDistributionItem> StatusDistribution,
    IReadOnlyList<BookingSourceBreakdownItem> BookingSources);

/// <summary>
/// Generated UTF-8 CSV export payload for operational reports (<c>M5-F08</c>).
/// </summary>
public sealed record CsvReportFileResult(
    string FileName,
    string ContentType,
    byte[] ContentBytes);

// Repository projection records

public sealed record AnalyticsBusinessInfo(
    Guid BusinessId,
    string Name,
    string TimeZoneId,
    string DefaultCurrency);

public sealed record AnalyticsAppointmentRow(
    Guid AppointmentId,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    AppointmentStatus Status,
    BookingSource BookingSource,
    string Currency,
    decimal TotalAmount,
    decimal SettledNetAmount,
    string CustomerName,
    string? ServiceSummary,
    string? StaffSummary);

public sealed record AnalyticsAppointmentLineRow(
    Guid AppointmentId,
    Guid ServiceId,
    string ServiceNameSnapshot,
    bool IsCatalogServiceActive,
    Guid StaffMemberId,
    string StaffFullName,
    string? StaffJobTitle,
    bool IsStaffActive,
    int DurationMinutesSnapshot,
    decimal UnitPriceSnapshot,
    AppointmentStatus AppointmentStatus);

public sealed record AnalyticsPaymentRow(
    Guid PaymentId,
    Guid AppointmentId,
    decimal Amount,
    string Currency,
    PaymentType PaymentType,
    PaymentTransactionStatus PaymentStatus,
    PaymentMethod PaymentMethod,
    DateTimeOffset EffectiveAt,
    string CustomerName);

public sealed record AnalyticsRefundRow(
    Guid RefundId,
    Guid PaymentId,
    decimal Amount,
    string Currency,
    RefundStatus Status,
    DateTimeOffset CreatedAt);
