using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace Joignable.E2E;

/// <summary>
/// Matrice d’écrans (JOI-047) : 320 (équivalent d’un zoom à 200 % sur 640 px), 360, 390, 768 et 1280 px de large ;
/// aucune page publique ne déborde ni n’a d’erreur axe-core. Chromium en CI ; Safari iOS, Firefox, Samsung Internet
/// et lecteur d’écran : contrôle manuel (voir JOI-047).
/// </summary>
public sealed class ResponsiveTests
{
    public static TheoryData<int, int> Viewports => new() { { 320, 568 }, { 360, 640 }, { 390, 844 }, { 768, 1024 }, { 1280, 800 } };

    [E2ETheory]
    [MemberData(nameof(Viewports))]
    public async Task PagesPubliques_SansDebordementNiErreurDAccessibilite(int width, int height)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM") });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } });

        foreach (var path in new[] { "/", "/connexion", "/inscription", "/c", "/demandeur", "/cgu", "/confidentialite" })
        {
            await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, path).ToString());
            var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
            Assert.True(scrollWidth <= width, $"{path} à {width} px : débordement ({scrollWidth} px).");
            var violations = (await page.RunAxe()).Violations;
            Assert.True(violations.Length == 0, $"{path} à {width} px : {string.Join(", ", violations.Select(v => v.Id))}");
        }
    }

    [E2EFact]
    public async Task ApplicationInstallable_ServiceWorkerEtPageHorsLigne()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM") });
        var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(E2EFactAttribute.BaseUrl.ToString());
        await page.EvaluateAsync("navigator.serviceWorker.ready");

        await context.SetOfflineAsync(true);
        await page.GotoAsync(new Uri(E2EFactAttribute.BaseUrl, "/connexion").ToString());
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Pas de connexion" })).ToBeVisibleAsync();
    }
}
