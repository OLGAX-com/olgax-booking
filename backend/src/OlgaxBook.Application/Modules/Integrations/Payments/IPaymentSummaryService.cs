namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Derives the authoritative appointment-level aggregate payment summary (<c>M4-F04</c> / <c>T-M4F04-3</c>,
/// <c>D4</c>, <c>D6</c>, <c>D9</c>, <c>Q16</c>) for Module 4 endpoints and Module 2 Appointment Detail.
/// </summary>
public interface IPaymentSummaryService
{
    /// <summary>
    /// Authorizes the current caller (<c>Owner</c>/<c>Admin</c> full workspace; <c>Staff</c> assigned appointments only per <c>D2</c>)
    /// and returns the derived two-tier payment summary for <paramref name="appointmentId"/>.
    /// </summary>
    Task<AppointmentPaymentSummaryResponse> GetAuthorizedSummaryAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes the derived two-tier payment summary for <paramref name="appointmentId"/> within <paramref name="businessId"/>
    /// for internal cross-module callers that have already authorized access to the appointment.
    /// </summary>
    Task<AppointmentPaymentSummaryResponse> GetSummaryAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);
}
