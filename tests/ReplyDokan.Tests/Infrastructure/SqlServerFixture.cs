using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Persistence;
using Testcontainers.MsSql;

namespace ReplyDokan.Tests.Infrastructure;

/// <summary>
/// Test run-er shuru-te ekta asol SQL Server 2025 container chalu kore, migration apply kore.
/// Shob DB test ei ekta container share kore (collection fixture).
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var csb = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "ReplyDokanTests"
        };
        ConnectionString = csb.ConnectionString;

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new AppDbContext(options, NullTenantContext.Instance);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SqlServer";
}
