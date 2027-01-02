using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class BusinessCustomerServiceTests
{
    private sealed class FakeBusinessCustomerStore : IBusinessCustomerStore
    {
        public BusinessCustomerResponse? ExistingByEmail { get; set; }
        public BusinessCustomerResponse? ExistingById { get; set; }
        public bool ThrowConflictOnFirstCreate { get; set; }
        public BusinessCustomerResponse? ConcurrentWinner { get; set; }

        public int CreateCallCount { get; private set; }
        public int LinkCallCount { get; private set; }
        public Guid? CapturedUserId { get; private set; }
        public string? CapturedFullName { get; private set; }
        public string? CapturedEmail { get; private set; }
        public string? CapturedNormalizedEmail { get; private set; }
        public string? CapturedPhone { get; private set; }
        public string? CapturedNotes { get; private set; }

        public Task<PagedResponse<BusinessCustomerResponse>> ListAsync(
            Guid businessId,
            ListCustomersQuery query,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResponse<BusinessCustomerResponse>.Create([], query, 0));

        public Task<BusinessCustomerResponse?> GetByIdAsync(
            Guid businessId,
            Guid customerId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingById);

        public Task<BusinessCustomerResponse?> FindByNormalizedEmailAsync(
            Guid businessId,
            string normalizedEmail,
            CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingByEmail);

        public Task<BusinessCustomerResponse> CreateAsync(
            Guid businessId,
            string fullName,
            string? email,
            string? normalizedEmail,
            string? phone,
            string? notes,
            CancellationToken cancellationToken = default)
            => CreateAsync(businessId, fullName, email, normalizedEmail, phone, notes, userId: null, cancellationToken);

        public Task<BusinessCustomerResponse> CreateAsync(
            Guid businessId,
            string fullName,
            string? email,
            string? normalizedEmail,
            string? phone,
            string? notes,
            Guid? userId,
            CancellationToken cancellationToken = default)
        {
            CreateCallCount++;

            if (ThrowConflictOnFirstCreate)
            {
                ThrowConflictOnFirstCreate = false;
                ExistingByEmail = ConcurrentWinner;
                throw new ConflictException("Duplicate email", "CUSTOMER_EMAIL_ALREADY_EXISTS");
            }

            CapturedFullName = fullName;
            CapturedEmail = email;
            CapturedNormalizedEmail = normalizedEmail;
            CapturedPhone = phone;
            CapturedNotes = notes;
            CapturedUserId = userId;

            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new BusinessCustomerResponse(
                Guid.NewGuid(),
                businessId,
                UserId: userId,
                fullName,
                email,
                phone,
                notes,
                now,
                now));
        }

        public Task<BusinessCustomerResponse?> LinkUserIfUnlinkedAsync(
            Guid businessId,
            Guid customerId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            LinkCallCount++;
            CapturedUserId = userId;

            if (ExistingByEmail is null || ExistingByEmail.Id != customerId || ExistingByEmail.UserId is not null)
            {
                return Task.FromResult(ExistingByEmail);
            }

            ExistingByEmail = ExistingByEmail with { UserId = userId };
            return Task.FromResult<BusinessCustomerResponse?>(ExistingByEmail);
        }

        public Task<BusinessCustomerResponse?> UpdateAsync(
            Guid businessId,
            Guid customerId,
            string fullName,
            string? email,
            string? normalizedEmail,
            string? phone,
            string? notes,
            CancellationToken cancellationToken = default)
        {
            if (ExistingById is null)
            {
                return Task.FromResult<BusinessCustomerResponse?>(null);
            }

            CapturedFullName = fullName;
            CapturedEmail = email;
            CapturedNormalizedEmail = normalizedEmail;
            CapturedPhone = phone;
            CapturedNotes = notes;

            return Task.FromResult<BusinessCustomerResponse?>(ExistingById with
            {
                FullName = fullName,
                Email = email,
                Phone = phone,
                Notes = notes,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
        }
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("", null, null)]
    [InlineData("   ", null, null)]
    [InlineData("  Nimal@Example.COM ", "Nimal@Example.COM", "nimal@example.com")]
    public void NormalizeEmail_HandlesNullWhitespaceAndCasing(
        string? raw,
        string? expectedDisplay,
        string? expectedNormalized)
    {
        var (display, normalized) = BusinessCustomerService.NormalizeEmail(raw);

        Assert.Equal(expectedDisplay, display);
        Assert.Equal(expectedNormalized, normalized);
    }

    [Fact]
    public async Task CreateAsync_WithBlankOptionalFields_NormalizesToNullAndSucceeds()
    {
        var store = new FakeBusinessCustomerStore();
        var service = new BusinessCustomerService(store);

        var created = await service.CreateAsync(
            Guid.NewGuid(),
            new CreateCustomerRequest("  Walk In Guest  ", "   ", "  ", ""));

        Assert.Equal("Walk In Guest", store.CapturedFullName);
        Assert.Null(store.CapturedEmail);
        Assert.Null(store.CapturedNormalizedEmail);
        Assert.Null(store.CapturedPhone);
        Assert.Null(store.CapturedNotes);
        Assert.Null(created.Email);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidFields_ThrowsValidationException()
    {
        var service = new BusinessCustomerService(new FakeBusinessCustomerStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.CreateAsync(
                Guid.NewGuid(),
                new CreateCustomerRequest(
                    " ",
                    "not-an-email",
                    new string('1', BusinessCustomerService.MaxPhoneLength + 1),
                    new string('n', BusinessCustomerService.MaxNotesLength + 1))));

        Assert.True(ex.Errors.ContainsKey("fullName"));
        Assert.True(ex.Errors.ContainsKey("email"));
        Assert.True(ex.Errors.ContainsKey("phone"));
        Assert.True(ex.Errors.ContainsKey("notes"));
    }

    [Fact]
    public async Task ListAsync_WithUnwhitelistedSortBy_ThrowsValidationException()
    {
        var service = new BusinessCustomerService(new FakeBusinessCustomerStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.ListAsync(
                Guid.NewGuid(),
                new ListCustomersQuery { SortBy = "notes" }));

        Assert.True(ex.Errors.ContainsKey("sortBy"));
    }

    [Fact]
    public async Task GetByIdAsync_AndUpdateAsync_WhenMissing_ThrowNotFound()
    {
        var service = new BusinessCustomerService(new FakeBusinessCustomerStore { ExistingById = null });

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetByIdAsync(Guid.NewGuid(), Guid.NewGuid()));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateCustomerRequest("Name", null, null, null)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ResolveOrCreateCustomerAsync_WhenRequireEmailTrueAndMissing_ThrowsValidationException(string? email)
    {
        var service = new BusinessCustomerService(new FakeBusinessCustomerStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.ResolveOrCreateCustomerAsync(
                Guid.NewGuid(),
                "Guest User",
                email,
                "0771234567",
                requireEmail: true));

        Assert.True(ex.Errors.ContainsKey("email"));
    }

    [Fact]
    public async Task ResolveOrCreateCustomerAsync_WhenNormalizedEmailMatches_ReusesExistingWithoutOverwriting()
    {
        var businessId = Guid.NewGuid();
        var existing = new BusinessCustomerResponse(
            Guid.NewGuid(),
            businessId,
            UserId: null,
            FullName: "Original Name",
            Email: "guest@olgax.test",
            Phone: "0770000001",
            Notes: "VIP",
            DateTimeOffset.UtcNow.AddDays(-2),
            DateTimeOffset.UtcNow.AddDays(-2));

        var store = new FakeBusinessCustomerStore { ExistingByEmail = existing };
        var service = new BusinessCustomerService(store);

        var resolved = await service.ResolveOrCreateCustomerAsync(
            businessId,
            fullName: "Different Name On Repeat Booking",
            email: "  GUEST@OLGAX.TEST ",
            phone: "0779999999",
            requireEmail: true);

        Assert.Equal(existing.Id, resolved.Id);
        Assert.Equal("Original Name", resolved.FullName);
        Assert.Equal("0770000001", resolved.Phone);
        Assert.Equal(0, store.CreateCallCount);
    }

    [Fact]
    public async Task ResolveOrCreateCustomerAsync_WhenConcurrentConflictOccurs_ReturnsWinnerDeterministically()
    {
        var businessId = Guid.NewGuid();
        var winner = new BusinessCustomerResponse(
            Guid.NewGuid(),
            businessId,
            UserId: null,
            FullName: "Winner Name",
            Email: "race@olgax.test",
            Phone: null,
            Notes: null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var store = new FakeBusinessCustomerStore
        {
            ExistingByEmail = null,
            ThrowConflictOnFirstCreate = true,
            ConcurrentWinner = winner
        };
        var service = new BusinessCustomerService(store);

        var resolved = await service.ResolveOrCreateCustomerAsync(
            businessId,
            "Second Request",
            "race@olgax.test",
            null,
            requireEmail: true);

        Assert.Equal(winner.Id, resolved.Id);
        Assert.Equal("Winner Name", resolved.FullName);
        Assert.Equal(1, store.CreateCallCount);
    }

    [Fact]
    public async Task ResolveOrCreateCustomerAsync_WithLinkUserId_LinksUnlinkedExistingWithoutOverwritingProfile()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var existing = new BusinessCustomerResponse(
            Guid.NewGuid(),
            businessId,
            UserId: null,
            FullName: "Original Guest",
            Email: "customer@olgax.test",
            Phone: "0770000001",
            Notes: null,
            DateTimeOffset.UtcNow.AddDays(-5),
            DateTimeOffset.UtcNow.AddDays(-5));

        var store = new FakeBusinessCustomerStore { ExistingByEmail = existing };
        var service = new BusinessCustomerService(store);

        var resolved = await service.ResolveOrCreateCustomerAsync(
            businessId,
            fullName: "New Name",
            email: "CUSTOMER@OLGAX.TEST",
            phone: "0779999999",
            requireEmail: true,
            linkUserId: userId);

        Assert.Equal(userId, resolved.UserId);
        Assert.Equal("Original Guest", resolved.FullName);
        Assert.Equal("0770000001", resolved.Phone);
        Assert.Equal(1, store.LinkCallCount);
        Assert.Equal(0, store.CreateCallCount);
    }

    [Fact]
    public async Task ResolveOrCreateCustomerAsync_WithLinkUserId_DoesNotOverwriteAlreadyLinkedUserId()
    {
        var businessId = Guid.NewGuid();
        var existingOwnerUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var existing = new BusinessCustomerResponse(
            Guid.NewGuid(),
            businessId,
            UserId: existingOwnerUserId,
            FullName: "Existing Linked",
            Email: "linked@olgax.test",
            Phone: null,
            Notes: null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var store = new FakeBusinessCustomerStore { ExistingByEmail = existing };
        var service = new BusinessCustomerService(store);

        var resolved = await service.ResolveOrCreateCustomerAsync(
            businessId,
            fullName: "Attempted Claim",
            email: "linked@olgax.test",
            phone: null,
            requireEmail: true,
            linkUserId: otherUserId);

        Assert.Equal(existingOwnerUserId, resolved.UserId);
        Assert.Equal(0, store.LinkCallCount);
    }
}
