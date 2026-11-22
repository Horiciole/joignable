using System.Security.Claims;
using Joignable.Application.Users;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Account;

/// <summary>Déconnexion de cet appareil, ou de tous (nouvelle empreinte de sécurité).</summary>
[Authorize]
public sealed class LogoutModel(UserSessions userSessions) : PageModel
{
    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await SessionSignIn.SignOutAsync(HttpContext);
        return LocalRedirect("/");
    }

    public async Task<IActionResult> OnPostPartoutAsync(CancellationToken cancellationToken)
    {
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await userSessions.SignOutEverywhereAsync(userId, cancellationToken);
        }

        await SessionSignIn.SignOutAsync(HttpContext);
        return LocalRedirect("/");
    }
}
