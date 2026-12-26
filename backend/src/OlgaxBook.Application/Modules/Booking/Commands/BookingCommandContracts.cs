using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Ordered service selection item in a booking command (<c>M2-F03</c> / <c>M2-F04</c>).
/// </summary>
public sealed record BookingServiceRequestItem(
    Guid ServiceId,
    Guid? StaffMemberId = null);

/// <summary>
/// Guest or customer details supplied when creating an appointment (<c>D7</c>).
/// </summary>
public sealed record BookingCustomerInput(
    string FullName,
    string? Email,
    string? Phone = null);

/// <summary>
/// Centralized application command for creating a sequential multi-service appointment (<c>D5</c>, <c>Q4</c>, <c>Q6</c>, <c>Q17</c>).
/// </summary>
public sealed record CreateAppointmentCommand(
    Guid BusinessId,
    DateTimeOffset StartsAtUtc,
    IReadOnlyList<BookingServiceRequestItem> Services,
    BookingCustomerInput? Customer,
    BookingSource BookingSource,
    string? CustomerNotes = null,
    Guid? CustomerId = null);

/// <summary>
/// Persisted service snapshot segment returned in a booking confirmation (<c>Q4</c>, <c>Q6</c>, <c>D6</c>).
/// </summary>
public sealed record BookedServiceSegmentDto(
    Guid ServiceId,
    int SequenceOrder,
    string ServiceName,
    int DurationMinutes,
    MoneyResponse UnitPrice,
    Guid StaffMemberId,
    string StaffName,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc);

/// <summary>
/// Resolved business customer summary returned in a booking confirmation (<c>D7</c>).
/// </summary>
public sealed record BookedCustomerSummaryDto(
    Guid Id,
    string FullName,
    string? Email,
    string? Phone);

/// <summary>
/// Confirmation response returned after creating an appointment (<c>201 Created</c>).
/// </summary>
public sealed record BookingConfirmationResponse(
    Guid AppointmentId,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string BusinessTimeZoneId,
    AppointmentStatus Status,
    BookingSource BookingSource,
    MoneyResponse TotalAmount,
    IReadOnlyList<BookedServiceSegmentDto> Services,
    BookedCustomerSummaryDto Customer,
    string? CustomerNotes);
