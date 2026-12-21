namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Read-only persistence store for loading appointment payment and refund ledgers (<c>M4-F04</c> / <c>T-M4F04-3</c>).
/// </summary>
public interface IPaymentSummaryStore
{
    Task<AppointmentPaymentSummaryData?> GetAppointmentPaymentDataAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
