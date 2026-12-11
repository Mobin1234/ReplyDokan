using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ReplyDokan.Core.Tenants;

namespace ReplyDokan.Infrastructure.Persistence;

/// <summary>
/// Shudhu `dotnet ef` command-er jonno (migrations add / database update).
/// Connection string: env var ConnectionStrings__Default, na thakle local dev LocalDB.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private const string LocalDev =
        @"Server=(localdb)\MSSQLLocalDB;Database=ReplyDokan;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    public AppDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? LocalDev;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(cs)
            .Options;
        return new AppDbContext(options, NullTenantContext.Instance);
    }
}
