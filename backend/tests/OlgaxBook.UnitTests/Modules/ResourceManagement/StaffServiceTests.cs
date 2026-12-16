using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class StaffServiceTests
{
    private sealed class FakeStaffStore : IStaffStore
    {
        public StaffMemberResponse? ExistingStaff { get; set; }
        public bool BusinessExists { get; set; } = true;
        public DeleteStaffOutcome DeleteOutcome { get; set; } = DeleteStaffOutcome.HardDeleted;
        public IReadOnlyList<PublicStaffMemberResponse>? PublicStaff { get; set; } = [];

        public string? CapturedFullName { get; private set; }
        public string? CapturedEmail { get; private set; }
        public string? CapturedPhone { get; private set; }
        public string? CapturedJobTitle { get; private set; }
        public Guid? CapturedLinkedUserId { get; private set; }

        public Task<PagedResponse<StaffMemberResponse>> ListAsync(
            Guid businessId,
            ListStaffQuery query,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResponse<StaffMemberResponse>.Create([], query, 0));

        public Task<StaffMemberResponse?> GetByIdAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingStaff);

        public Task<StaffMemberResponse?> FindByUserIdAsync(
            Guid businessId,
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingStaff);

        public Task<StaffMemberResponse?> CreateAsync(
            Guid businessId,
            string fullName,
            string? email,
            string? phone,
            string? jobTitle,
            CancellationToken cancellationToken = default)
        {
            if (!BusinessExists)
            {
                return Task.FromResult<StaffMemberResponse?>(null);
            }

            CapturedFullName = fullName;
            CapturedEmail = email;
            CapturedPhone = phone;
            CapturedJobTitle = jobTitle;

            var now = DateTimeOffset.UtcNow;
            return Task.FromResult<StaffMemberResponse?>(new StaffMemberResponse(
                Guid.NewGuid(),
                businessId,
                UserId: null,
                fullName,
                email,
                phone,
                jobTitle,
                IsActive: true,
                now,
                now));
        }

        public Task<StaffMemberResponse?> UpdateAsync(
            Guid businessId,
            Guid staffMemberId,
            string fullName,
            string? email,
            string? phone,
            string? jobTitle,
            CancellationToken cancellationToken = default)
        {
            if (ExistingStaff is null)
            {
                return Task.FromResult<StaffMemberResponse?>(null);
            }

            CapturedFullName = fullName;
            CapturedEmail = email;
            CapturedPhone = phone;
            CapturedJobTitle = jobTitle;

            return Task.FromResult<StaffMemberResponse?>(ExistingStaff with
            {
                FullName = fullName,
                Email = email,
                Phone = phone,
                JobTitle = jobTitle,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        public Task<StaffMemberResponse?> UpdateStatusAsync(
            Guid businessId,
            Guid staffMemberId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            if (ExistingStaff is null)
            {
                return Task.FromResult<StaffMemberResponse?>(null);
            }

            return Task.FromResult<StaffMemberResponse?>(ExistingStaff with
            {
                IsActive = isActive,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        public Task<DeleteStaffOutcome> DeleteOrDeactivateAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(DeleteOutcome);

        public Task<IReadOnlyList<PublicStaffMemberResponse>?> ListPublicActiveAsync(
            Guid businessId,
            Guid? serviceId = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PublicStaff);

        public Task<StaffMemberResponse?> LinkUserAsync(
            Guid businessId,
            Guid staffMemberId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (ExistingStaff is null)
            {
                return Task.FromResult<StaffMemberResponse?>(null);
            }

            CapturedLinkedUserId = userId;
            return Task.FromResult<StaffMemberResponse?>(ExistingStaff with
            {
                UserId = userId,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        public Task<StaffMemberResponse?> UnlinkUserAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
        {
            if (ExistingStaff is null)
            {
                return Task.FromResult<StaffMemberResponse?>(null);
            }

            CapturedLinkedUserId = null;
            return Task.FromResult<StaffMemberResponse?>(ExistingStaff with
            {
                UserId = null,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }
    }

    [Fact]
    public async Task CreateAsync_WithNullAndWhitespaceOptionalFields_NormalizesToNullAndSucceeds()
    {
        var store = new FakeStaffStore();
        var service = new StaffService(store);

        var created = await service.CreateAsync(
            Guid.NewGuid(),
            new CreateStaffMemberRequest("  Kavi Stylist  ", "   ", "", "  "));

        Assert.Equal("Kavi Stylist", store.CapturedFullName);
        Assert.Null(store.CapturedEmail);
        Assert.Null(store.CapturedPhone);
        Assert.Null(store.CapturedJobTitle);
        Assert.Null(created.UserId);
        Assert.Null(created.Email);
        Assert.Null(created.Phone);
        Assert.Null(created.JobTitle);
        Assert.True(created.IsActive);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidFields_ThrowsAppValidationException()
    {
        var service = new StaffService(new FakeStaffStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.CreateAsync(
                Guid.NewGuid(),
                new CreateStaffMemberRequest(
                    " ",
                    "not-an-email",
                    new string('1', StaffService.MaxPhoneLength + 1),
                    new string('J', StaffService.MaxJobTitleLength + 1))));

        Assert.True(ex.Errors.ContainsKey("fullName"));
        Assert.True(ex.Errors.ContainsKey("email"));
        Assert.True(ex.Errors.ContainsKey("phone"));
        Assert.True(ex.Errors.ContainsKey("jobTitle"));
    }

    [Fact]
    public async Task ListAsync_WithInvalidPaginationOrUnwhitelistedSortBy_ThrowsAppValidationException()
    {
        var service = new StaffService(new FakeStaffStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.ListAsync(
                Guid.NewGuid(),
                new ListStaffQuery
                {
                    Page = 0,
                    PageSize = 500,
                    SortBy = "email"
                }));

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
        Assert.True(ex.Errors.ContainsKey("sortBy"));
    }

    [Fact]
    public async Task OperationsWhenMissing_ThrowNotFoundException()
    {
        var store = new FakeStaffStore
        {
            ExistingStaff = null,
            DeleteOutcome = DeleteStaffOutcome.NotFound,
            PublicStaff = null
        };
        var service = new StaffService(store);

        var getEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetByIdAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal("STAFF_MEMBER_NOT_FOUND", getEx.ErrorCode);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateStaffMemberRequest("Valid Name", null, null, null)));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateStatusAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateStaffStatusRequest(false)));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteAsync(Guid.NewGuid(), Guid.NewGuid()));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.LinkUserAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UnlinkUserAsync(Guid.NewGuid(), Guid.NewGuid()));

        var publicEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.ListPublicActiveAsync(Guid.NewGuid()));
        Assert.Equal("BUSINESS_NOT_FOUND", publicEx.ErrorCode);
    }

    [Theory]
    [InlineData(DeleteStaffOutcome.HardDeleted)]
    [InlineData(DeleteStaffOutcome.SoftDeactivated)]
    public async Task DeleteAsync_WhenHardDeletedOrSoftDeactivated_CompletesWithoutError(
        DeleteStaffOutcome outcome)
    {
        var store = new FakeStaffStore { DeleteOutcome = outcome };
        var service = new StaffService(store);

        await service.DeleteAsync(Guid.NewGuid(), Guid.NewGuid());
    }

    [Fact]
    public async Task LinkUserAsync_RejectsEmptyUserId_AndLinksAndUnlinksValidStaffMember()
    {
        var businessId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var existing = new StaffMemberResponse(
            staffId,
            businessId,
            UserId: null,
            "Kavi Stylist",
            "kavi@olgax.test",
            null,
            "Senior Stylist",
            IsActive: true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var store = new FakeStaffStore { ExistingStaff = existing };
        IStaffLinkingService linking = new StaffService(store);

        var valEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            linking.LinkUserAsync(businessId, staffId, Guid.Empty));
        Assert.True(valEx.Errors.ContainsKey("userId"));

        var linked = await linking.LinkUserAsync(businessId, staffId, userId);
        Assert.Equal(userId, linked.UserId);
        Assert.Equal(userId, store.CapturedLinkedUserId);

        var unlinked = await linking.UnlinkUserAsync(businessId, staffId);
        Assert.Null(unlinked.UserId);
        Assert.Null(await linking.FindByUserIdAsync(businessId, Guid.Empty));
    }
}
