using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Infrastructure.Settings;
using ReplyDokan.Tests.Tenancy;

namespace ReplyDokan.Tests;

/// <summary>InMemory DB-r upor asol service gulo, ekta nirdishto tenant hishebe.</summary>
public static class TestHost
{
    public static ServiceProvider Create(string databaseName, Guid? tenantId)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(tenantId));
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(databaseName));
        services.AddScoped<IAppDbContextFactory, AppDbContextFactory>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ProductService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductCsvImporter>();
        services.AddScoped<ShopSettingsService>();
        return services.BuildServiceProvider();
    }

    public static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ReplyDokan.slnx")))
            dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException("Repo root (ReplyDokan.slnx) pawa jayni.");
        return Path.Combine([dir.FullName, .. parts]);
    }
}
