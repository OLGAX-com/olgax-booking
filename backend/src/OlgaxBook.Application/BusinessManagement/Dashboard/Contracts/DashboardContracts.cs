using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.BusinessManagement.Dashboard.Contracts;

public sealed record AppointmentStatusBreakdownDto(
    int Pending,
    int Confirmed,
    int Completed,
    int Cancelled,
    int NoShow);

public sealed record DashboardServiceLineDto(
    string ServiceName,
    string? StaffName);

public sealed record DashboardAppointmentItemDto(
    Guid Id,
    string ReferenceCode,
    string CustomerName,
    bool IsGuest,
    IReadOnlyList<DashboardServiceLineDto> Services,
    string StartTime,
    string? EndTime,
    string DateLabel,
    string Status,
    string PaymentStatus,
    MoneyResponse TotalAmount);

public sealed record DashboardActiveCountsDto(
    int Services,
    int StaffMembers,
    int Customers);

public sealed record DashboardRevenueSummaryDto(
    MoneyResponse Today,
    MoneyResponse Week,
    MoneyResponse Month);

public sealed record SetupChecklistStepDto(
    string Key,
    string Label,
    bool Completed);

public sealed record DashboardSetupProgressDto(
    int CompletedCount,
    int TotalCount,
    IReadOnlyList<SetupChecklistStepDto> Steps);

public sealed record BookingTrendPointDto(
    string Label,
    int Count,
    bool IsCurrentDay);

public sealed record DashboardActivityItemDto(
    string Id,
    string Title,
    string Description,
    string TimeAgo,
    string Tone);

/// <summary>
/// Response contract for <c>GET /api/v1/businesses/{businessId}/dashboard/overview</c> (<c>M5-F01</c>).
/// Business-wide revenue, active counts, setup progress, and audit activity are <c>null</c> for <c>Staff</c> (<c>D2</c>).
/// </summary>
public sealed record BusinessDashboardOverviewResponse(
    Guid BusinessId,
    string BusinessName,
    string BusinessTimeZone,
    string Date,
    string FormattedDate,
    string ViewerDisplayName,
    string? ViewerFullName,
    string ViewerRole,
    int TodayAppointmentCount,
    AppointmentStatusBreakdownDto StatusBreakdown,
    IReadOnlyList<DashboardAppointmentItemDto> UpcomingAppointments,
    DashboardActiveCountsDto? ActiveCounts,
    DashboardRevenueSummaryDto? SettledRevenue,
    DashboardSetupProgressDto? SetupProgress,
    IReadOnlyList<DashboardActivityItemDto>? RecentActivity,
    IReadOnlyList<BookingTrendPointDto>? BookingTrend);
