using System.Security.Claims;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Domain.Users;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace Joignable.Web.Account;

/// <summary>
/// Durée de session selon le rôle (spécifications §5). Avec plusieurs rôles, la règle la plus stricte
/// s’applique : super administrateur, puis demandeur, puis titulaire.
/// </summary>
public static class SessionPolicy
{
    public static readonly TimeSpan Holder = TimeSpan.FromDays(30);
    public static readonly TimeSpan Requester = TimeSpan.FromHours(12);
    public static readonly TimeSpan SuperAdmin = TimeSpan.FromHours(2);

    public static (TimeSpan Lifetime, bool Sliding) For(IEnumerable<UserRole> roles)
    {
        var set = roles.ToHashSet();
        if (set.Contains(UserRole.SuperAdmin))
        {
            return (SuperAdmin, false);
        }

        if (set.Contains(UserRole.Requester) || set.Contains(UserRole.OrgAgent) || !set.Contains(UserRole.Holder))
        {
            return (Requester, false);
        }

        return (Holder, true);
    }
}

/// <summary>Ouverture et fermeture de session par cookie.</summary>
public sealed class SessionSignIn(TimeProvider time, Microsoft.Extensions.Options.IOptionsMonitor<Joignable.Infrastructure.Security.AdminOptions> admin)
{
    /// <summary>
    /// Ouvre (ou réémet) la session. <paramref name="secondFactorAt"/> : moment où le second facteur vient
    /// d’être validé. <paramref name="keepExpiresUtc"/> : échéance de la session en cours, conservée pour ne
    /// pas repousser une durée absolue.
    /// </summary>
    public async Task SignInAsync(HttpContext context, User user, DateTimeOffset? secondFactorAt = null, DateTimeOffset? keepExpiresUtc = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(user);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JoignableClaims.SecurityStamp, user.SecurityStamp),
        };
        claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, r.Role.ToString())));
        // Développement seulement (Admin:RequireSecondFactor=false) : pas de second facteur pour l’administration.
        if (secondFactorAt is null && !admin.CurrentValue.RequireSecondFactor && user.HasRole(UserRole.SuperAdmin))
        {
            secondFactorAt = time.GetUtcNow();
        }

        if (secondFactorAt is { } at)
        {
            claims.Add(new Claim(JoignableClaims.SecondFactor, at.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

        var (lifetime, sliding) = SessionPolicy.For(user.Roles.Select(r => r.Role));
        var now = time.GetUtcNow();
        var properties = new AuthenticationProperties
        {
            IsPersistent = true,
            IssuedUtc = now,
            ExpiresUtc = keepExpiresUtc is { } keep && keep < now + lifetime ? keep : now + lifetime,
            // Faux : le gestionnaire de cookies ne prolonge jamais la session (durée absolue).
            AllowRefresh = sliding,
        };

        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
    }

    public static Task SignOutAsync(HttpContext context) =>
        context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}

/// <summary>
/// Contrôle de chaque requête authentifiée (spécifications §5) : l’empreinte de sécurité de la session
/// doit être celle du compte, et le compte actif. L’état du compte est gardé une minute en cache.
/// </summary>
public sealed partial class SessionValidator(IMemoryCache cache, ILogger<SessionValidator> logger) : IUserSessionInvalidator
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

    private sealed record AccountState(string SecurityStamp, UserStatus Status);

    public void Invalidate(Guid userId) => cache.Remove(Key(userId));

    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || principal.FindFirstValue(JoignableClaims.SecurityStamp) is not { Length: > 0 } stamp)
        {
            await RejectAsync(context, "session incomplète");
            return;
        }

        var state = await cache.GetOrCreateAsync(Key(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            var user = await context.HttpContext.RequestServices.GetRequiredService<IUserRepository>()
                .FindByIdAsync(userId, context.HttpContext.RequestAborted);
            return user is null ? null : new AccountState(user.SecurityStamp, user.Status);
        });

        if (state is null || state.Status != UserStatus.Active
            || !string.Equals(state.SecurityStamp, stamp, StringComparison.Ordinal))
        {
            await RejectAsync(context, state is null ? "compte supprimé" : state.Status != UserStatus.Active ? "compte suspendu" : "sessions coupées");
        }
    }

    private async Task RejectAsync(CookieValidatePrincipalContext context, string reason)
    {
        LogRejected(logger, reason);
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static string Key(Guid userId) => $"session:{userId:N}";

    [LoggerMessage(Level = LogLevel.Information, Message = "Session refusée : {Reason}")]
    private static partial void LogRejected(ILogger logger, string reason);
}
