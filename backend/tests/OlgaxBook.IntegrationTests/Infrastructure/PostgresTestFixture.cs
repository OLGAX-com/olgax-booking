using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.IntegrationTests.Infrastructure;

/// <summary>
/// Shared xUnit collection ensuring PostgreSQL-backed integration tests share a single
/// migrated <see cref="PostgresTestFixture"/> without parallel table-reset collisions.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PostgresTestCollection : ICollectionFixture<PostgresTestFixture>
{
    public const string Name = "PostgresIntegration";
}

/// <summary>
/// Provisions the isolated PostgreSQL 17 integration test database on startup
/// (applying EF Core migrations automatically) and resets all application tables
/// cleanly between tests while preserving <c>__EFMigrationsHistory</c>.
/// </summary>
public sealed class PostgresTestFixture : IAsyncLifetime
{
    public string ConnectionString { get; private set; } = string.Empty;
    public ApiTestFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        ConnectionString = ApiTestFactory.ResolveTestConnectionString();
        EnsureSafeTestDatabaseName(ConnectionString);

        Factory = new ApiTestFactory(ConnectionString);

        await ExecuteDbContextAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
        });

        await ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
    }

    /// <summary>
    /// Truncates every user table in the <c>public</c> schema (with identity reset
    /// and cascade), preserving <c>__EFMigrationsHistory</c> for zero cross-test pollution.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        EnsureSafeTestDatabaseName(ConnectionString);

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        var tableNames = new List<string>();
        await using (var listCmd = new NpgsqlCommand(
            """
            SELECT tablename
            FROM pg_tables
            WHERE schemaname = 'public'
              AND tablename <> '__EFMigrationsHistory'
            ORDER BY tablename;
            """,
            connection))
        {
            await using var reader = await listCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tableNames.Add(reader.GetString(0));
            }
        }

        if (tableNames.Count == 0)
        {
            return;
        }

        var quotedTables = string.Join(
            ", ",
            tableNames.Select(name => $"\"{name.Replace("\"", "\"\"")}\""));

        await using var truncateCmd = new NpgsqlCommand(
            $"TRUNCATE TABLE {quotedTables} RESTART IDENTITY CASCADE;",
            connection);

        await truncateCmd.ExecuteNonQueryAsync();
    }

    public async Task ExecuteDbContextAsync(Func<OlgaxBookDbContext, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        await action(dbContext);
    }

    public async Task<T> ExecuteDbContextAsync<T>(Func<OlgaxBookDbContext, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        return await action(dbContext);
    }

    private static void EnsureSafeTestDatabaseName(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseName = builder.Database?.Trim() ?? string.Empty;

        if (!databaseName.Contains("test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run destructive test reset against non-test database '{databaseName}'. " +
                "The PostgreSQL test database name must contain 'test'.");
        }
    }
}
