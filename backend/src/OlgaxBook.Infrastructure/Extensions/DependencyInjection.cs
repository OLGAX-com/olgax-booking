using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Services;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Services;
using OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;
using OlgaxBook.Application.BusinessManagement.Dashboard.Services;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Services;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Services;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Integrations.Checkout;
using OlgaxBook.Application.Modules.Integrations.Notifications;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Integrations.Refunds;
using OlgaxBook.Application.Modules.Integrations.Reminders;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Infrastructure.BusinessManagement.Repositories;
using OlgaxBook.Infrastructure.BusinessManagement.Services;
using OlgaxBook.Infrastructure.Events;
using OlgaxBook.Infrastructure.Modules.Booking.Availability;
using OlgaxBook.Infrastructure.Modules.Booking.Commands;
using OlgaxBook.Infrastructure.Modules.Booking.Queries;
using OlgaxBook.Infrastructure.Modules.Integrations.Checkout;
using OlgaxBook.Infrastructure.Modules.Integrations.Email;
using OlgaxBook.Infrastructure.Modules.Integrations.Email.Events;
using OlgaxBook.Infrastructure.Modules.Integrations.Notifications;
using OlgaxBook.Infrastructure.Modules.Integrations.Payments;
using OlgaxBook.Infrastructure.Modules.Integrations.Refunds;
using OlgaxBook.Infrastructure.Modules.Integrations.Reminders;
using OlgaxBook.Infrastructure.Modules.Platform.Businesses;
using OlgaxBook.Infrastructure.Modules.Platform.Identity;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.Customers;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.Services;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.Staff;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Authorization;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        // Database
        services.AddDbContext<OlgaxBookDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());

        // ASP.NET Core Identity
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Stores.SchemaVersion =
                    IdentitySchemaVersions.Version2;
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<OlgaxBookDbContext>();

        // Live business membership reader for per-request authorization (D2)
        services.AddScoped<IBusinessMembershipReader, BusinessMembershipReader>();

        // Shared Foundation — In-Process Event Dispatcher (SF-06 / Task 7)
        services.AddScoped<IEventPublisher, InProcessEventPublisher>();

        // Platform authentication & user registration (M1-F01 / M1-F02 / M1-P01)
        services.AddScoped<IUserRegistrationStore, IdentityUserRegistrationStore>();
        services.AddScoped<IEmailVerificationStore, IdentityEmailVerificationStore>();
        services.AddScoped(sp =>
        {
            var configuration = sp.GetService<IConfiguration>();
            var frontendBaseUrl =
                configuration?["App:FrontendBaseUrl"]
                ?? configuration?["Frontend:BaseUrl"]
                ?? "http://localhost:5173";
            return new EmailVerificationOptions(frontendBaseUrl);
        });
        services.AddScoped<IEmailVerificationService, EmailVerificationService>();
        services.AddScoped<IRegisterUserHandler, RegisterUserHandler>();
        services.AddScoped<IAuthSessionStore, IdentityAuthSessionStore>();
        services.AddScoped<IProfileStore, IdentityProfileStore>();
        services.AddScoped<ProfileHandler>();
        services.AddScoped<ILoginHandler, LoginHandler>();
        services.AddScoped<IRefreshSessionHandler, RefreshSessionHandler>();
        services.AddScoped<ILogoutHandler, LogoutHandler>();
        services.AddScoped<IGetCurrentUserHandler, GetCurrentUserHandler>();

        // Platform business workspaces (M1-F04 / M1-F05 / M1-F06)
        services.AddScoped<IBusinessCreationStore, BusinessCreationStore>();
        services.AddScoped<ICreateBusinessHandler, CreateBusinessHandler>();
        services.AddScoped<IAccessibleBusinessesReader, AccessibleBusinessesReader>();
        services.AddScoped<IGetAccessibleBusinessesHandler, GetAccessibleBusinessesHandler>();
        services.AddScoped<IBusinessProfileStore, BusinessProfileStore>();
        services.AddScoped<IBusinessMembers, BusinessMembers>();
        services.AddScoped<IInvitationService, InvitationService>();
        services.AddScoped<IGetBusinessProfileHandler, GetBusinessProfileHandler>();
        services.AddScoped<IUpdateBusinessProfileHandler, UpdateBusinessProfileHandler>();
        services.AddScoped<IUpdateBusinessStatusHandler, UpdateBusinessStatusHandler>();
        services.AddScoped<IPublicBusinessReader, PublicBusinessReader>();
        services.AddScoped<IGetPublicBusinessHandler, GetPublicBusinessHandler>();

        // Module 3 — Resource Management: Customers & Booking Lookup (M3-F07 / Task 52)
        services.AddScoped<IBusinessCustomerStore, BusinessCustomerStore>();
        services.AddScoped<IBusinessCustomerService, BusinessCustomerService>();
        services.AddScoped<ICustomerAppointmentHistoryService, CustomerAppointmentHistoryService>();

        // Module 3 — Resource Management: Service Catalog (M3-F01 / Task 45)
        services.AddScoped<IServiceCatalogStore, ServiceCatalogStore>();
        services.AddScoped<IServiceCatalogService, ServiceCatalogService>();

        // Module 3 — Resource Management: Staff Profiles & M1 Linking (M3-F03 / Task 47)
        services.AddScoped<IStaffStore, StaffStore>();
        services.AddScoped<StaffService>();
        services.AddScoped<IStaffService>(sp => sp.GetRequiredService<StaffService>());
        services.AddScoped<IStaffLinkingService>(sp => sp.GetRequiredService<StaffService>());

        // Module 3 — Resource Management: Staff-to-Service Assignments (M3-F04 / Task 49)
        services.AddScoped<IStaffServiceAssignmentStore, StaffServiceAssignmentStore>();
        services.AddScoped<IStaffServiceAssignmentService, StaffServiceAssignmentService>();

        // Module 3 — Resource Management: Recurring Staff Schedules (M3-F05 / Task 50)
        services.AddScoped<IStaffScheduleStore, StaffScheduleStore>();
        services.AddScoped<IStaffScheduleService, StaffScheduleService>();

        // Module 3 — Resource Management: Staff Availability Exceptions (M3-F06 / Task 51)
        services.AddScoped<IStaffExceptionStore, StaffExceptionStore>();
        services.AddScoped<IStaffExceptionService, StaffExceptionService>();

        // Module 5 — Business Operational Settings (M5-F04 / Task 65)
        services.AddScoped<IBusinessSettingRepository, BusinessSettingRepository>();
        services.AddScoped<IBusinessSettingsAuditPublisher, BusinessSettingsAuditPublisher>();
        services.AddSingleton<BusinessSettingsValidator>();
        services.AddScoped<BusinessSettingsService>();
        services.AddScoped<IBusinessSettingsService>(
            sp => sp.GetRequiredService<BusinessSettingsService>());
        services.AddScoped<IBusinessSettingsReader>(
            sp => sp.GetRequiredService<BusinessSettingsService>());

        // Module 5 — Operating Hours, Holidays & Audit Logs (M5-F05 / M5-F06 / Task 67)
        services.AddScoped<IBusinessAuditLogWriter, BusinessAuditLogWriter>();
        services.AddScoped<IOperatingHoursRepository, OperatingHoursRepository>();
        services.AddSingleton<OperatingHoursValidator>();
        services.AddScoped<OperatingHoursService>();
        services.AddScoped<IOperatingHoursService>(
            sp => sp.GetRequiredService<OperatingHoursService>());
        services.AddScoped<IOperatingHoursReader>(
            sp => sp.GetRequiredService<OperatingHoursService>());
        services.AddScoped<IBusinessHolidaysService, BusinessHolidaysService>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IAuditLogService, AuditLogService>();

        // Module 5 — Business Overview Dashboard (M5-F01 / Task 71)
        services.AddScoped<IDashboardOverviewRepository, DashboardOverviewRepository>();
        services.AddScoped<IDashboardOverviewService, DashboardOverviewService>();

        // Module 5 — Business Analytics & Operational Reports (M5-F02 / M5-F03 / M5-F07 / M5-F08)
        services.AddScoped<IBusinessAnalyticsRepository, BusinessAnalyticsRepository>();
        services.AddScoped<IBusinessAnalyticsService, BusinessAnalyticsService>();

        // Module 2 — Booking & Availability: Timezone Windowing, Availability Engine, Commands & Queries (M2-F02 / M2-F03 / M2-F05 / Tasks 30-38)
        services.AddSingleton<IStaffFreeIntervalResolver, StaffFreeIntervalResolver>();
        services.AddSingleton<ISequentialAvailabilityMatcher, SequentialAvailabilityMatcher>();
        services.AddScoped<IAvailabilityQueryStore, AvailabilityQueryStore>();
        services.AddScoped<IAvailabilityQueryService, AvailabilityQueryService>();
        services.AddScoped<IBookingCreationStore, BookingCreationStore>();
        services.AddScoped<ICreateAppointmentHandler, CreateAppointmentCommandHandler>();
        services.AddScoped<IAppointmentLifecycleStore, AppointmentLifecycleStore>();
        services.AddScoped<IAppointmentLifecycleService, AppointmentLifecycleService>();
        services.AddScoped<IAppointmentQueryStore, AppointmentQueryStore>();
        services.AddScoped<IAppointmentQueryService, AppointmentQueryService>();
        services.AddScoped<IMyAppointmentsQueryStore, MyAppointmentsQueryStore>();
        services.AddScoped<IGetMyAppointmentsHandler, GetMyAppointmentsHandler>();

        // Module 4 — Notifications, Email & Scheduled Reminders (M4-F01 / M4-F02 / Tasks 55-57)
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IReminderStore, ReminderStore>();
        services.AddScoped<IReminderService, ReminderService>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, AppointmentCreatedEmailHandler>();
        services.AddScoped<IEventHandler<AppointmentRescheduledEvent>, AppointmentRescheduledEmailHandler>();
        services.AddScoped<IEventHandler<AppointmentCancelledEvent>, AppointmentCancelledEmailHandler>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, AppointmentCreatedReminderHandler>();
        services.AddScoped<IEventHandler<AppointmentRescheduledEvent>, AppointmentRescheduledReminderHandler>();
        services.AddScoped<IEventHandler<AppointmentCancelledEvent>, AppointmentCancelledReminderHandler>();
        services.AddScoped<IEventHandler<BusinessInvitationCreatedEvent>, MemberInvitedEmailHandler>();
        services.AddScoped<IPaymentSummaryStore, PaymentSummaryStore>();
        services.AddScoped<IPaymentSummaryService, PaymentSummaryService>();

        // Module 4 — Manual Payment Recording & Listing (M4-F04 / Task 59)
        services.AddScoped<IPaymentStore, PaymentStore>();
        services.AddScoped<IPaymentService, PaymentService>();

        // Module 4 — Manual Refund Recording (M4-F06 / Task 63)
        services.AddScoped<IRefundStore, RefundStore>();
        services.AddScoped<IRefundService, RefundService>();

        // Module 4 — Notification History & Manual Resend (M4-F03 / Task 58)
        services.AddScoped<INotificationStore, NotificationStore>();
        services.AddScoped<INotificationService>(sp =>
        {
            var config = sp.GetService<IConfiguration>();
            var frontendBaseUrl = config?["App:FrontendBaseUrl"] ?? config?["Frontend:BaseUrl"];

            return new NotificationService(
                sp.GetRequiredService<INotificationStore>(),
                sp.GetRequiredService<IBusinessAuthorizationService>(),
                sp.GetRequiredService<ICurrentUser>(),
                sp.GetRequiredService<IEmailSender>(),
                frontendBaseUrl);
        });

        // Module 4 — Post-MVP Online Customer Payment / Deposit Checkout & Webhooks (T-M4P01-1 / M4-F07 / M4-F08)
        services.AddOptions<PaymentGatewaySettings>();
        services.AddSingleton<IPaymentGatewayAdapter, OlgaxPayGatewayAdapter>();
        services.AddScoped<IOnlineCheckoutStore, OnlineCheckoutStore>();
        services.AddScoped<IOnlineCheckoutService, OnlineCheckoutService>();

        return services;
    }
}
