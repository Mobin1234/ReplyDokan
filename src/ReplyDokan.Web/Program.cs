using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Identity;
using MudBlazor.Services;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure;
using ReplyDokan.Infrastructure.Email;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Web.Components;
using ReplyDokan.Web.Components.Account;
using ReplyDokan.Web.Tenancy;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Logging: Serilog -> Console + Seq (appsettings-er "Serilog" section theke).
builder.Services.AddSerilog((services, lc) => lc
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("App", "ReplyDokan"));

// UI
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();

// Auth (cookie) + Identity
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddAppIdentityCore().AddSignInManager();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
});

// Multi-tenant: login user-er claim theke tenant.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CircuitUserAccessor>();
builder.Services.AddScoped<CircuitHandler, UserCircuitHandler>();
builder.Services.AddScoped<ITenantContext, ClaimsTenantContext>();

// DB, email, domain service
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

// Production-e SMTP chara chalano jabe na (reset link log-e chole jabe).
var smtp = builder.Configuration.GetSection(SmtpOptions.Section).Get<SmtpOptions>() ?? new SmtpOptions();
if (!smtp.IsConfigured)
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Email:Smtp:Host must be configured outside Development.");
    app.Logger.LogWarning("SMTP is not configured: emails will not be sent; links are written to the log (console/Seq) instead.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseSerilogRequestLogging();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

// /health: app + database thik thakle 200 "Healthy", DB down hole 503.
app.MapHealthChecks("/health");

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapAccountEndpoints();

app.Logger.LogInformation("ReplyDokan started in {Environment}", app.Environment.EnvironmentName);

// Kon DB-te connect hocche (password chara) — bhul DB-te gele sathe sathe log-e dhora pore.
var dbInfo = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("Default"));
app.Logger.LogInformation("Database: {DataSource} / {Database}", dbInfo.DataSource, dbInfo.InitialCatalog);

// Ekbarer data migration: purono JSON product structure -> ProductNodes row (kaj na thakle kichu kore na).
try
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await ReplyDokan.Infrastructure.Catalog.ProductTreeBackfill.RunAsync(
        db, TimeProvider.System, app.Logger);
}
catch (Exception ex)
{
    // DB nai ba migration apply hoy ni: app chaluk, /health-e dhora porbe
    app.Logger.LogError(ex, "Product tree backfill failed — run 'dotnet ef database update' and restart.");
}

app.Run();

// Integration test (WebApplicationFactory)-er jonno.
public partial class Program;
