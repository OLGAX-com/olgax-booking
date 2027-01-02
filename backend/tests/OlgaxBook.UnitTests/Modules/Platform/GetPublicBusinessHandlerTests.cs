using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Businesses;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class GetPublicBusinessHandlerTests
{
    [Fact]
    public async Task GetBySlugAsync_NormalizesSlug_AndReturnsSummary()
    {
        var expected = new PublicBusinessSummaryResponse(
            Guid.NewGuid(),
            "Bloom Studio",
            "bloom-studio",
            "Asia/Colombo",
            "LKR",
            true);

        string? capturedSlug = null;
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader(
            bySlug: slug =>
            {
                capturedSlug = slug;
                return expected;
            }));

        var result = await handler.GetBySlugAsync("  Bloom-Studio  ");

        Assert.Equal("bloom-studio", capturedSlug);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetBySlugAsync_BlankSlug_ThrowsNotFoundWithoutCallingReader(string slug)
    {
        var called = false;
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader(
            bySlug: _ =>
            {
                called = true;
                return null;
            }));

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => handler.GetBySlugAsync(slug));

        Assert.False(called);
        Assert.Equal(GetPublicBusinessHandler.BusinessNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task GetBySlugAsync_OverlongSlug_ThrowsNotFoundWithoutCallingReader()
    {
        var called = false;
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader(
            bySlug: _ =>
            {
                called = true;
                return null;
            }));

        var overlong = new string('a', BusinessValidation.MaxSlugLength + 1);
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => handler.GetBySlugAsync(overlong));

        Assert.False(called);
        Assert.Equal(GetPublicBusinessHandler.BusinessNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task GetBySlugAsync_MissingBusiness_ThrowsNotFound()
    {
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader());

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => handler.GetBySlugAsync("unknown-studio"));

        Assert.Equal(GetPublicBusinessHandler.BusinessNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task GetByIdAsync_EmptyGuid_ThrowsNotFoundWithoutCallingReader()
    {
        var called = false;
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader(
            byId: _ =>
            {
                called = true;
                return null;
            }));

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => handler.GetByIdAsync(Guid.Empty));

        Assert.False(called);
        Assert.Equal(GetPublicBusinessHandler.BusinessNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task GetByIdAsync_MissingBusiness_ThrowsNotFound()
    {
        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader());

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => handler.GetByIdAsync(Guid.NewGuid()));

        Assert.Equal(GetPublicBusinessHandler.BusinessNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingBusiness_ReturnsSummary()
    {
        var expected = new PublicBusinessSummaryResponse(
            Guid.NewGuid(),
            "Colombo Spa",
            "colombo-spa",
            "Asia/Colombo",
            "LKR",
            false);

        var handler = new GetPublicBusinessHandler(new StubPublicBusinessReader(
            byId: id => id == expected.Id ? expected : null));

        var result = await handler.GetByIdAsync(expected.Id);

        Assert.Equal(expected, result);
    }

    private sealed class StubPublicBusinessReader(
        Func<Guid, PublicBusinessSummaryResponse?>? byId = null,
        Func<string, PublicBusinessSummaryResponse?>? bySlug = null) : IPublicBusinessReader
    {
        public Task<PublicBusinessSummaryResponse?> GetByIdAsync(
            Guid businessId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(byId?.Invoke(businessId));

        public Task<PublicBusinessSummaryResponse?> GetBySlugAsync(
            string normalizedSlug,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(bySlug?.Invoke(normalizedSlug));
    }
}
