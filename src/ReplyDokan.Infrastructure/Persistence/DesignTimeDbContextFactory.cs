using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using ReplyDokan.Core.Tenants;

namespace ReplyDokan.Infrastructure.Persistence;

/// <summary>
/// Shudhu `dotnet ef` command-er jonno (migrations add / database update).
/// Connection string ager-porer kromey:
///   1. env var ConnectionStrings__Default
///   2. Web project-er user-secrets (app je DB use kore, migration-o shei DB-te jay)
///   3. Local dev default: localhost SQL Server, Windows login (appsettings.Development.json-er moto)
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private const string WebUserSecretsId = "replydokan-web-dev";

    private const string LocalDev =
        "Server=localhost;Database=ReplyDokan;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    public AppDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets(WebUserSecretsId)
            .AddEnvironmentVariables()
            .Build();

        var cs = config.GetConnectionString("Default") ?? LocalDev;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(cs)
            .Options;
        return new AppDbContext(options, NullTenantContext.Instance);
    }
}
