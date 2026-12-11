using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ReplyDokan.Infrastructure.Persistence;

/// <summary>
/// Shudhu `dotnet ef` command-er jonno (migrations add / database update).
/// Connection string: env var ConnectionStrings__Default, na thakle local dev docker SQL Server.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private const string LocalDev =
        "Server=localhost,1433;Database=ReplyDokan;User Id=sa;Password=ReplyDokan_Dev#2026;TrustServerCertificate=True;Encrypt=True";

    public AppDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? LocalDev;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(cs)
            .Options;
        return new AppDbContext(options);
    }
}
