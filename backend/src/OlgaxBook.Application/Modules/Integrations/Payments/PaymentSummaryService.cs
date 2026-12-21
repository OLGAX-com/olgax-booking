using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Implements <see cref="IPaymentSummaryService"/> (<c>M4-F04</c> / <c>T-M4F04-3</c>),
/// enforcing <c>D2</c> role permissions (<c>Owner</c>/<c>Admin</c> full vs <c>Staff</c> assigned appointments),
/// <c>D8</c> tenant isolation (<c>404</c> on missing or cross-business appointment), and <c>Q16</c> aggregate derivation.
/// </summary>
public sealed class PaymentSummaryService : IPaymentSummaryService
{
    private const string AppointmentNotFoundMessage = "Appointment was not found.";
    private const string AppointmentNotFoundCode = "APPOINTMENT_NOT_FOUND";
    private const string UnassignedStaffForbiddenMessage =
        "Staff members may only view payment summaries for their assigned appointments.";

    private readonly IPaymentSummaryStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;

    public PaymentSummaryService(
        IPaymentSummaryStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
    }

    public async Task<AppointmentPaymentSummaryResponse> GetAuthorizedSummaryAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsAccess,
            cancellationToken);

        var data = await LoadRequiredAppointmentDataAsync(businessId, appointmentId, cancellationToken);

        if (membership.Role == BusinessRole.Staff)
        {
            var currentUserId = _currentUser.UserId ?? membership.UserId;
            var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                businessId,
                currentUserId,
                cancellationToken);

            if (!linkedStaffId.HasValue || !data.AssignedStaffMemberIds.Contains(linkedStaffId.Value))
            {
                throw new ForbiddenException(UnassignedStaffForbiddenMessage);
            }
        }

        return AppointmentPaymentSummaryCalculator.Calculate(data);
    }

    public async Task<AppointmentPaymentSummaryResponse> GetSummaryAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var data = await LoadRequiredAppointmentDataAsync(businessId, appointmentId, cancellationToken);
        return AppointmentPaymentSummaryCalculator.Calculate(data);
    }

    private async Task<AppointmentPaymentSummaryData> LoadRequiredAppointmentDataAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var data = await _store.GetAppointmentPaymentDataAsync(
            businessId,
            appointmentId,
            cancellationToken);

        if (data is null)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        return data;
    }
}
