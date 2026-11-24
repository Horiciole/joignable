using System.Globalization;
using Joignable.Application.Abstractions;
using Joignable.Application.Invites;

namespace Joignable.Web.Commands;

/// <summary>
/// Commandes d’administration lancées avec le même exécutable que l’application, par exemple
/// <c>docker compose run --rm app invitations creer --nombre 20 --jours 30</c>
/// ou <c>docker compose run --rm app email tester boite@exemple.org</c>.
/// Elles utilisent la configuration et les secrets de l’application, puis s’arrêtent.
/// </summary>
internal static class AdminCommands
{
    public static bool IsCommand(string[] args) => args is ["invitations", ..] or ["email", ..] or ["admin", ..];

    /// <summary>Exécute la commande et renvoie le code de sortie du processus.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (args is ["admin", ..])
        {
            return await PrintPhoneHashAsync(services, args, output, error);
        }

        if (args is ["email", ..])
        {
            return await SendTestEmailAsync(services, args, error);
        }

        if (args is not ["invitations", "creer", .. var options])
        {
            await error.WriteLineAsync(Usage);
            return 2;
        }

        if (!TryReadInt(options, "--nombre", 1, out var count)
            || !TryReadInt(options, "--jours", 30, out var days)
            || count is < 1 or > PilotInviteService.MaxBatchSize
            || days is < 1 or > 365)
        {
            await error.WriteLineAsync(Usage);
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var invites = scope.ServiceProvider.GetRequiredService<PilotInviteService>();
        var codes = await invites.CreateBatchAsync(count, TimeSpan.FromDays(days), createdBy: null);

        // Sortie standard uniquement : les codes ne passent jamais par les journaux.
        foreach (var code in codes)
        {
            await output.WriteLineAsync(code);
        }

        await error.WriteLineAsync(string.Create(
            CultureInfo.GetCultureInfo("fr"),
            $"{codes.Count} code(s) créé(s), valables {days} jour(s). Ils ne seront plus jamais affichés."));
        return 0;
    }

    /// <summary>
    /// Empreinte d’un numéro pour <c>Admin:SuperAdminPhoneHashes</c> (JOI-040) : le numéro n’est jamais écrit
    /// dans la configuration. Dépend de <c>Crypto:LookupKey</c> : à lancer sur le serveur visé.
    /// </summary>
    private static async Task<int> PrintPhoneHashAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        if (args is not ["admin", "empreinte", var input]
            || !services.GetRequiredService<IPhoneNormalizer>().TryNormalize(input, out var phone))
        {
            await error.WriteLineAsync(Usage);
            return 2;
        }

        await output.WriteLineAsync(Convert.ToBase64String(services.GetRequiredService<ILookupHasher>().Hash(phone)));
        await error.WriteLineAsync("À mettre dans SUPER_ADMIN_PHONE_HASH (ou SUPER_ADMIN_BACKUP_PHONE_HASH) du fichier .env.");
        return 0;
    }

    /// <summary>E-mail d’essai (JOI-005) : vérifie la configuration SMTP et la délivrabilité.</summary>
    private static async Task<int> SendTestEmailAsync(IServiceProvider services, string[] args, TextWriter error)
    {
        if (args is not ["email", "tester", var recipient] || !recipient.Contains('@', StringComparison.Ordinal))
        {
            await error.WriteLineAsync(Usage);
            return 2;
        }

        var sender = services.GetRequiredService<IEmailSender>();
        if (sender.GetType().Name.StartsWith("Null", StringComparison.Ordinal))
        {
            await error.WriteLineAsync("SMTP non configuré (Smtp:Host vide) : aucun e-mail n’est envoyé.");
            return 1;
        }

        try
        {
            await sender.SendAsync(
                new EmailMessage(
                    recipient,
                    "Joignable : e-mail d’essai",
                    "Cet e-mail confirme que Joignable peut envoyer des messages. Vous n’avez rien à faire.",
                    "<p>Cet e-mail confirme que Joignable peut envoyer des messages. Vous n’avez rien à faire.</p>"),
                CancellationToken.None);
        }
        catch (EmailDeliveryException ex)
        {
            await error.WriteLineAsync(ex.Message);
            return 1;
        }

        await error.WriteLineAsync("E-mail d’essai envoyé : vérifiez qu’il arrive en boîte de réception, pas en indésirables.");
        return 0;
    }

    private const string Usage =
        "Usage : invitations creer [--nombre N (1 à 500, défaut 1)] [--jours J (1 à 365, défaut 30)]\n" +
        "        email tester <adresse>\n" +
        "        admin empreinte <numéro>";

    private static bool TryReadInt(string[] options, string name, int defaultValue, out int value)
    {
        var index = Array.IndexOf(options, name);
        if (index < 0)
        {
            value = defaultValue;
            return true;
        }

        value = 0;
        return index + 1 < options.Length
            && int.TryParse(options[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
