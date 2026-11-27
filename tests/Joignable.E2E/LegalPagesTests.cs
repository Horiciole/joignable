using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>Textes juridiques (JOI-011) : lisibles à 360 px, sans erreur d’accessibilité.</summary>
public sealed class LegalPagesTests
{
    [E2EFact]
    public async Task Textes_SansDebordementEtSansErreurDAccessibilite()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM"),
        });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 360, Height = 640 } });

        foreach (var path in new[] { "/cgu", "/confidentialite", "/consentement-proche" })
        {
            await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, path).ToString());
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();

            var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
            Assert.True(scrollWidth <= 360, $"{path} : débordement horizontal ({scrollWidth} px).");
            var violations = (await page.RunAxe()).Violations;
            Assert.True(violations.Length == 0, $"{path} : {string.Join(", ", violations.Select(v => v.Id))}");
        }
    }
}
