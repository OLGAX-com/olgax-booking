using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;

/// <summary>
/// Validates UTC exception time ranges, normalizes timestamps to UTC, enforces
/// <c>Staff</c> view-own scoping (<c>D2</c>), and manages availability overrides (<c>M3-F06</c>).
/// </summary>
public sealed class StaffExceptionService : IStaffExceptionService
{
    public const int MaxReasonLength = 500;

    private const string StaffNotFoundMessage = "Staff member was not found.";
    private const string StaffNotFoundCode = "STAFF_MEMBER_NOT_FOUND";
    private const string ExceptionNotFoundMessage = "Availability exception was not found.";
    private const string ExceptionNotFoundCode = "STAFF_EXCEPTION_NOT_FOUND";

    private readonly IStaffExceptionStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;

    public StaffExceptionService(
        IStaffExceptionStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<StaffExceptionResponse>> ListAsync(
        Guid businessId,
        Guid staffMemberId,
        ListStaffExceptionsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        var ownership = await _store.GetOwnershipInfoAsync(
            businessId,
            staffMemberId,
            cancellationToken);

        if (ownership is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        if (membership.Role == BusinessRole.Staff)
        {
            var currentUserId = _currentUser.UserId ?? membership.UserId;
            if (!ownership.LinkedUserId.HasValue || ownership.LinkedUserId.Value != currentUserId)
            {
                throw new ForbiddenException("Staff members can only view their own availability exceptions.");
            }
        }

        if (query.From.HasValue && query.To.HasValue && query.From.Value > query.To.Value)
        {
            throw AppValidationException.ForField("from", "From timestamp cannot be after To timestamp.");
        }

        return await _store.ListAsync(
            businessId,
            staffMemberId,
            query.From?.ToUniversalTime(),
            query.To?.ToUniversalTime(),
            cancellationToken);
    }

    public async Task<StaffExceptionResponse> CreateAsync(
        Guid businessId,
        Guid staffMemberId,
        CreateStaffExceptionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();

        if (request.StartAt == default)
        {
            errors.Add("startAt", "Start timestamp is required.");
        }

        if (request.EndAt == default)
        {
            errors.Add("endAt", "End timestamp is required.");
        }

        if (request.StartAt != default && request.EndAt != default && request.EndAt <= request.StartAt)
        {
            errors.Add("endAt", "End timestamp must be later than start timestamp.");
        }

        if (!Enum.IsDefined(request.ExceptionType))
        {
            errors.Add("exceptionType", "Exception type must be blocked or extraAvailability.");
        }

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        if (normalizedReason is not null && normalizedReason.Length > MaxReasonLength)
        {
            errors.Add("reason", $"Reason must not exceed {MaxReasonLength} characters.");
        }

        errors.ThrowIfHasErrors();

        var created = await _store.CreateAsync(
            businessId,
            staffMemberId,
            request.StartAt.ToUniversalTime(),
            request.EndAt.ToUniversalTime(),
            request.ExceptionType,
            normalizedReason,
            cancellationToken);

        if (created is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return created;
    }

    public async Task DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid exceptionId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await _store.DeleteAsync(
            businessId,
            staffMemberId,
            exceptionId,
            cancellationToken);

        if (!deleted)
        {
            throw new NotFoundException(ExceptionNotFoundMessage, ExceptionNotFoundCode);
        }
    }
}
