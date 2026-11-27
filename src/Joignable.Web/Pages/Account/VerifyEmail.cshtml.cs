using Joignable.Application.Users;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Account;

/// <summary>Clic sur le lien de vérification d’e-mail (JOI-015).</summary>
public sealed class VerifyEmailModel(EmailVerificationService emailVerification) : PageModel
{
    public EmailVerifyResult Result { get; private set; }

    public async Task OnGetAsync(string token, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Result = await emailVerification.VerifyAsync(token, cancellationToken);
    }
}
