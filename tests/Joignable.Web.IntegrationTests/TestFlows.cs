using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Domain.Profiles;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Web.IntegrationTests;

/// <summary>Parcours communs aux tests d’intégration : formulaires, WhatsApp simulé, comptes de test.</summary>
internal static partial class TestFlows
{
    private static readonly Uri Https = new("https://localhost");
    private static int _sequence = Random.Shared.Next(0, 9_000_000);

    /// <summary>Numéro camerounais fictif, unique dans le processus de test.</summary>
    public static string NewPhone() => $"+2376{Interlocked.Increment(ref _sequence) % 10_000_000 + 50_000_000:D8}";

    public static HttpClient Browser(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = Https, AllowAutoRedirect = false });

    public static string Token(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    public static async Task<string> GetAsync(HttpClient browser, string path) =>
        await browser.GetStringAsync(new Uri(path, UriKind.Relative));

    public static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, string pageHtml, params (string Key, string Value)[] fields) =>
        browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(
            fields.Append((Key: "__RequestVerificationToken", Value: Token(pageHtml)))
                .Select(f => new KeyValuePair<string, string>(f.Key, f.Value))));

    public static async Task<string> TextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    public static string DisplayedCode(string html) => CodePattern().Match(html).Groups[1].Value;

    /// <summary>Message WhatsApp signé comme Meta, envoyé au webhook.</summary>
    public static async Task SendWhatsAppAsync(HttpClient browser, string fromPhone, string text)
    {
        var body = WhatsAppPayload.BuildTextMessage(fromPhone, text, "wamid." + Guid.NewGuid().ToString("N"));
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));
        var response = await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException($"Webhook : {response.StatusCode}");
        }
    }

    /// <summary>Connexion complète par WhatsApp ; renvoie la redirection finale.</summary>
    public static async Task<string?> LogInAsync(HttpClient browser, string phone)
    {
        var start = await PostAsync(browser, "/connexion", await GetAsync(browser, "/connexion"), ("Phone", phone));
        var waiting = await browser.GetStringAsync(start.Headers.Location);
        await SendWhatsAppAsync(browser, phone, $"Joignable : mon code est {DisplayedCode(waiting)}");
        var done = await PostAsync(browser, "/connexion/verifier", waiting, ("retour", "/"));
        return done.Headers.Location?.OriginalString;
    }

    /// <summary>Titulaire prêt : compte vérifié, textes acceptés, profil créé.</summary>
    public static async Task<(Guid UserId, Profile Profile)> CreateHolderAsync(
        IServiceProvider services, string phone, string firstName = "Marie", string lastName = "Ngo", string? verifiedEmail = null,
        bool showFirstName = true)
    {
        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var contacts = sp.GetRequiredService<UserContacts>();
        var user = contacts.NewUser(phone);
        user.AddRole(UserRole.Holder);
        user.MarkPhoneVerified(DateTimeOffset.UtcNow);
        if (verifiedEmail is not null)
        {
            contacts.SetEmail(user, verifiedEmail);
            user.MarkEmailVerified(DateTimeOffset.UtcNow);
        }

        sp.GetRequiredService<IUserRepository>().Add(user);
        await LoginTests.AcceptLatestTextsAsync(sp, user.Id);
        var generator = sp.GetRequiredService<ISecretGenerator>();
        var profile = Profile.Create(user.Id, firstName, lastName, "Yaoundé", showFirstName, generator.NewToken(128), generator.NewCode(8), DateTimeOffset.UtcNow);
        sp.GetRequiredService<IProfileRepository>().Add(profile);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return (user.Id, profile);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"code\"[^>]*>([^<]+)</p>")]
    private static partial Regex CodePattern();
}
