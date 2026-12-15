using System.Globalization;
using OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;
using OlgaxBook.Application.BusinessManagement.Dashboard.Contracts;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.BusinessManagement.Dashboard.Services;

/// <summary>
/// Builds the Module 5 Business Overview Dashboard (<c>M5-F01</c> / Task 71)
/// evaluated strictly in <c>Business.TimeZone</c> and scoped by <c>D2</c> role rules.
/// </summary>
public sealed class DashboardOverviewService : IDashboardOverviewService
{
    private readonly IDashboardOverviewRepository _repository;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;

    public DashboardOverviewService(
        IDashboardOverviewRepository repository,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
    }

    public async Task<BusinessDashboardOverviewResponse> GetOverviewAsync(
        Guid businessId,
        DateOnly? date,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        var business = await _repository.GetBusinessInfoAsync(businessId, cancellationToken);
        if (business is null || !business.IsActive)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        var userId = _currentUser.UserId ?? membership.UserId;
        var viewer = await _repository.GetViewerInfoAsync(businessId, userId, cancellationToken);
        var timeZone = ResolveTimeZone(business.TimeZone);
        var nowUtc = DateTimeOffset.UtcNow;

        var targetDate = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(nowUtc, timeZone).DateTime);
        var todayStartUtc = ToUtcStartOfDay(targetDate, timeZone);
        var todayEndUtc = ToUtcStartOfDay(targetDate.AddDays(1), timeZone);

        var isAdminOrOwner = membership.Role is BusinessRole.Owner or BusinessRole.Admin;
        Guid? staffFilter = isAdminOrOwner
            ? null
            : viewer.LinkedStaffMemberId ?? Guid.Empty;

        // Fetch 7-day window ending on targetDate (covers today's KPIs + 7-day trend chart).
        var trendStartDate = targetDate.AddDays(-6);
        var trendStartUtc = ToUtcStartOfDay(trendStartDate, timeZone);
        var windowAppointments = await _repository.GetAppointmentsInRangeAsync(
            businessId,
            trendStartUtc,
            todayEndUtc,
            staffFilter,
            cancellationToken);

        var todaysAppointments = windowAppointments
            .Where(item => item.StartAtUtc >= todayStartUtc && item.StartAtUtc < todayEndUtc)
            .ToList();

        var statusBreakdown = new AppointmentStatusBreakdownDto(
            Pending: todaysAppointments.Count(a => a.Status == AppointmentStatus.Pending),
            Confirmed: todaysAppointments.Count(a => a.Status == AppointmentStatus.Confirmed),
            Completed: todaysAppointments.Count(a => a.Status == AppointmentStatus.Completed),
            Cancelled: todaysAppointments.Count(a => a.Status == AppointmentStatus.Cancelled),
            NoShow: todaysAppointments.Count(a => a.Status == AppointmentStatus.NoShow));

        var upcomingFromUtc = targetDate == DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(nowUtc, timeZone).DateTime)
            ? todayStartUtc
            : todayStartUtc;

        var upcomingRaw = await _repository.GetUpcomingAppointmentsAsync(
            businessId,
            upcomingFromUtc,
            staffFilter,
            limit: 8,
            cancellationToken);

        var upcomingItems = upcomingRaw
            .Select(item => MapAppointmentItem(item, timeZone))
            .ToList();

        DashboardActiveCountsDto? activeCounts = null;
        DashboardRevenueSummaryDto? settledRevenue = null;
        DashboardSetupProgressDto? setupProgress = null;
        IReadOnlyList<DashboardActivityItemDto>? recentActivity = null;
        IReadOnlyList<BookingTrendPointDto>? bookingTrend = null;

        if (isAdminOrOwner)
        {
            var weekStartDate = GetStartOfWeek(targetDate);
            var monthStartDate = new DateOnly(targetDate.Year, targetDate.Month, 1);

            var todayRevenue = await _repository.GetSettledRevenueAsync(
                businessId,
                todayStartUtc,
                todayEndUtc,
                cancellationToken);
            var weekRevenue = await _repository.GetSettledRevenueAsync(
                businessId,
                ToUtcStartOfDay(weekStartDate, timeZone),
                todayEndUtc,
                cancellationToken);
            var monthRevenue = await _repository.GetSettledRevenueAsync(
                businessId,
                ToUtcStartOfDay(monthStartDate, timeZone),
                todayEndUtc,
                cancellationToken);
            var setupState = await _repository.GetSetupStateAsync(businessId, cancellationToken);
            var recentLogs = await _repository.GetRecentAuditLogsAsync(businessId, limit: 5, cancellationToken);

            var currency = string.IsNullOrWhiteSpace(business.Currency) ? "LKR" : business.Currency;
            settledRevenue = new DashboardRevenueSummaryDto(
                Today: new MoneyResponse(todayRevenue, currency),
                Week: new MoneyResponse(weekRevenue, currency),
                Month: new MoneyResponse(monthRevenue, currency));

            activeCounts = new DashboardActiveCountsDto(
                Services: setupState.ActiveServicesCount,
                StaffMembers: setupState.ActiveStaffCount,
                Customers: setupState.CustomersCount);

            setupProgress = BuildSetupProgress(setupState);
            recentActivity = recentLogs
                .Select(item => MapActivityItem(item, nowUtc))
                .ToList();

            bookingTrend = BuildSevenDayTrend(trendStartDate, targetDate, windowAppointments, timeZone);
        }

        return new BusinessDashboardOverviewResponse(
            BusinessId: businessId,
            BusinessName: business.Name,
            BusinessTimeZone: business.TimeZone,
            Date: targetDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FormattedDate: targetDate.ToDateTime(TimeOnly.MinValue)
                .ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture),
            ViewerDisplayName: viewer.DisplayName,
            ViewerFullName: viewer.FullName,
            ViewerRole: membership.Role.ToString(),
            TodayAppointmentCount: todaysAppointments.Count,
            StatusBreakdown: statusBreakdown,
            UpcomingAppointments: upcomingItems,
            ActiveCounts: activeCounts,
            SettledRevenue: settledRevenue,
            SetupProgress: setupProgress,
            RecentActivity: recentActivity,
            BookingTrend: bookingTrend);
    }

    private static DashboardSetupProgressDto BuildSetupProgress(DashboardSetupStateData state)
    {
        var steps = new List<SetupChecklistStepDto>
        {
            new("workspace", "Workspace profile", true),
            new("hours", "Operating hours", state.HasOperatingHours),
            new("services", "Add your services", state.ActiveServicesCount > 0),
            new("staff", "Add staff members", state.ActiveStaffCount > 0),
            new("policies", "Booking policies", state.HasCustomSettings),
        };

        var completed = steps.Count(step => step.Completed);
        return new DashboardSetupProgressDto(completed, steps.Count, steps);
    }

    private static IReadOnlyList<BookingTrendPointDto> BuildSevenDayTrend(
        DateOnly startDate,
        DateOnly targetDate,
        IReadOnlyList<DashboardAppointmentData> appointments,
        TimeZoneInfo timeZone)
    {
        var countsByDate = appointments
            .GroupBy(item => DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(item.StartAtUtc, timeZone).DateTime))
            .ToDictionary(group => group.Key, group => group.Count());

        var points = new List<BookingTrendPointDto>(7);
        for (var i = 0; i < 7; i++)
        {
            var day = startDate.AddDays(i);
            countsByDate.TryGetValue(day, out var count);
            points.Add(new BookingTrendPointDto(
                Label: day.ToDateTime(TimeOnly.MinValue).ToString("d MMM", CultureInfo.InvariantCulture),
                Count: count,
                IsCurrentDay: day == targetDate));
        }

        return points;
    }

    private static DashboardAppointmentItemDto MapAppointmentItem(
        DashboardAppointmentData item,
        TimeZoneInfo timeZone)
    {
        var localStart = TimeZoneInfo.ConvertTime(item.StartAtUtc, timeZone);
        var localEnd = TimeZoneInfo.ConvertTime(item.EndAtUtc, timeZone);
        var shortRef = $"#OB-{item.Id.ToString("N")[..6].ToUpperInvariant()}";

        return new DashboardAppointmentItemDto(
            Id: item.Id,
            ReferenceCode: shortRef,
            CustomerName: item.CustomerName,
            IsGuest: item.IsGuest,
            Services: item.Services
                .Select(s => new DashboardServiceLineDto(s.ServiceName, s.StaffName))
                .ToList(),
            StartTime: localStart.ToString("hh:mm tt", CultureInfo.InvariantCulture),
            EndTime: localEnd.ToString("hh:mm tt", CultureInfo.InvariantCulture),
            DateLabel: localStart.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture),
            Status: MapStatus(item.Status),
            PaymentStatus: DerivePaymentStatus(item.TotalAmount, item.Payments),
            TotalAmount: new MoneyResponse(
                item.TotalAmount,
                string.IsNullOrWhiteSpace(item.Currency) ? "LKR" : item.Currency));
    }

    private static string MapStatus(AppointmentStatus status)
    {
        return status switch
        {
            AppointmentStatus.Pending => "pending",
            AppointmentStatus.Confirmed => "confirmed",
            AppointmentStatus.Completed => "completed",
            AppointmentStatus.Cancelled => "cancelled",
            AppointmentStatus.NoShow => "noShow",
            _ => "pending",
        };
    }

    private static string DerivePaymentStatus(
        decimal totalAmount,
        IReadOnlyList<DashboardPaymentData> payments)
    {
        var succeededPaid = payments
            .Where(p => p.Status == PaymentTransactionStatus.Succeeded)
            .Sum(p => p.Amount);
        var succeededRefunded = payments
            .Where(p => p.Status == PaymentTransactionStatus.Succeeded)
            .Sum(p => p.SucceededRefundAmount);

        if (succeededPaid > 0m)
        {
            if (succeededRefunded >= succeededPaid)
            {
                return "refunded";
            }

            if (succeededRefunded > 0m)
            {
                return "partiallyRefunded";
            }

            return succeededPaid >= totalAmount ? "paid" : "partiallyPaid";
        }

        if (payments.Any(p => p.Status == PaymentTransactionStatus.Failed))
        {
            return "failed";
        }

        if (payments.Any(p => p.Status == PaymentTransactionStatus.Pending))
        {
            return "pending";
        }

        return "unpaid";
    }

    private static DashboardActivityItemDto MapActivityItem(
        DashboardRecentAuditData item,
        DateTimeOffset nowUtc)
    {
        var entityLabel = item.EntityType switch
        {
            "BusinessSettings" or "BusinessSetting" => "Operational settings",
            "BusinessOperatingHours" => "Operating hours",
            "BusinessHoliday" => "Business holiday",
            "Appointment" => "Appointment",
            "Payment" => "Payment",
            "BusinessMembership" => "Team membership",
            _ => item.EntityType,
        };

        var tone = item.Action switch
        {
            "Created" => "success",
            "Cancelled" or "Refunded" => "warning",
            _ => "info",
        };

        return new DashboardActivityItemDto(
            Id: item.Id.ToString(),
            Title: $"{entityLabel} {item.Action.ToLowerInvariant()}",
            Description: $"{item.Action} recorded on {entityLabel}.",
            TimeAgo: FormatTimeAgo(nowUtc - item.OccurredAtUtc),
            Tone: tone);
    }

    private static string FormatTimeAgo(TimeSpan elapsed)
    {
        if (elapsed.TotalMinutes < 1)
        {
            return "Just now";
        }
        if (elapsed.TotalHours < 1)
        {
            return $"{(int)elapsed.TotalMinutes}m ago";
        }
        if (elapsed.TotalDays < 1)
        {
            return $"{(int)elapsed.TotalHours}h ago";
        }
        return $"{(int)elapsed.TotalDays}d ago";
    }

    private static DateOnly GetStartOfWeek(DateOnly date)
    {
        var diff = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return date.AddDays(-diff);
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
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

    private static DateTimeOffset ToUtcStartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var localDateTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var offset = timeZone.GetUtcOffset(localDateTime);
        return new DateTimeOffset(localDateTime, offset).ToUniversalTime();
    }
}
