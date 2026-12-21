namespace OlgaxBook.Application.Common.Events;

/// <summary>
/// Published by Module 2 after committing a new appointment (<c>M2-F03</c> / <c>M2-F04</c>),
/// consumed by Module 4 to dispatch confirmation notifications (<c>M4-F01</c>).
/// </summary>
public sealed record AppointmentCreatedEvent(
    Guid BusinessId,
    Guid AppointmentId,
    DateTimeOffset OccurredAtUtc) : IApplicationEvent;

/// <summary>
/// Published by Module 2 after committing an appointment reschedule (<c>M2-F08</c>).
/// </summary>
public sealed record AppointmentRescheduledEvent(
    Guid BusinessId,
    Guid AppointmentId,
    DateTimeOffset PreviousStartAtUtc,
    DateTimeOffset NewStartAtUtc,
    DateTimeOffset OccurredAtUtc) : IApplicationEvent;

/// <summary>
/// Published by Module 2 after committing an appointment cancellation (<c>M2-F09</c>).
/// </summary>
public sealed record AppointmentCancelledEvent(
    Guid BusinessId,
    Guid AppointmentId,
    string? CancellationReason,
    DateTimeOffset OccurredAtUtc) : IApplicationEvent;

/// <summary>
/// Published by Module 1 when a new workspace invitation is issued (<c>M1-F08</c>),
/// consumed by Module 4 to dispatch invitation emails (<c>M4-F01</c>).
/// </summary>
public sealed record BusinessInvitationCreatedEvent(
    Guid BusinessId,
    Guid InvitationId,
    string InviteeEmail,
    DateTimeOffset OccurredAtUtc,
    string? InvitationUrl = null) : IApplicationEvent;

/// <summary>
/// Cross-module security or administration audit event (<c>M5-F06</c> / <c>M1</c> / <c>M4</c>).
/// </summary>
public sealed record BusinessAuditEvent(
    Guid BusinessId,
    Guid? ActorUserId,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? MetadataJson,
    DateTimeOffset OccurredAtUtc) : IApplicationEvent;
