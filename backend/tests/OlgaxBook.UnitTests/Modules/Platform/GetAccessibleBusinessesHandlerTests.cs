using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class GetAccessibleBusinessesHandlerTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "owner@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeAccessibleBusinessesReader(IReadOnlyList<BusinessResponse> results)
        : IAccessibleBusinessesReader
    {
        public Guid? CapturedUserId { get; private set; }

        public Task<IReadOnlyList<BusinessResponse>> GetAccessibleByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            CapturedUserId = userId;
            return Task.FromResult(results);
        }
    }

    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_ThrowsUnauthorized()
    {
        var handler = new GetAccessibleBusinessesHandler(
            new FakeCurrentUser(null, isAuthenticated: false),
            new FakeAccessibleBusinessesReader([]));

        await Assert.ThrowsAsync<UnauthorizedAppException>(() => handler.HandleAsync());
    }

    [Fact]
    public async Task HandleAsync_WhenAuthenticated_ForwardsCurrentUserIdAndReturnsBusinesses()
    {
        var userId = Guid.NewGuid();
        var expected = new List<BusinessResponse>
        {
            new(
                Guid.NewGuid(),
                "Alpha Clinic",
                "alpha-clinic",
                "Asia/Colombo",
                "LKR",
                IsActive: true,
                BusinessRole.Owner,
                DateTimeOffset.UtcNow)
        };
        var reader = new FakeAccessibleBusinessesReader(expected);
        var handler = new GetAccessibleBusinessesHandler(new FakeCurrentUser(userId), reader);

        var actual = await handler.HandleAsync();

        Assert.Equal(userId, reader.CapturedUserId);
        Assert.Same(expected, actual);
    }
}
