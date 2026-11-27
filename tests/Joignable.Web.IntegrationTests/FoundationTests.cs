using System.Net;

namespace Joignable.Web.IntegrationTests;

[Collection(WebFixtureGroup.Name)]
public sealed class FoundationTests(JoignableFactory factory)
{
    private HttpClient Client() => factory.CreateClient(new() { AllowAutoRedirect = false });

    [Fact]
    public async Task Sante_RepondSainAvecLaBase()
    {
        var response = await Client().GetAsync(new Uri("/sante", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Accueil_EnvoieLesEnTetesDeSecurite()
    {
        var response = await Client().GetAsync(new Uri("/", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var csp = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    [Fact]
    public async Task Accueil_EstEnFrancaisSansStyleNiScriptEnLigne()
    {
        var html = await Client().GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("<html lang=\"fr\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("style=\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PageParJeton_NonIndexableEtNonMiseEnCache()
    {
        var response = await Client().GetAsync(new Uri("/p/jeton-inconnu", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("noindex", Assert.Single(response.Headers.GetValues("X-Robots-Tag")), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task PageInconnue_AfficheLaPage404EnFrancais()
    {
        var response = await Client().GetAsync(new Uri("/nexiste-pas", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page introuvable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/profil")]
    [InlineData("/admin/identites")]
    public async Task PagesProtegees_SansSession_SontInaccessibles(string path)
    {
        var response = await Client().GetAsync(new Uri(path, UriKind.Relative));

        // Les pages n’existent pas encore (jalons M3 à M5) : on vérifie seulement qu’aucune ne répond 200.
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/dev/composants")]
    [InlineData("/dev/whatsapp")]
    [InlineData("/dev/sms")]
    public async Task PagesDeDeveloppement_InvisiblesHorsDeveloppement(string path)
    {
        var response = await Client().GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
