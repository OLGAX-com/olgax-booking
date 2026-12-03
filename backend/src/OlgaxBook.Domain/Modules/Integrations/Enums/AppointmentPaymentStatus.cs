namespace OlgaxBook.Domain.Modules.Integrations.Enums;

/// <summary>
/// Derived appointment-level aggregate payment status (D4, Q16). Not persisted in the database.
/// </summary>
public enum AppointmentPaymentStatus
{
    Unpaid,
    Pending,
    Failed,
    PartiallyPaid,
    Paid,
    PartiallyRefunded,
    Refunded
}

