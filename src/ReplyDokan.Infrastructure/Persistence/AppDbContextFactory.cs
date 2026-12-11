using Microsoft.Extensions.DependencyInjection;

namespace ReplyDokan.Infrastructure.Persistence;

/// <summary>
/// Blazor Server-e ekta circuit onek khon chole; ekta long-lived DbContext stale data o concurrency
/// shomosya kore. Tai prottek operation-e notun, choto DbContext: <c>await using var db = factory.CreateDbContext();</c>
/// Scoped, tai current user-er ITenantContext-i pay (tenant filter thik thake).
/// </summary>
public interface IAppDbContextFactory
{
    AppDbContext CreateDbContext();
}

public sealed class AppDbContextFactory(IServiceProvider services) : IAppDbContextFactory
{
    public AppDbContext CreateDbContext() => ActivatorUtilities.CreateInstance<AppDbContext>(services);
}
