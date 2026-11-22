using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>Simulateur WhatsApp de développement (JOI-013) : l’application doit tourner en Development.</summary>
public sealed class WhatsAppSimulatorTests
{
    [E2EFact]
    public async Task RequeteSignee_EstAccepteeParLeWebhook()
    {
        using var response = await WhatsAppSimulator.SendAsync("+237670009999", "Bonjour");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [E2EFact]
    public async Task PageDuSimulateur_VerifieUnNumeroSansTelephone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM"),
        });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 360, Height = 640 } });
        await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, "/dev/whatsapp").ToString());

        var phone = $"+23767{Random.Shared.Next(5_000_000, 9_999_999)}";
        await page.GetByLabel("Numéro de l’expéditeur").FillAsync(phone);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ouvrir une vérification de test" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Texte du message")).ToHaveValueAsync(new System.Text.RegularExpressions.Regex("mon code est [A-Z0-9]{4}-[A-Z0-9]{4}"));

        await page.GetByRole(AriaRole.Button, new() { Name = "Envoyer le message" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("réponse 200");

        var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(scrollWidth <= 360, $"Débordement horizontal ({scrollWidth} px).");
        Assert.Empty((await page.RunAxe()).Violations);
    }
}
