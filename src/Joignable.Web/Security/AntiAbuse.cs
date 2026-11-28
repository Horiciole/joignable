using System.Net;
using Joignable.Web.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Security;

/// <summary>Réglages du captcha (section <c>Captcha</c>, JOI-043).</summary>
public sealed class CaptchaOptions
{
    public const string SectionName = "Captcha";

    /// <summary><c>Simulated</c> (développement : case à cocher), ou <c>None</c> : au-delà du seuil, plus de recherche ce jour-là.</summary>
    public string Provider { get; set; } = "None";

    /// <summary>Codes introuvables par jour et par adresse avant d’exiger le captcha (spécifications §10 : 100).</summary>
    public int NotFoundThreshold { get; set; } = 100;
}

/// <summary>
/// Captcha respectueux de la vie privée, déclenché seulement au-delà des seuils (JOI-043). Le prestataire réel reste à
/// choisir ; en développement, un captcha simulé (case « Je ne suis pas un robot ») permet de tester le parcours.
/// </summary>
public sealed class CaptchaGate(IMemoryCache cache, IOptionsSnapshot<CaptchaOptions> options, TimeProvider time)
{
    public const string SimulatedField = "captcha";
    public const string SimulatedValue = "simulated-pass";

    private CaptchaOptions Settings => options.Value;

    public bool Required(IPAddress? address) => Count(address) >= Settings.NotFoundThreshold;

    public bool CanSolve => Settings.Provider == "Simulated";

    /// <summary>Vrai si le captcha soumis est valable ; remet alors le compteur à zéro.</summary>
    public bool TrySolve(IPAddress? address, string? value)
    {
        if (!CanSolve || value != SimulatedValue)
        {
            return false;
        }

        cache.Remove(Key(address));
        return true;
    }

    public void RecordNotFound(IPAddress? address)
    {
        var key = Key(address);
        var counter = cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpiration = time.GetUtcNow().Date.AddDays(1);
            return new int[1];
        })!;
        Interlocked.Increment(ref counter[0]);
    }

    private int Count(IPAddress? address) => cache.TryGetValue(Key(address), out int[]? counter) ? counter![0] : 0;

    private static string Key(IPAddress? address) => $"code-not-found:{address?.ToString() ?? "inconnu"}";
}

/// <summary>
/// Interrupteur <c>ReadOnlyMode</c> (spécifications §11) : en cas d’incident, toute écriture est refusée avec un message
/// clair (503) ; la lecture, la déconnexion et la santé restent possibles. Le webhook WhatsApp répond aussi 503 : Meta
/// renvoie les messages plus tard.
/// </summary>
public sealed class ReadOnlyModeMiddleware(RequestDelegate next, IOptionsMonitor<FeatureOptions> features)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!features.CurrentValue.ReadOnlyMode || HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
            || context.Request.Path.StartsWithSegments("/deconnexion"))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.RetryAfter = "600";
        if (context.Request.Path.StartsWithSegments("/webhooks"))
        {
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(
            "<!doctype html><html lang=\"fr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
            "<title>Lecture seule · joignable</title><link rel=\"stylesheet\" href=\"/css/site.css\"></head><body><main class=\"page\"><section class=\"stack\">" +
            "<h1>Joignable est momentanément en lecture seule</h1>" +
            "<p class=\"lead\">Pendant une intervention technique, aucune modification n’est possible. Vous pouvez consulter vos informations ; réessayez dans quelques minutes.</p>" +
            "<p class=\"help\">Joignable n’est pas un service d’urgence officiel : en cas de danger immédiat, appelez les secours.</p>" +
            "</section></main></body></html>");
    }
}
