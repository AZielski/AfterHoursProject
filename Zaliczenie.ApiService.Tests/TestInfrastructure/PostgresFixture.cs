using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Zaliczenie.ApiService.Data;

namespace Zaliczenie.ApiService.Tests.TestInfrastructure;

/// <summary>
/// One PostgreSQL container for all repository/service tests. Migrations run once into a
/// template database; every test then gets its own fresh copy (CREATE DATABASE ... TEMPLATE),
/// so tests that count rows do not see each other's data.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TemplateDatabase = "zaliczenie_template";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder(
        "postgres:17-alpine"
    ).Build();

    public async Task InitializeAsync()
    {
        await container.StartAsync();
        await ExecuteAsync($"CREATE DATABASE {TemplateDatabase}");

        await using (var db = CreateContext(ConnectionStringFor(TemplateDatabase)))
        {
            await db.Database.MigrateAsync();
        }

        NpgsqlConnection.ClearAllPools();
    }

    public Task DisposeAsync()
    {
        return container.DisposeAsync().AsTask();
    }

    public async Task<TestDatabase> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}");
        return new TestDatabase(ConnectionStringFor(name));
    }

    internal static AppDbContext CreateContext(string connectionString) =>
        new(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString, o => o.EnableRetryOnFailure())
                .UseSnakeCaseNamingConvention()
                .Options
        );

    // No pooling: every test has its own database, and Npgsql keeps a separate pool per
    // connection string, so idle pooled connections from ~200 test databases would exceed
    // PostgreSQL's max_connections (100) and fail with "53300: too many clients already".
    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Database = database,
            Pooling = false,
        }.ConnectionString;

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

public sealed class TestDatabase(string connectionString)
{
    public AppDbContext NewContext() => PostgresFixture.CreateContext(connectionString);
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "database";
}
