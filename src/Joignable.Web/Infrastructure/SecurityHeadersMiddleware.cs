namespace Joignable.Web.Infrastructure;

/// <summary>
/// En-têtes de sécurité (spécifications §10) : CSP stricte sans script ni style en ligne,
/// pas de référent (les jetons sont dans les URL), pas d’intégration dans un cadre.
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    internal const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "font-src 'self'; connect-src 'self'; manifest-src 'self'; worker-src 'self'; " +
        "object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    public Task InvokeAsync(HttpContext context)
    {
        // Le chemin est lu maintenant : une page d’erreur ré-exécutée le remplacerait ensuite.
        var path = context.Request.Path;
        // La caméra n’est permise que sur la page d’envoi de la pièce d’identité (JOI-030).
        var camera = path.StartsWithSegments("/verification-identite") ? "camera=(self)" : "camera=()";
        var isTokenPage = path.StartsWithSegments("/p") || path.StartsWithSegments("/i") || path.StartsWithSegments("/c") || path.StartsWithSegments("/invitation");

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = $"{camera}, microphone=(), geolocation=(), payment=(), usb=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // Pages par jeton : jamais indexées, jamais mises en cache.
            if (isTokenPage)
            {
                headers["X-Robots-Tag"] = "noindex, nofollow";
                headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
