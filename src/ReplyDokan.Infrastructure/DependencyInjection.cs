using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Email;
using ReplyDokan.Infrastructure.Settings;
using ReplyDokan.Infrastructure.Identity;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Infrastructure.Tenants;

namespace ReplyDokan.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<AppDbContext>(o =>
            o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
                // Amra transaction puro rollback kori (savepoint lage na), tai MARS-er ei warning noise
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.SqlServerEventId.SavepointsDisabledBecauseOfMARS)));

        services.AddScoped<IAppDbContextFactory, AppDbContextFactory>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<TenantRegistrationService>();
        services.AddScoped<ProductService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductCsvImporter>();
        services.AddScoped<ShopSettingsService>();

        // Email: SMTP config thakle asol, na thakle log-only (shudhu dev).
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        var smtp = config.GetSection(SmtpOptions.Section).Get<SmtpOptions>() ?? new SmtpOptions();
        if (smtp.IsConfigured)
            services.AddSingleton<IAppEmailSender, SmtpAppEmailSender>();
        else
            services.AddSingleton<IAppEmailSender, LogOnlyAppEmailSender>();
        services.AddSingleton<IEmailSender<ApplicationUser>, IdentityEmailSender>();

        return services;
    }

    /// <summary>Identity core (user store, password rule, token, tenant claim). Web ar test duijaygay use hoy.</summary>
    public static IdentityBuilder AddAppIdentityCore(this IServiceCollection services) =>
        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.SignIn.RequireConfirmedAccount = false; // MVP: signup-er porei login
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                // SchemaVersion default rakhchi (passkey table na) — design-time migration-er shathe mile.
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();
}
