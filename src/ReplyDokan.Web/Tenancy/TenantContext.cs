using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using ReplyDokan.Core.Tenants;

namespace ReplyDokan.Web.Tenancy;

/// <summary>
/// Blazor Server circuit-e HttpContext thake na, tai circuit-er user ekhane rakha hoy.
/// (Microsoft docs: "access server-side Blazor services from a different DI scope".)
/// </summary>
public sealed class CircuitUserAccessor
{
    public ClaimsPrincipal? User { get; set; }
}

/// <summary>Circuit-e prottek event-er age current user CircuitUserAccessor-e boshay.</summary>
internal sealed class UserCircuitHandler(
    AuthenticationStateProvider authStateProvider,
    CircuitUserAccessor accessor) : CircuitHandler, IDisposable
{
    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        authStateProvider.AuthenticationStateChanged += OnAuthenticationChanged;
        accessor.User = (await authStateProvider.GetAuthenticationStateAsync()).User;
    }

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            accessor.User = (await authStateProvider.GetAuthenticationStateAsync()).User;
            await next(context);
        };

    private void OnAuthenticationChanged(Task<AuthenticationState> task) =>
        _ = UpdateAsync(task);

    private async Task UpdateAsync(Task<AuthenticationState> task) =>
        accessor.User = (await task).User;

    public void Dispose() =>
        authStateProvider.AuthenticationStateChanged -= OnAuthenticationChanged;
}

/// <summary>Login user-er "rd_tenant_id" claim theke tenant. Circuit hole circuit user, na hole HTTP request user.</summary>
internal sealed class ClaimsTenantContext(
    IHttpContextAccessor httpContextAccessor,
    CircuitUserAccessor circuitUser) : ITenantContext
{
    public Guid? TenantId
    {
        get
        {
            var user = circuitUser.User ?? httpContextAccessor.HttpContext?.User;
            var value = user?.FindFirstValue(TenantClaimTypes.TenantId);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }
}
