using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Database;

[Collection(PostgresTestCollection.Name)]
public sealed class DatabaseIsolationTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;

    public DatabaseIsolationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ResetDatabaseAsync_RemovesInsertedRowsAndPreservesMigrationHistory()
    {
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Businesses.Add(new Business
            {
                Name = "Test Salon",
                Slug = "test-salon",
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                IsActive = true
            });

            await db.SaveChangesAsync();
        });

        var countBeforeReset = await _fixture.ExecuteDbContextAsync(db => db.Businesses.CountAsync());
        Assert.Equal(1, countBeforeReset);

        await _fixture.ResetDatabaseAsync();

        var (countAfterReset, hasMigrations) = await _fixture.ExecuteDbContextAsync(async db =>
        {
            var count = await db.Businesses.CountAsync();
            var migrations = await db.Database.GetAppliedMigrationsAsync();
            return (count, migrations.Any());
        });

        Assert.Equal(0, countAfterReset);
        Assert.True(hasMigrations);
    }

    [Fact]
    public async Task PostgreSql_EnforcesForeignKeyConstraint_OnBusinessMembership()
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() =>
            _fixture.ExecuteDbContextAsync(async db =>
            {
                db.BusinessMemberships.Add(new BusinessMembership
                {
                    BusinessId = Guid.NewGuid(),
                    UserId = Guid.NewGuid(),
                    Role = BusinessRole.Owner,
                    Status = BusinessMembershipStatus.Active,
                    JoinedAt = DateTimeOffset.UtcNow
                });

                await db.SaveChangesAsync();
            }));

        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task PostgreSql_EnforcesUniqueConstraint_OnBusinessSlug()
    {
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Businesses.Add(new Business
            {
                Name = "First Business",
                Slug = "duplicate-slug",
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                IsActive = true
            });

            await db.SaveChangesAsync();
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() =>
            _fixture.ExecuteDbContextAsync(async db =>
            {
                db.Businesses.Add(new Business
                {
                    Name = "Second Business",
                    Slug = "duplicate-slug",
                    TimeZone = "Asia/Colombo",
                    Currency = "LKR",
                    IsActive = true
                });

                await db.SaveChangesAsync();
            }));

        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
    }
}
