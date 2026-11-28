using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>
/// Inscription complète avec le simulateur WhatsApp (JOI-014, JOI-013), à 360 × 640. Si l’application exige un
/// code d’invitation, le fournir dans <c>JOIGNABLE_E2E_INVITE_CODES</c> (codes séparés par des virgules, un par test).
/// </summary>
public sealed class RegistrationTests
{
    private static int _inviteIndex = -1;

    private static string? NextInvite()
    {
        var codes = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_INVITE_CODES")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var index = Interlocked.Increment(ref _inviteIndex);
        return codes is not null && index < codes.Length ? codes[index] : null;
    }

    private static async Task<(IPage Page, string Phone)> FillFormAsync(IBrowser browser, bool javaScript)
    {
        var context = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = 640 }, JavaScriptEnabled = javaScript });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, "/inscription").ToString());

        // axe-core et la mesure de largeur s’exécutent dans la page : seulement avec JavaScript.
        if (javaScript)
        {
            var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
            Assert.True(scrollWidth <= 360, $"Débordement horizontal ({scrollWidth} px).");
            Assert.Empty((await page.RunAxe()).Violations);
        }

        if (await page.GetByLabel("Code d’invitation").CountAsync() > 0)
        {
            var invite = NextInvite();
            Assert.False(invite is null, "Code d’invitation exigé : définir JOIGNABLE_E2E_INVITE_CODES.");
            await page.GetByLabel("Code d’invitation").FillAsync(invite!);
        }

        var phone = $"+23768{Random.Shared.Next(5_000_000, 9_999_999)}";
        await page.GetByLabel("Numéro").FillAsync(phone);
        await page.GetByLabel("Prénom", new() { Exact = true }).FillAsync("Awa");
        await page.GetByLabel("Nom", new() { Exact = true }).FillAsync("Ngo");
        await page.GetByLabel("Ville").FillAsync("Yaoundé");
        await page.GetByLabel("J’ai lu et j’accepte").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Vérifier avec WhatsApp" }).ClickAsync();
        await Assertions.Expect(page.Locator(".code")).ToBeVisibleAsync();
        return (page, phone);
    }

    private static async Task<IBrowser> LaunchAsync(IPlaywright playwright) =>
        await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM") });

    [E2EFact]
    public async Task Inscription_AvecJavaScript_LaPageDAttenteSeDebloqueSeule()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var (page, phone) = await FillFormAsync(browser, javaScript: true);
        Assert.Empty((await page.RunAxe()).Violations);

        var code = (await page.Locator(".code").TextContentAsync())!.Trim();
        using var response = await WhatsAppSimulator.SendAsync(phone, $"Joignable : mon code est {code}");

        // Compte créé et session ouverte : le titulaire arrive sur « Mon profil ».
        await page.WaitForURLAsync(new Uri(E2EFactAttribute.BaseUrl, "/profil").ToString(), new() { Timeout = 10_000 });
    }

    [E2EFact]
    public async Task Inscription_SansJavaScript_BoutonJaiEnvoyeLeMessage()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var (page, phone) = await FillFormAsync(browser, javaScript: false);

        var code = (await page.Locator(".code").TextContentAsync())!.Trim();
        using var response = await WhatsAppSimulator.SendAsync(phone, code);
        await page.GetByRole(AriaRole.Button, new() { Name = "J’ai envoyé le message" }).ClickAsync();

        Assert.Equal(new Uri(E2EFactAttribute.BaseUrl, "/profil").ToString(), page.Url);
    }
}
