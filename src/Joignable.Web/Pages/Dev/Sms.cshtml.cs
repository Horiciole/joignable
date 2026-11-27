using Joignable.Infrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Dev;

/// <summary>Boîte de réception du fournisseur SMS simulé (JOI-018), en développement uniquement.</summary>
public sealed class SmsModel(IWebHostEnvironment environment, SimulatedSmsSender sms) : PageModel
{
    public IReadOnlyList<SimulatedSms> Messages { get; private set; } = [];

    public IActionResult OnGet()
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        Messages = sms.Messages;
        return Page();
    }
}
