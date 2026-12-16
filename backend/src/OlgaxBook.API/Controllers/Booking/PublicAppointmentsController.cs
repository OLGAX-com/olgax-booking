using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.API.Controllers.Booking;

/// <summary>
/// Request payload for creating a public guest booking (<c>M2-F03</c> / <c>OLGAXBOOK-36</c>).
/// Server ignores client-submitted pricing/status and enforces <see cref="BookingSource.PublicBooking"/> (<c>Q17</c>).
/// </summary>
public sealed record CreatePublicAppointmentRequest(
    DateTimeOffset StartsAtUtc,
    IReadOnlyList<BookingServiceRequestItem> Services,
    BookingCustomerInput Customer,
    string? CustomerNotes = null);

/// <summary>
/// Public-safe customer projection returned after public booking (<c>D7</c>).
/// Intentionally omits internal customer IDs and stored phone numbers to prevent email-probing leaks.
/// </summary>
public sealed record PublicBookedCustomerDto(
    string FullName,
    string Email);

/// <summary>
/// Public-safe booking confirmation response (<c>201 Created</c>).
/// </summary>
public sealed record PublicAppointmentConfirmationResponse(
    Guid AppointmentId,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string BusinessTimeZoneId,
    AppointmentStatus Status,
    MoneyResponse TotalAmount,
    IReadOnlyList<BookedServiceSegmentDto> Services,
    PublicBookedCustomerDto Customer,
    string? CustomerNotes);

[ApiController]
[Route("api/v1/public/businesses/{businessId:guid}/appointments")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicAppointmentsController : ControllerBase
{
    private readonly ICreateAppointmentHandler _createAppointmentHandler;

    public PublicAppointmentsController(ICreateAppointmentHandler createAppointmentHandler)
    {
        _createAppointmentHandler = createAppointmentHandler;
    }

    [HttpPost]
    [ProducesResponseType(typeof(PublicAppointmentConfirmationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicAppointmentConfirmationResponse>> Create(
        Guid businessId,
        [FromBody] CreatePublicAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateAppointmentCommand(
            BusinessId: businessId,
            StartsAtUtc: request.StartsAtUtc,
            Services: request.Services,
            Customer: request.Customer,
            BookingSource: BookingSource.PublicBooking,
            CustomerNotes: request.CustomerNotes);

        var confirmation = await _createAppointmentHandler.HandleAsync(command, cancellationToken);

        // Return the caller's trimmed display name and normalized email rather than any pre-existing stored customer profile.
        var submittedName = request.Customer?.FullName?.Trim();
        var publicCustomer = new PublicBookedCustomerDto(
            FullName: !string.IsNullOrEmpty(submittedName) ? submittedName : confirmation.Customer.FullName,
            Email: confirmation.Customer.Email ?? request.Customer?.Email?.Trim().ToLowerInvariant() ?? string.Empty);

        var response = new PublicAppointmentConfirmationResponse(
            AppointmentId: confirmation.AppointmentId,
            StartsAtUtc: confirmation.StartsAtUtc,
            EndsAtUtc: confirmation.EndsAtUtc,
            BusinessTimeZoneId: confirmation.BusinessTimeZoneId,
            Status: confirmation.Status,
            TotalAmount: confirmation.TotalAmount,
            Services: confirmation.Services,
            Customer: publicCustomer,
            CustomerNotes: confirmation.CustomerNotes);

        return StatusCode(StatusCodes.Status201Created, response);
    }
}
