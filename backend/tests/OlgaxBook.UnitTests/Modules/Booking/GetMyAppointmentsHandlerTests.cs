using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Queries;

namespace OlgaxBook.UnitTests.Modules.Booking;

public sealed class GetMyAppointmentsHandlerTests
{
    [Fact]
    public async Task HandleAsync_UnauthenticatedUser_ThrowsUnauthorizedAccessException()
    {
        var handler = new GetMyAppointmentsHandler(
            new FakeCurrentUser(false, null, null),
            new FakeMyAppointmentsQueryStore());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new ListMyAppointmentsQuery()));
    }

    [Theory]
    [InlineData(null, MyAppointmentsScope.All)]
    [InlineData("", MyAppointmentsScope.All)]
    [InlineData("all", MyAppointmentsScope.All)]
    [InlineData("  UPCOMING ", MyAppointmentsScope.Upcoming)]
    [InlineData("past", MyAppointmentsScope.Past)]
    public async Task HandleAsync_ParsesScopeCorrectly(string? rawScope, MyAppointmentsScope expectedScope)
    {
        var userId = Guid.NewGuid();
        var store = new FakeMyAppointmentsQueryStore();
        var handler = new GetMyAppointmentsHandler(
            new FakeCurrentUser(true, userId, "customer@olgax.test"),
            store);

        await handler.HandleAsync(new ListMyAppointmentsQuery(rawScope));

        Assert.Equal(userId, store.CapturedUserId);
        Assert.Equal(expectedScope, store.CapturedScope);
    }

    [Fact]
    public async Task HandleAsync_InvalidScope_ThrowsValidationException()
    {
        var handler = new GetMyAppointmentsHandler(
            new FakeCurrentUser(true, Guid.NewGuid(), "customer@olgax.test"),
            new FakeMyAppointmentsQueryStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new ListMyAppointmentsQuery("invalid")));

        Assert.Contains("scope", ex.Errors.Keys);
    }

    [Theory]
    [InlineData(0, 0, 1, GetMyAppointmentsHandler.DefaultPageSize)]
    [InlineData(-5, 200, 1, GetMyAppointmentsHandler.MaxPageSize)]
    [InlineData(3, 25, 3, 25)]
    public async Task HandleAsync_ClampsPaginationSafely(
        int inputPage,
        int inputPageSize,
        int expectedPage,
        int expectedPageSize)
    {
        var store = new FakeMyAppointmentsQueryStore();
        var handler = new GetMyAppointmentsHandler(
            new FakeCurrentUser(true, Guid.NewGuid(), "customer@olgax.test"),
            store);

        await handler.HandleAsync(new ListMyAppointmentsQuery("all", inputPage, inputPageSize));

        Assert.Equal(expectedPage, store.CapturedPage);
        Assert.Equal(expectedPageSize, store.CapturedPageSize);
    }

    private sealed class FakeCurrentUser(bool isAuthenticated, Guid? userId, string? email) : ICurrentUser
    {
        public Guid? UserId => userId;
        public string? Email => email;
        public bool IsAuthenticated => isAuthenticated;
    }

    private sealed class FakeMyAppointmentsQueryStore : IMyAppointmentsQueryStore
    {
        public Guid CapturedUserId { get; private set; }
        public MyAppointmentsScope CapturedScope { get; private set; }
        public int CapturedPage { get; private set; }
        public int CapturedPageSize { get; private set; }

        public Task<PagedResponse<MyAppointmentItemResponse>> ListForUserAsync(
            Guid userId,
            MyAppointmentsScope scope,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            CapturedUserId = userId;
            CapturedScope = scope;
            CapturedPage = page;
            CapturedPageSize = pageSize;
            return Task.FromResult(PagedResponse<MyAppointmentItemResponse>.Empty(page, pageSize));
        }
    }
}
