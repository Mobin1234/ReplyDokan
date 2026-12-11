using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure;
using ReplyDokan.Infrastructure.Identity;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Infrastructure.Tenants;

namespace ReplyDokan.Tests.Tenancy;

/// <summary>Task 1.2: signup-e Tenant toiri + user link + 14 din trial.</summary>
public class TenantRegistrationTests
{
    private static ServiceProvider BuildServices(string dbName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection(); // web host-e eta automatic; reset token-er jonno lage
        services.AddSingleton<ITenantContext>(NullTenantContext.Instance);
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<TenantRegistrationService>();
        services.AddAppIdentityCore();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Register_creates_tenant_with_trial_and_links_user()
    {
        await using var sp = BuildServices(Guid.NewGuid().ToString());
        await using var scope = sp.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<TenantRegistrationService>();

        var result = await svc.RegisterAsync("  Rupa Fashion ", "rupa@example.com", "kurti1234");

        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await db.Tenants.SingleAsync();
        var user = await db.Users.SingleAsync();

        Assert.Equal("Rupa Fashion", tenant.ShopName);
        Assert.Equal(TenantStatus.Trial, tenant.Status);
        Assert.InRange((tenant.TrialEndsAt - tenant.CreatedAt).TotalDays, 13.99, 14.01);
        Assert.Equal(tenant.Id, user.TenantId);
    }

    [Fact]
    public async Task Weak_password_creates_nothing()
    {
        await using var sp = BuildServices(Guid.NewGuid().ToString());
        await using var scope = sp.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<TenantRegistrationService>();

        var result = await svc.RegisterAsync("Shop", "a@example.com", "short");

        Assert.False(result.Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Tenants.CountAsync());
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Duplicate_email_is_rejected()
    {
        await using var sp = BuildServices(Guid.NewGuid().ToString());
        await using (var s1 = sp.CreateAsyncScope())
        {
            await s1.ServiceProvider.GetRequiredService<TenantRegistrationService>()
                .RegisterAsync("Shop 1", "same@example.com", "password1");
        }

        await using var s2 = sp.CreateAsyncScope();
        var result = await s2.ServiceProvider.GetRequiredService<TenantRegistrationService>()
            .RegisterAsync("Shop 2", "same@example.com", "password2");

        Assert.False(result.Succeeded);
        Assert.Equal(1, await s2.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.CountAsync());
    }

    [Fact]
    public async Task Login_principal_carries_tenant_claim()
    {
        await using var sp = BuildServices(Guid.NewGuid().ToString());
        await using var scope = sp.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<TenantRegistrationService>()
            .RegisterAsync("Shop", "c@example.com", "password1");

        var factory = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        ClaimsPrincipal principal = await factory.CreateAsync(result.User!);

        Assert.Equal(result.Tenant!.Id.ToString(), principal.FindFirstValue(TenantClaimTypes.TenantId));
    }
}
