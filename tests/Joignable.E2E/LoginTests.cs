using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>Connexion par WhatsApp (JOI-016), avec l’interrogation JavaScript de la page d’attente.</summary>
public sealed class LoginTests
{
    [E2EFact]
    public async Task Connexion_PageDAttenteDetecteLeMessageSansClic()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM"),
        });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 360, Height = 640 } });

        await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, "/connexion").ToString());
        Assert.Empty((await page.RunAxe()).Violations);
        var phone = $"+23769{Random.Shared.Next(5_000_000, 9_999_999)}";
        await page.GetByLabel("Numéro").FillAsync(phone);
        await page.GetByRole(AriaRole.Button, new() { Name = "Continuer avec WhatsApp" }).ClickAsync();

        var code = (await page.Locator(".code").TextContentAsync())!.Trim();
        Assert.Matches("^[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}$", code);
        Assert.Empty((await page.RunAxe()).Violations);
        var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(scrollWidth <= 360, $"Débordement horizontal ({scrollWidth} px).");

        // Numéro sans compte : la page d’attente détecte le message et affiche le message neutre seule.
        using var response = await WhatsAppSimulator.SendAsync(phone, $"Joignable : mon code est {code}");
        await Assertions.Expect(page.GetByText("Aucun compte n’est associé à ce numéro")).ToBeVisibleAsync(new() { Timeout = 10_000 });
    }
}
