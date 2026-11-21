using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>Écrans de la matrice de test (spécifications §9) : 360 × 640 et 1280 × 800.</summary>
public sealed class HomePageTests
{

    [E2EFact]
    public async Task Accueil_SansDebordementEtSansErreurDAccessibilite()
    {
        using var playwright = await Playwright.CreateAsync();
        // JOIGNABLE_E2E_CHROMIUM : chemin d’un Chromium déjà installé, si on ne veut pas celui de Playwright.
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM"),
        });

        foreach (var (width, height) in new[] { (360, 640), (1280, 800) })
        {
            var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } });
            await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, "/").ToString());

            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 }))
                .ToHaveTextAsync("Joindre les bons proches, vite.");

            var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
            Assert.True(scrollWidth <= width, $"Débordement horizontal à {width} px ({scrollWidth} px).");

            var axe = await page.RunAxe();
            Assert.Empty(axe.Violations);

            await page.CloseAsync();
        }
    }
}
