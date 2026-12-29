using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.UnitTests.Modules.Booking;

public sealed class AppointmentStatusTransitionsTests
{
    [Theory]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Confirmed, true)]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.NoShow, true)]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.NoShow, true)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Cancelled, true)]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Pending, false)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Pending, false)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Pending, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Pending, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Pending, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Confirmed, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Cancelled, false)]
    public void CanTransition_EnforcesD4LifecycleMatrix(
        AppointmentStatus from,
        AppointmentStatus to,
        bool expected)
    {
        var actual = AppointmentStatusTransitions.CanTransition(from, to);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending, true)]
    [InlineData(AppointmentStatus.Confirmed, true)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.NoShow, false)]
    public void CanReassignStaff_AllowsOnlyActiveStatuses(
        AppointmentStatus status,
        bool expected)
    {
        Assert.Equal(expected, AppointmentStatusTransitions.CanReassignStaff(status));
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending, true)]
    [InlineData(AppointmentStatus.Confirmed, true)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.NoShow, false)]
    public void CanReschedule_AllowsOnlyActiveStatuses(
        AppointmentStatus status,
        bool expected)
    {
        Assert.Equal(expected, AppointmentStatusTransitions.CanReschedule(status));
    }
}
