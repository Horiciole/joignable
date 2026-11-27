using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OtpNet;

namespace Joignable.Web.Pages.Dev;

/// <summary>
/// Second facteur simulé (développement uniquement) : code TOTP courant de chaque super administrateur enrôlé, pour
/// tester l’administration sans application d’authentification.
/// </summary>
public sealed class OtpModel(IWebHostEnvironment environment, IUserRepository users, UserContacts contacts, TimeProvider time) : PageModel
{
    public IReadOnlyList<(string Phone, string? Code)> Admins { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        var list = new List<(string, string?)>();
        foreach (var admin in await users.ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            var secret = contacts.ReadTotpSecret(admin);
            list.Add((contacts.ReadPhone(admin), secret is null ? null : new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp(time.GetUtcNow().UtcDateTime)));
        }

        Admins = list;
        return Page();
    }
}
