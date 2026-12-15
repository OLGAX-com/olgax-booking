using OlgaxBook.Application.BusinessManagement.Dashboard.Contracts;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;

public sealed record DashboardBusinessInfo(
    Guid Id,
    string Name,
    string TimeZone,
    string Currency,
    bool IsActive);

public sealed record DashboardViewerInfo(
    string DisplayName,
    string? FullName,
    Guid? LinkedStaffMemberId);

public sealed record DashboardAppointmentServiceData(
    string ServiceName,
    string? StaffName);

public sealed record DashboardPaymentData(
    decimal Amount,
    PaymentTransactionStatus Status,
    decimal SucceededRefundAmount);

public sealed record DashboardAppointmentData(
    Guid Id,
    string CustomerName,
    bool IsGuest,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    AppointmentStatus Status,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<DashboardAppointmentServiceData> Services,
    IReadOnlyList<DashboardPaymentData> Payments);

public sealed record DashboardSetupStateData(
    int ActiveServicesCount,
    int ActiveStaffCount,
    int CustomersCount,
    bool HasOperatingHours,
    bool HasCustomSettings);

public sealed record DashboardRecentAuditData(
    Guid Id,
    string Action,
    string EntityType,
    DateTimeOffset OccurredAtUtc);

public interface IDashboardOverviewRepository
{
    Task<DashboardBusinessInfo?> GetBusinessInfoAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<DashboardViewerInfo> GetViewerInfoAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardAppointmentData>> GetAppointmentsInRangeAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        DateTimeOffset toUtcExclusive,
        Guid? staffMemberIdFilter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardAppointmentData>> GetUpcomingAppointmentsAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        Guid? staffMemberIdFilter,
        int limit,
        CancellationToken cancellationToken = default);

    Task<decimal> GetSettledRevenueAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        DateTimeOffset toUtcExclusive,
        CancellationToken cancellationToken = default);

    Task<DashboardSetupStateData> GetSetupStateAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardRecentAuditData>> GetRecentAuditLogsAsync(
        Guid businessId,
        int limit,
        CancellationToken cancellationToken = default);
}

public interface IDashboardOverviewService
{
    Task<BusinessDashboardOverviewResponse> GetOverviewAsync(
        Guid businessId,
        DateOnly? date,
        CancellationToken cancellationToken = default);
}
