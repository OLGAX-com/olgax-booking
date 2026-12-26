using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;

namespace OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;

/// <summary>
/// Read-only persistence projections for Module 5 business analytics and operational CSV exports
/// (<c>M5-F02</c>, <c>M5-F03</c>, <c>M5-F07</c>, <c>M5-F08</c>).
/// </summary>
public interface IBusinessAnalyticsRepository
{
    Task<AnalyticsBusinessInfo?> GetBusinessInfoAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnalyticsAppointmentRow>> GetAppointmentsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnalyticsAppointmentLineRow>> GetAppointmentLinesInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnalyticsPaymentRow>> GetPaymentsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AnalyticsRefundRow>> GetRefundsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Application service providing validated Module 5 analytics summaries, trend series,
/// and CSV operational exports.
/// </summary>
public interface IBusinessAnalyticsService
{
    Task<AnalyticsOverviewResponse> GetOverviewAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);

    Task<RevenueAnalyticsResponse> GetRevenueAnalyticsAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);

    Task<ServicePerformanceAnalyticsResponse> GetServicePerformanceAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);

    Task<StaffPerformanceAnalyticsResponse> GetStaffPerformanceAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);

    Task<AnalyticsTrendsResponse> GetTrendsAsync(
        Guid businessId,
        AnalyticsTrendsQuery query,
        CancellationToken cancellationToken = default);

    Task<CsvReportFileResult> ExportAppointmentsCsvAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);

    Task<CsvReportFileResult> ExportPaymentsCsvAsync(
        Guid businessId,
        AnalyticsDateRangeQuery query,
        CancellationToken cancellationToken = default);
}
