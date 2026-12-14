import type {
  BookingPolicySettings,
  BusinessAuditLogItem,
  BusinessHolidayItem,
  BusinessSettingsResponse,
  DayOperatingHours,
  NotificationPolicySettings,
  ValidationProblemDetailsResponse,
} from "./types"

export const DEFAULT_BOOKING_POLICIES: BookingPolicySettings = {
  publicBookingEnabled: true,
  minLeadTimeMinutes: 60,
  maxAdvanceDays: 60,
  slotIntervalMinutes: 30,
  cancellationNoticeHours: 24,
  requireDeposit: false,
}

export const DEFAULT_NOTIFICATION_POLICIES: NotificationPolicySettings = {
  emailEnabled: true,
  sendConfirmationEmail: true,
  sendReminderEmail: true,
  reminderLeadHours: 24,
}

export const mockBusinessSettings: BusinessSettingsResponse = {
  businessId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
  businessName: "Bloom & Co. Studio",
  businessTimeZone: "Asia/Colombo",
  bookingPolicies: {
    publicBookingEnabled: true,
    minLeadTimeMinutes: 120,
    maxAdvanceDays: 30,
    slotIntervalMinutes: 30,
    cancellationNoticeHours: 4,
    requireDeposit: true,
  },
  notificationPolicies: {
    emailEnabled: true,
    sendConfirmationEmail: true,
    sendReminderEmail: true,
    reminderLeadHours: 12,
  },
  updatedAtUtc: "2026-12-10T09:15:00Z",
}

export const mockDefaultBusinessSettings: BusinessSettingsResponse = {
  businessId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
  businessName: "Bloom & Co. Studio",
  businessTimeZone: "Asia/Colombo",
  bookingPolicies: { ...DEFAULT_BOOKING_POLICIES },
  notificationPolicies: { ...DEFAULT_NOTIFICATION_POLICIES },
  updatedAtUtc: null,
}

export const mockServerValidationProblem: ValidationProblemDetailsResponse = {
  type: "https://httpstatuses.com/400",
  title: "One or more validation errors occurred.",
  status: 400,
  detail: "Please correct the highlighted settings fields and try again.",
  instance: "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/settings",
  traceId: "00-7d4b2f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00",
  errors: {
    "bookingPolicies.maxAdvanceDays": [
      "Maximum advance booking window cannot exceed 365 days.",
    ],
    "notificationPolicies.reminderLeadHours": [
      "Reminder lead time must be between 1 and 168 hours.",
    ],
  },
}

/** Sample read-only audit stream (24 events) matching `M5-F06` (no secrets/tokens). */
export const mockAuditLogItems: readonly BusinessAuditLogItem[] = [
  {
    id: "aud-1024",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Updated",
    entityType: "BusinessSetting",
    entityId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
    summary:
      "Updated booking lead time to 120 minutes and enabled deposit requirement.",
    occurredAtUtc: "2026-12-14T11:42:00Z",
  },
  {
    id: "aud-1023",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Munasingha LALK",
    actorRole: "Admin",
    action: "Refunded",
    entityType: "Refund",
    entityId: "ref-9804",
    summary:
      "Recorded partial refund of LKR 1,500.00 against payment #pay-4410 (customer reschedule credit).",
    occurredAtUtc: "2026-12-14T09:18:00Z",
  },
  {
    id: "aud-1022",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Invited",
    entityType: "BusinessMembership",
    entityId: "inv-3019",
    summary:
      "Sent Admin workspace invitation to kasun.perera@example.com linked to staff profile.",
    occurredAtUtc: "2026-12-13T16:05:00Z",
  },
  {
    id: "aud-1021",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Aakil MPM",
    actorRole: "Admin",
    action: "Cancelled",
    entityType: "Appointment",
    entityId: "apt-7782",
    summary:
      "Cancelled appointment #apt-7782 for Nimal Perera within notice window.",
    occurredAtUtc: "2026-12-13T13:30:00Z",
  },
  {
    id: "aud-1020",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Created",
    entityType: "BusinessHoliday",
    entityId: "hol-2026-12-25",
    summary: "Added full-day holiday closure on 2026-12-25 (Christmas Day).",
    occurredAtUtc: "2026-12-12T10:15:00Z",
  },
  {
    id: "aud-1019",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Updated",
    entityType: "BusinessOperatingHours",
    entityId: "hrs-monday",
    summary:
      "Updated Monday operating hours to 09:00–12:00 and 14:00–18:00 (Asia/Colombo).",
    occurredAtUtc: "2026-12-12T08:45:00Z",
  },
  {
    id: "aud-1018",
    actorUserId: "usr-admin-02",
    actorDisplayName: "Gonamadawaththa PM",
    actorRole: "Admin",
    action: "Created",
    entityType: "Service",
    entityId: "srv-2045",
    summary:
      "Created active service 'Extended Diagnostic Consultation' (60 min, LKR 4,500.00).",
    occurredAtUtc: "2026-12-11T15:20:00Z",
  },
  {
    id: "aud-1017",
    actorUserId: "usr-admin-02",
    actorDisplayName: "Gonamadawaththa PM",
    actorRole: "Admin",
    action: "Updated",
    entityType: "StaffMember",
    entityId: "stf-1102",
    summary:
      "Assigned 'Extended Diagnostic Consultation' eligibility to staff profile Maya Lin.",
    occurredAtUtc: "2026-12-11T15:12:00Z",
  },
  {
    id: "aud-1016",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Munasingha LALK",
    actorRole: "Admin",
    action: "Created",
    entityType: "Payment",
    entityId: "pay-4410",
    summary:
      "Recorded manual cash deposit of LKR 2,500.00 for appointment #apt-7760.",
    occurredAtUtc: "2026-12-11T11:04:00Z",
  },
  {
    id: "aud-1015",
    actorUserId: null,
    actorDisplayName: "Public Guest Booking",
    actorRole: "System",
    action: "Created",
    entityType: "Appointment",
    entityId: "apt-7760",
    summary:
      "Created multi-service guest booking #apt-7760 (2 sequential services, LKR 6,000.00).",
    occurredAtUtc: "2026-12-11T10:50:00Z",
  },
  {
    id: "aud-1014",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Mohamed H",
    actorRole: "Owner",
    action: "Updated",
    entityType: "BusinessMembership",
    entityId: "mem-8821",
    summary: "Promoted membership role for Munasingha LALK from Staff to Admin.",
    occurredAtUtc: "2026-12-10T17:40:00Z",
  },
  {
    id: "aud-1013",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Mohamed H",
    actorRole: "Owner",
    action: "Updated",
    entityType: "Business",
    entityId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
    summary: "Updated business profile display name to \"Aakil's Studio\".",
    occurredAtUtc: "2026-12-10T09:15:00Z",
  },
  {
    id: "aud-1012",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Munasingha LALK",
    actorRole: "Admin",
    action: "Refunded",
    entityType: "Refund",
    entityId: "ref-9790",
    summary:
      "Completed full refund of LKR 3,500.00 for cancelled appointment #apt-7712.",
    occurredAtUtc: "2026-12-09T14:22:00Z",
  },
  {
    id: "aud-1011",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Aakil MPM",
    actorRole: "Admin",
    action: "Cancelled",
    entityType: "Appointment",
    entityId: "apt-7712",
    summary:
      "Cancelled appointment #apt-7712 at customer request before service start.",
    occurredAtUtc: "2026-12-09T14:15:00Z",
  },
  {
    id: "aud-1010",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Updated",
    entityType: "BusinessSetting",
    entityId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
    summary: "Enabled reminder emails with a 12-hour pre-appointment lead window.",
    occurredAtUtc: "2026-12-08T12:00:00Z",
  },
  {
    id: "aud-1009",
    actorUserId: "usr-admin-02",
    actorDisplayName: "Gonamadawaththa PM",
    actorRole: "Admin",
    action: "Updated",
    entityType: "Service",
    entityId: "srv-2010",
    summary:
      "Updated service 'Initial Consultation' price to LKR 3,500.00 (existing bookings preserved).",
    occurredAtUtc: "2026-12-08T09:30:00Z",
  },
  {
    id: "aud-1008",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Mohamed H",
    actorRole: "Owner",
    action: "Invited",
    entityType: "BusinessMembership",
    entityId: "inv-2995",
    summary: "Invited dr.ruwan@example.com to join workspace with Staff role.",
    occurredAtUtc: "2026-12-07T16:45:00Z",
  },
  {
    id: "aud-1007",
    actorUserId: "usr-admin-02",
    actorDisplayName: "Gonamadawaththa PM",
    actorRole: "Admin",
    action: "Created",
    entityType: "StaffMember",
    entityId: "stf-1104",
    summary: "Created login-optional staff profile for Dr. Ruwan Silva.",
    occurredAtUtc: "2026-12-07T16:40:00Z",
  },
  {
    id: "aud-1006",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Aakil MPM",
    actorRole: "Admin",
    action: "Updated",
    entityType: "Appointment",
    entityId: "apt-7698",
    summary:
      "Rescheduled appointment #apt-7698 to 2026-12-10 10:30 (Asia/Colombo).",
    occurredAtUtc: "2026-12-06T11:10:00Z",
  },
  {
    id: "aud-1005",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Munasingha LALK",
    actorRole: "Admin",
    action: "Created",
    entityType: "Payment",
    entityId: "pay-4388",
    summary: "Recorded settled balance payment of LKR 3,500.00 for #apt-7698.",
    occurredAtUtc: "2026-12-06T10:55:00Z",
  },
  {
    id: "aud-1004",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Created",
    entityType: "BusinessHoliday",
    entityId: "hol-2026-12-31",
    summary: "Added full-day holiday closure on 2026-12-31 (New Year's Eve).",
    occurredAtUtc: "2026-12-05T15:05:00Z",
  },
  {
    id: "aud-1003",
    actorUserId: "usr-admin-01",
    actorDisplayName: "Aakil MPM",
    actorRole: "Admin",
    action: "Cancelled",
    entityType: "Appointment",
    entityId: "apt-7650",
    summary: "Cancelled unpaid draft booking #apt-7650 after customer call.",
    occurredAtUtc: "2026-12-04T13:20:00Z",
  },
  {
    id: "aud-1002",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Mohamed H",
    actorRole: "Owner",
    action: "Created",
    entityType: "Business",
    entityId: "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
    summary: "Created business workspace \"Aakil's Studio\" (Asia/Colombo, LKR).",
    occurredAtUtc: "2026-12-01T08:00:00Z",
  },
  {
    id: "aud-1001",
    actorUserId: "usr-owner-01",
    actorDisplayName: "Dissanayaka DMDS",
    actorRole: "Owner",
    action: "Created",
    entityType: "BusinessOperatingHours",
    entityId: "hrs-default-week",
    summary: "Initialized weekly operating hours schedule (Monday–Saturday).",
    occurredAtUtc: "2026-12-01T08:10:00Z",
  },
]

/** Sample weekly operating hours (`D3` split-shift Monday + standard weekday hours). */
export const mockOperatingHoursDays: readonly DayOperatingHours[] = [
  {
    dayOfWeek: "monday",
    periods: [
      { id: "mon-1", startTime: "09:00", endTime: "12:00" },
      { id: "mon-2", startTime: "14:00", endTime: "18:00" },
    ],
  },
  {
    dayOfWeek: "tuesday",
    periods: [{ id: "tue-1", startTime: "09:00", endTime: "18:00" }],
  },
  {
    dayOfWeek: "wednesday",
    periods: [{ id: "wed-1", startTime: "09:00", endTime: "18:00" }],
  },
  {
    dayOfWeek: "thursday",
    periods: [{ id: "thu-1", startTime: "09:00", endTime: "18:00" }],
  },
  {
    dayOfWeek: "friday",
    periods: [{ id: "fri-1", startTime: "09:00", endTime: "18:00" }],
  },
  {
    dayOfWeek: "saturday",
    periods: [{ id: "sat-1", startTime: "09:00", endTime: "13:00" }],
  },
  {
    dayOfWeek: "sunday",
    periods: [],
  },
]

export const mockDefaultOperatingHoursDays: readonly DayOperatingHours[] = [
  {
    dayOfWeek: "monday",
    periods: [{ id: "def-mon-1", startTime: "09:00", endTime: "17:00" }],
  },
  {
    dayOfWeek: "tuesday",
    periods: [{ id: "def-tue-1", startTime: "09:00", endTime: "17:00" }],
  },
  {
    dayOfWeek: "wednesday",
    periods: [{ id: "def-wed-1", startTime: "09:00", endTime: "17:00" }],
  },
  {
    dayOfWeek: "thursday",
    periods: [{ id: "def-thu-1", startTime: "09:00", endTime: "17:00" }],
  },
  {
    dayOfWeek: "friday",
    periods: [{ id: "def-fri-1", startTime: "09:00", endTime: "17:00" }],
  },
  {
    dayOfWeek: "saturday",
    periods: [],
  },
  {
    dayOfWeek: "sunday",
    periods: [],
  },
]

/** Sample full-day business holidays (`D3` / `M5-F05`). */
export const mockBusinessHolidays: readonly BusinessHolidayItem[] = [
  {
    id: "hol-2026-11-24",
    date: "2026-11-24",
    name: "Il Full Moon Poya Day",
  },
  {
    id: "hol-2026-12-25",
    date: "2026-12-25",
    name: "Christmas Day",
  },
  {
    id: "hol-2027-01-14",
    date: "2027-01-14",
    name: "Thai Pongal",
  },
]
