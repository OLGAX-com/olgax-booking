using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class CreateBusinessHandlerTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "owner@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeBusinessCreationStore : IBusinessCreationStore
    {
        public Guid? CapturedOwnerUserId { get; private set; }
        public string? CapturedName { get; private set; }
        public string? CapturedSlug { get; private set; }
        public string? CapturedTimeZone { get; private set; }
        public string? CapturedCurrency { get; private set; }

        public Task<BusinessResponse> CreateAsync(
            Guid ownerUserId,
            string name,
            string normalizedSlug,
            string timeZone,
            string normalizedCurrency,
            CancellationToken cancellationToken = default)
        {
            CapturedOwnerUserId = ownerUserId;
            CapturedName = name;
            CapturedSlug = normalizedSlug;
            CapturedTimeZone = timeZone;
            CapturedCurrency = normalizedCurrency;

            return Task.FromResult(new BusinessResponse(
                Guid.NewGuid(),
                name,
                normalizedSlug,
                timeZone,
                normalizedCurrency,
                IsActive: true,
                BusinessRole.Owner,
                DateTimeOffset.UtcNow));
        }
    }

    [Fact]
    public async Task HandleAsync_WithValidRequest_NormalizesFieldsPassesCurrentUserIdAndReturnsOwnerRole()
    {
        var userId = Guid.NewGuid();
        var store = new FakeBusinessCreationStore();
        var handler = new CreateBusinessHandler(new FakeCurrentUser(userId), store);

        var response = await handler.HandleAsync(new CreateBusinessRequest(
            Name: "  Aakil Physics Academy  ",
            Slug: "  Aakil-Physics-Academy ",
            TimeZone: " Asia/Colombo ",
            Currency: " lkr "));

        Assert.Equal(userId, store.CapturedOwnerUserId);
        Assert.Equal("Aakil Physics Academy", store.CapturedName);
        Assert.Equal("aakil-physics-academy", store.CapturedSlug);
        Assert.Equal("Asia/Colombo", store.CapturedTimeZone);
        Assert.Equal("LKR", store.CapturedCurrency);

        Assert.Equal("Aakil Physics Academy", response.Name);
        Assert.Equal("aakil-physics-academy", response.Slug);
        Assert.Equal("Asia/Colombo", response.TimeZone);
        Assert.Equal("LKR", response.Currency);
        Assert.True(response.IsActive);
        Assert.Equal(BusinessRole.Owner, response.Role);
    }

    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_ThrowsUnauthorized()
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(null, isAuthenticated: false),
            new FakeBusinessCreationStore());

        await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Aakil Physics Academy",
                "aakil-physics-academy",
                "Asia/Colombo",
                "LKR")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_WithMissingName_ThrowsValidationException(string name)
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                name,
                "aakil-physics-academy",
                "Asia/Colombo",
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task HandleAsync_WithTooLongName_ThrowsValidationException()
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                new string('A', CreateBusinessHandler.MaxNameLength + 1),
                "aakil-physics-academy",
                "Asia/Colombo",
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-leading-hyphen")]
    [InlineData("trailing-hyphen-")]
    [InlineData("double--hyphen")]
    [InlineData("has_underscore")]
    [InlineData("has space")]
    [InlineData("has/slash")]
    public async Task HandleAsync_WithInvalidSlugFormat_ThrowsValidationException(string slug)
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Test Business",
                slug,
                "Asia/Colombo",
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("slug"));
    }

    [Fact]
    public async Task HandleAsync_WithTooLongSlug_ThrowsValidationException()
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Test Business",
                new string('a', CreateBusinessHandler.MaxSlugLength + 1),
                "Asia/Colombo",
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("slug"));
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("api")]
    [InlineData("auth")]
    [InlineData("login")]
    [InlineData("register")]
    [InlineData("settings")]
    [InlineData("public")]
    [InlineData("health")]
    [InlineData("book")]
    [InlineData("app")]
    public async Task HandleAsync_WithReservedSlug_ThrowsValidationException(string reservedSlug)
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Test Business",
                reservedSlug,
                "Asia/Colombo",
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("slug"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Mars/Olympus")]
    [InlineData("Sri Lanka Standard Time")]
    [InlineData("+05:30")]
    public async Task HandleAsync_WithInvalidIanaTimeZone_ThrowsValidationException(string timeZone)
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Test Business",
                "test-business",
                timeZone,
                "LKR")));

        Assert.True(ex.Errors.ContainsKey("timeZone"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("LK")]
    [InlineData("USD")]
    public async Task HandleAsync_WithInvalidOrUnsupportedCurrency_ThrowsValidationException(string currency)
    {
        var handler = new CreateBusinessHandler(
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeBusinessCreationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new CreateBusinessRequest(
                "Test Business",
                "test-business",
                "Asia/Colombo",
                currency)));

        Assert.True(ex.Errors.ContainsKey("currency"));
    }
}
