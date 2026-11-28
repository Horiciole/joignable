using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using OtpNet;

namespace Joignable.E2E;

/// <summary>
/// Parcours complet du MVP dans un vrai navigateur, à 360 × 640, avec tous les services extérieurs simulés :
/// WhatsApp (requêtes signées au webhook), SMS (fournisseur simulé, boîte <c>/dev/sms</c>), e-mails (Mailpit),
/// second facteur (application d’authentification calculée par le test, ou <c>/dev/otp</c>).
/// Application lancée en <c>Development</c> (super administrateur de développement : +237 650 000 001).
/// Lancer avec <c>scripts/e2e.sh</c>.
/// </summary>
public sealed partial class EndToEndTests
{
    private const string AdminPhone = "+237650000001";
    private const string IdentityPhotoBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAHgAAABQCAIAAABd+SbeAAAA8UlEQVR4nO3csQ3CQBAAQUCOiWmCMtyKE5dIGW7CZVAAkom8L8FM+sGfVhff9b4uF853Gz3AvxA6InRE6IjQEaEjQkeEjggdmY6f9/nZzPHp8dpGfX0GGx0ROiJ0ROiI0BGhI0JHhI4IHRE6InRE6IjQEaEjQkeEjggdEToidEToiNARoSNCR4SOCB0ROiJ0ROiI0BGhI0JHhI4IHRE6InRE6IjQEaEjQkeEjggdEToidEToiNARoSNCR4SOCB0ROiJ0ROiI0BGhI0JHhI4IHRE6InRE6MiXI7A/dol1IBsdEToidEToiNARoSNCR4SOvAGbnwYpkO8UUQAAAABJRU5ErkJggg==";

    private static readonly Uri Mailpit = new(Environment.GetEnvironmentVariable("JOIGNABLE_E2E_MAILPIT_URL") ?? "http://localhost:8025");

    private static string Url(string path) => new Uri(E2EFactAttribute.BaseUrl, path).ToString();

    private static string NewPhone() => $"+23765{Random.Shared.Next(2_000_000, 9_999_999)}";

    private static string? NextInvite()
    {
        var codes = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_INVITE_CODES")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return codes is { Length: > 0 } ? codes[0] : null;
    }

    /// <summary>Contrôles communs à chaque écran clé : pas de débordement à 360 px, aucune violation axe-core.</summary>
    private static async Task CheckScreenAsync(IPage page, string name)
    {
        var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(scrollWidth <= 360, $"{name} : débordement horizontal ({scrollWidth} px).");
        var violations = (await page.RunAxe()).Violations;
        Assert.True(violations.Length == 0, $"{name} : {string.Join(", ", violations.Select(v => $"{v.Id} ({v.Nodes.Length})"))}");
        if (Environment.GetEnvironmentVariable("JOIGNABLE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"{string.Concat(name.Where(char.IsLetterOrDigit))}.png"), FullPage = true });
        }
    }

    private static async Task<IPage> NewPersonAsync(IBrowser browser)
    {
        var context = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = 640 } });
        context.SetDefaultTimeout(15_000);
        return await context.NewPageAsync();
    }

    /// <summary>Page d’attente : lit le code, « envoie » le message WhatsApp, attend que la page se débloque seule.</summary>
    private static async Task SendWhatsAppAndWaitAsync(IPage page, string phone, string expectedUrlPart)
    {
        var code = (await page.Locator(".code").First.TextContentAsync())!.Trim();
        using var response = await WhatsAppSimulator.SendAsync(phone, $"Joignable : mon code est {code}");
        Assert.True(response.IsSuccessStatusCode);
        await page.WaitForURLAsync(new Regex(Regex.Escape(expectedUrlPart)), new() { Timeout = 15_000 });
    }

    private static async Task<string> LastSmsCodeAsync(IBrowser browser, string phone)
    {
        var page = await NewPersonAsync(browser);
        await page.GotoAsync(Url("/dev/sms"));
        var items = page.Locator("li.list-item");
        for (var i = 0; i < await items.CountAsync(); i++)
        {
            if ((await items.Nth(i).Locator("[data-testid=sms-to]").TextContentAsync())?.Trim() == phone)
            {
                var text = await items.Nth(i).Locator("[data-testid=sms-text]").TextContentAsync();
                await page.Context.CloseAsync();
                return SmsCode().Match(text!).Groups[1].Value;
            }
        }

        throw new InvalidOperationException("SMS introuvable dans /dev/sms.");
    }

    /// <summary>Attend un e-mail dans Mailpit pour ce destinataire, dont le sujet contient <paramref name="subject"/>.</summary>
    private static async Task<string> WaitForEmailTextAsync(string to, string subject, int timeoutSeconds = 60)
    {
        using var http = new HttpClient { BaseAddress = Mailpit };
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            var search = await http.GetFromJsonAsync<JsonElement>(new Uri($"/api/v1/search?query={Uri.EscapeDataString("to:" + to)}", UriKind.Relative));
            foreach (var message in search.GetProperty("messages").EnumerateArray())
            {
                if (message.GetProperty("Subject").GetString()!.Contains(subject, StringComparison.Ordinal))
                {
                    var detail = await http.GetFromJsonAsync<JsonElement>(new Uri($"/api/v1/message/{message.GetProperty("ID").GetString()}", UriKind.Relative));
                    return detail.GetProperty("Text").GetString()!;
                }
            }

            await Task.Delay(1000);
        }

        throw new TimeoutException($"Aucun e-mail « {subject} » pour {to} dans Mailpit (l’Outbox part toutes les 15 secondes).");
    }

    /// <summary>Connexion du super administrateur et second facteur (activation la première fois, sinon code de /dev/otp).</summary>
    private static async Task<IPage> AdminAsync(IBrowser browser)
    {
        var admin = await NewPersonAsync(browser);
        await admin.GotoAsync(Url("/connexion"));
        await admin.GetByLabel("Numéro").FillAsync(AdminPhone);
        await admin.GetByRole(AriaRole.Button, new() { Name = "Continuer avec WhatsApp" }).ClickAsync();
        var loginCode = (await admin.Locator(".code").First.TextContentAsync())!.Trim();
        using (var sent = await WhatsAppSimulator.SendAsync(AdminPhone, $"Joignable : mon code est {loginCode}"))
        {
            Assert.True(sent.IsSuccessStatusCode);
        }

        await admin.WaitForURLAsync(Url("/"));
        await admin.GotoAsync(Url("/admin"));
        await admin.WaitForURLAsync(new Regex("/compte/second-facteur"));

        if (await admin.GetByRole(AriaRole.Heading, new() { Name = "Activer le second facteur" }).CountAsync() > 0)
        {
            await CheckScreenAsync(admin, "Activation du second facteur");
            var secret = (await admin.Locator("[data-testid=totp-secret]").TextContentAsync())!.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
            await admin.GetByLabel("Code à 6 chiffres").FillAsync(new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp());
            await admin.GetByRole(AriaRole.Button, new() { Name = "Activer" }).ClickAsync();
            await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Codes de secours" })).ToBeVisibleAsync();
            await admin.GetByRole(AriaRole.Link, new() { Name = "J’ai rangé mes codes, continuer" }).ClickAsync();
        }
        else
        {
            // Second facteur déjà activé (base de développement conservée) : code simulé de /dev/otp.
            var otp = await NewPersonAsync(browser);
            await otp.GotoAsync(Url("/dev/otp"));
            var row = otp.Locator("li.list-item").Filter(new() { HasText = AdminPhone });
            var code = (await row.Locator("[data-testid=otp-code]").TextContentAsync())!.Trim();
            await otp.Context.CloseAsync();
            await admin.GetByLabel("Code de l’application d’authentification").FillAsync(code);
            await admin.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        }

        try
        {
            await admin.WaitForURLAsync(Url("/admin"));
        }
        catch (PlaywrightException)
        {
            if (Environment.GetEnvironmentVariable("JOIGNABLE_E2E_SCREENSHOTS") is { Length: > 0 } dir)
            {
                await admin.ScreenshotAsync(new() { Path = Path.Combine(dir, "admin-echec.png"), FullPage = true });
            }

            throw new TimeoutException($"Administration non atteinte ; page : {admin.Url}");
        }

        return admin;
    }

    [E2EFact]
    public async Task ParcoursComplet_TitulaireProchesDemandeurModeration()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("JOIGNABLE_E2E_CHROMIUM") });
        var holderPhone = NewPhone();
        var josephPhone = NewPhone();
        var aichaPhone = NewPhone();
        var danielPhone = NewPhone();
        var holderEmail = $"marie-{Guid.NewGuid():N}@exemple.test";

        // 1. Marie s’inscrit et vérifie son e-mail.
        var marie = await NewPersonAsync(browser);
        await marie.GotoAsync(Url("/inscription"));
        await CheckScreenAsync(marie, "Inscription");
        if (await marie.GetByLabel("Code d’invitation").CountAsync() > 0)
        {
            var invite = NextInvite();
            Assert.False(invite is null, "Inscription fermée : lancer avec Features__RegistrationOpen=true ou JOIGNABLE_E2E_INVITE_CODES.");
            await marie.GetByLabel("Code d’invitation").FillAsync(invite!);
        }

        await marie.GetByLabel("Numéro").FillAsync(holderPhone);
        await marie.GetByLabel("Prénom", new() { Exact = true }).FillAsync("Marie");
        await marie.GetByLabel("Nom", new() { Exact = true }).FillAsync("Ngo");
        await marie.GetByLabel("E-mail").FillAsync(holderEmail);
        await marie.GetByLabel("Afficher mon prénom sur ma page publique").CheckAsync();
        await marie.GetByLabel("J’ai lu et j’accepte").CheckAsync();
        await marie.GetByRole(AriaRole.Button, new() { Name = "Vérifier avec WhatsApp" }).ClickAsync();
        await CheckScreenAsync(marie, "Attente WhatsApp");
        await SendWhatsAppAndWaitAsync(marie, holderPhone, "/profil");
        await Assertions.Expect(marie.GetByRole(AriaRole.Heading, new() { Name = "Bonjour Marie" })).ToBeVisibleAsync();
        await CheckScreenAsync(marie, "Mon profil");

        var verification = await WaitForEmailTextAsync(holderEmail, "vérifiez votre adresse");
        await marie.GotoAsync(VerifyLink().Match(verification).Value);
        await Assertions.Expect(marie.GetByRole(AriaRole.Heading, new() { Name = "Adresse vérifiée" })).ToBeVisibleAsync();

        // 2. Marie ajoute deux proches.
        async Task<string> AddRelationAsync(string firstName, string lastName, string phone)
        {
            await marie.GotoAsync(Url("/proches/ajouter"));
            await marie.GetByLabel("Prénom", new() { Exact = true }).FillAsync(firstName);
            await marie.GetByLabel("Nom", new() { Exact = true }).FillAsync(lastName);
            await marie.GetByLabel("Numéro WhatsApp").FillAsync(phone);
            await marie.GetByLabel("Frère ou sœur", new() { Exact = true }).CheckAsync();
            await marie.GetByRole(AriaRole.Button, new() { Name = "Envoyer l’invitation par WhatsApp" }).ClickAsync();
            await Assertions.Expect(marie.Locator("[data-testid=invite-url]")).ToBeVisibleAsync();
            return (await marie.Locator("[data-testid=invite-url]").TextContentAsync())!.Trim();
        }

        await marie.GotoAsync(Url("/proches/ajouter"));
        await CheckScreenAsync(marie, "Ajouter un proche");
        var josephInvite = await AddRelationAsync("Joseph", "Ngo", josephPhone);
        await CheckScreenAsync(marie, "Invitation");
        var aichaInvite = await AddRelationAsync("Aïcha", "Mbarga", aichaPhone);

        // 3. Joseph accepte par WhatsApp ; Aïcha, sans WhatsApp, par SMS.
        var joseph = await NewPersonAsync(browser);
        await joseph.GotoAsync(josephInvite);
        await CheckScreenAsync(joseph, "Invitation du proche");
        await joseph.GetByLabel("J’ai lu et j’accepte d’être contacté").CheckAsync();
        await joseph.GetByRole(AriaRole.Button, new() { Name = "Accepter et confirmer sur WhatsApp" }).ClickAsync();
        var josephCode = (await joseph.Locator(".code").First.TextContentAsync())!.Trim();
        using (var sent = await WhatsAppSimulator.SendAsync(josephPhone, $"Joignable : mon code est {josephCode}"))
        {
            Assert.True(sent.IsSuccessStatusCode);
        }

        await Assertions.Expect(joseph.GetByRole(AriaRole.Heading, new() { Name = "Merci, c’est confirmé" })).ToBeVisibleAsync(new() { Timeout = 15_000 });

        var aicha = await NewPersonAsync(browser);
        await aicha.GotoAsync(aichaInvite);
        await aicha.GetByLabel("J’ai lu et j’accepte d’être contacté").CheckAsync();
        await aicha.GetByRole(AriaRole.Button, new() { Name = "Accepter et confirmer sur WhatsApp" }).ClickAsync();
        await aicha.GetByRole(AriaRole.Button, new() { Name = "Pas de WhatsApp ? Recevoir un code par SMS" }).ClickAsync();
        await aicha.GetByLabel("Code reçu par SMS").FillAsync(await LastSmsCodeAsync(browser, aichaPhone));
        await aicha.GetByRole(AriaRole.Button, new() { Name = "Valider le code" }).ClickAsync();
        await Assertions.Expect(aicha.GetByRole(AriaRole.Heading, new() { Name = "Merci, c’est confirmé" })).ToBeVisibleAsync();

        await marie.GotoAsync(Url("/profil"));
        await Assertions.Expect(marie.Locator(".status--ok")).ToHaveCountAsync(2);
        var shortCode = (await marie.Locator("[data-testid=short-code]").TextContentAsync())!.Trim();

        // 4. Daniel tape le code de Marie, crée son compte de demandeur et envoie sa pièce d’identité.
        var daniel = await NewPersonAsync(browser);
        await daniel.GotoAsync(Url($"/c/{shortCode}"));
        await Assertions.Expect(daniel.GetByText("Vous avez scanné le code de Marie.", new() { Exact = false })).ToBeVisibleAsync();
        await CheckScreenAsync(daniel, "Page publique");
        var publicUrl = daniel.Url;
        await daniel.GetByRole(AriaRole.Link, new() { Name = "Je suis un particulier" }).ClickAsync();
        await daniel.GetByLabel("Numéro").FillAsync(danielPhone);
        await daniel.GetByRole(AriaRole.Button, new() { Name = "Continuer avec WhatsApp" }).ClickAsync();
        await SendWhatsAppAndWaitAsync(daniel, danielPhone, "/verification-identite");
        await CheckScreenAsync(daniel, "Vérification d’identité");
        await daniel.GetByLabel("Prénom", new() { Exact = true }).FillAsync("Daniel");
        await daniel.GetByLabel("Nom", new() { Exact = true }).FillAsync("Fouda");
        var photo = Convert.FromBase64String(IdentityPhotoBase64);
        await daniel.GetByLabel("Pièce d’identité (photo)").SetInputFilesAsync(new FilePayload { Name = "cni.png", MimeType = "image/png", Buffer = photo });
        await daniel.GetByLabel("Selfie de contrôle").SetInputFilesAsync(new FilePayload { Name = "selfie.png", MimeType = "image/png", Buffer = photo });
        await daniel.GetByRole(AriaRole.Button, new() { Name = "Envoyer pour vérification" }).ClickAsync();
        await Assertions.Expect(daniel.GetByText("En cours d’examen")).ToBeVisibleAsync();

        // 5. Le super administrateur approuve l’identité.
        var admin = await AdminAsync(browser);
        await CheckScreenAsync(admin, "Administration");
        await admin.GotoAsync(Url("/admin/identites"));
        await admin.Locator("li.list-item").Filter(new() { HasText = "Daniel Fouda" }).Last.GetByRole(AriaRole.Link, new() { Name = "Examiner" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Img, new() { Name = "Pièce d’identité de Daniel Fouda" })).ToBeVisibleAsync();
        await CheckScreenAsync(admin, "Examen d’une pièce");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Approuver" }).ClickAsync();
        await admin.WaitForURLAsync(Url("/admin/identites"));

        // 6. Daniel fait sa demande : Joseph d’abord, puis Aïcha après « pas de réponse ».
        await daniel.GotoAsync(publicUrl);
        await daniel.GetByRole(AriaRole.Link, new() { Name = "Je suis un particulier" }).ClickAsync();
        await Assertions.Expect(daniel.GetByRole(AriaRole.Heading, new() { Name = "Pourquoi cherchez-vous Marie ?" })).ToBeVisibleAsync();
        await CheckScreenAsync(daniel, "Demande d’accès");
        await daniel.GetByLabel("Urgence médicale", new() { Exact = true }).CheckAsync();
        await daniel.GetByLabel("Expliquez la situation").FillAsync("Marie a fait un malaise au marché, elle est conduite à l’hôpital.");
        await daniel.GetByLabel("Je déclare sur l’honneur").CheckAsync();
        await daniel.GetByRole(AriaRole.Button, new() { Name = "Voir le contact prioritaire" }).ClickAsync();
        Assert.Equal(josephPhone, (await RevealedPhoneAsync(daniel)));
        await CheckScreenAsync(daniel, "Contact prioritaire");
        await daniel.GetByLabel("Ce contact ne répond pas.").CheckAsync();
        await daniel.GetByRole(AriaRole.Button, new() { Name = "Pas de réponse ? Voir le contact suivant" }).ClickAsync();
        await Assertions.Expect(daniel.GetByText("Aïcha Mbarga")).ToBeVisibleAsync();
        Assert.Equal(aichaPhone, await RevealedPhoneAsync(daniel));

        // 7. Marie est prévenue par e-mail, voit le journal et signale un abus.
        Assert.Contains("Une personne vérifiée a consulté", await WaitForEmailTextAsync(holderEmail, "un accès a eu lieu"), StringComparison.Ordinal);
        await marie.GotoAsync(Url("/journal"));
        await Assertions.Expect(marie.GetByText("Daniel Fouda").First).ToBeVisibleAsync();
        await Assertions.Expect(marie.GetByText("Contact consulté : Joseph Ngo.")).ToBeVisibleAsync();
        await CheckScreenAsync(marie, "Journal d’accès");
        await marie.GetByRole(AriaRole.Link, new() { Name = "Signaler un abus" }).First.ClickAsync();
        await marie.GetByLabel("Ce qui s’est passé").FillAsync("Je n’ai jamais fait de malaise : ce motif est inventé.");
        await marie.GetByRole(AriaRole.Button, new() { Name = "Envoyer le signalement" }).ClickAsync();
        await Assertions.Expect(marie.GetByText("Votre signalement est enregistré", new() { Exact = false })).ToBeVisibleAsync();

        // 8. La modération instruit le signalement : fondé, avertissement.
        await admin.GotoAsync(Url("/admin/signalements"));
        await admin.GetByRole(AriaRole.Link, new() { Name = "Instruire" }).Last.ClickAsync();
        await Assertions.Expect(admin.GetByText("Daniel Fouda", new() { Exact = false })).ToBeVisibleAsync();
        await CheckScreenAsync(admin, "Instruction d’un signalement");
        await admin.GetByLabel("Fondé", new() { Exact = true }).CheckAsync();
        await admin.GetByLabel("Avertissement", new() { Exact = true }).CheckAsync();
        await admin.GetByLabel("Motivation").FillAsync("Motif contesté par la titulaire ; premier manquement.");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la décision" }).ClickAsync();
        await admin.WaitForURLAsync(Url("/admin/signalements"));

        await marie.GotoAsync(Url("/journal"));
        await Assertions.Expect(marie.GetByText("Votre signalement a été jugé fondé", new() { Exact = false })).ToBeVisibleAsync();
    }

    private static async Task<string> RevealedPhoneAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("[data-testid=revealed-phone]")).ToBeVisibleAsync();
        return (await page.Locator("[data-testid=revealed-phone]").TextContentAsync())!.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
    }

    [GeneratedRegex("votre code est ([0-9]{6})")]
    private static partial Regex SmsCode();

    [GeneratedRegex("https?://[^\\s]+/email/verifier/[A-Za-z0-9_-]+")]
    private static partial Regex VerifyLink();
}
