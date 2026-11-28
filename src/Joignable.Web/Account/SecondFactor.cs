using System.Globalization;
using System.Net;
using System.Security.Claims;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Security;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Account;

/// <summary>Super administrateur sans second facteur validé : envoyé vers la saisie du code plutôt que vers « accès refusé ».</summary>
public static class SecondFactorRedirect
{
    public const string Path = "/compte/second-facteur";

    public static Task OnAccessDeniedAsync(RedirectContext<CookieAuthenticationOptions> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var user = context.HttpContext.User;
        var target = user.IsInRole(nameof(UserRole.SuperAdmin)) && !user.HasClaim(c => c.Type == JoignableClaims.SecondFactor)
            ? $"{Path}?retour={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}"
            : "/erreur/403";
        context.Response.Redirect(target);
        return Task.CompletedTask;
    }

    /// <summary>Le second facteur a-t-il été validé il y a moins de <paramref name="maxAge"/> ?</summary>
    public static bool IsRecent(ClaimsPrincipal user, DateTimeOffset now, TimeSpan maxAge)
    {
        ArgumentNullException.ThrowIfNull(user);
        return long.TryParse(user.FindFirstValue(JoignableClaims.SecondFactor), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && now - DateTimeOffset.FromUnixTimeSeconds(seconds) <= maxAge;
    }
}

/// <summary>
/// Action sensible (consultation de coordonnées, sanctions) : exige un second facteur validé depuis moins de
/// 15 minutes, sinon renvoie vers la saisie du code puis revient ici.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireRecentSecondFactorAttribute : Attribute, IAsyncPageFilter
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var services = context.HttpContext.RequestServices;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        if (services.GetRequiredService<IOptionsMonitor<AdminOptions>>().CurrentValue.RequireSecondFactor
            && !SecondFactorRedirect.IsRecent(context.HttpContext.User, now, MaxAge))
        {
            var request = context.HttpContext.Request;
            context.Result = new RedirectResult(
                $"{SecondFactorRedirect.Path}?retour={Uri.EscapeDataString(request.Path + request.QueryString)}&recent=1");
            return;
        }

        await next();
    }
}

/// <summary>Liste blanche facultative d’adresses pour l’administration (<c>Admin:AllowedNetworks</c>) : ailleurs, 404.</summary>
public sealed class AdminNetworkFilter(RequestDelegate next, IOptionsMonitor<AdminOptions> options)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var networks = options.CurrentValue.AllowedNetworks.Where(n => !string.IsNullOrWhiteSpace(n)).ToArray();
        var path = context.Request.Path;
        if (networks.Length > 0
            && (path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase)
                || path.StartsWithSegments(SecondFactorRedirect.Path, StringComparison.OrdinalIgnoreCase))
            && !Allowed(context.Connection.RemoteIpAddress, networks))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        return next(context);
    }

    private static bool Allowed(IPAddress? address, string[] networks)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return networks.Any(n => System.Net.IPNetwork.Parse(n).Contains(address));
    }
}

/// <summary>Échéance de la session en cours, pour la conserver quand on la réémet.</summary>
public static class SessionInfo
{
    public static async Task<DateTimeOffset?> CurrentExpiresUtcAsync(HttpContext context)
    {
        var result = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return result.Properties?.ExpiresUtc;
    }
}
