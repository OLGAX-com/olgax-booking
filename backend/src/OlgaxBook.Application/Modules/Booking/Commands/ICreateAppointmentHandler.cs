namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Centralized Module 2 use-case handler for creating appointments across public and internal booking paths (<c>D5</c>).
/// </summary>
public interface ICreateAppointmentHandler
{
    Task<BookingConfirmationResponse> HandleAsync(
        CreateAppointmentCommand command,
        CancellationToken cancellationToken = default);
}
