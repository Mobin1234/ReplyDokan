using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ReplyDokan.Infrastructure.Identity;

namespace ReplyDokan.Web.Components.Account;

internal static class IdentityEndpoints
{
    /// <summary>Account page-er jonno extra endpoint (ekhon shudhu logout).</summary>
    public static IEndpointConventionBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var accountGroup = endpoints.MapGroup("/Account");

        accountGroup.MapPost("/Logout", async (
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromForm] string? returnUrl) =>
        {
            await signInManager.SignOutAsync();
            return TypedResults.LocalRedirect($"~/{returnUrl ?? "Account/Login"}");
        });

        return accountGroup;
    }
}
