using ReplyDokan.Infrastructure;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Web.Components;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Logging: Serilog -> Console + Seq (appsettings-er "Serilog" section theke).
builder.Services.AddSerilog((services, lc) => lc
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("App", "ReplyDokan"));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseSerilogRequestLogging();
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapStaticAssets();

// /health: app + database thik thakle 200 "Healthy", DB down hole 503.
app.MapHealthChecks("/health");

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Logger.LogInformation("ReplyDokan started in {Environment}", app.Environment.EnvironmentName);

app.Run();

// Integration test (WebApplicationFactory)-er jonno.
public partial class Program;
