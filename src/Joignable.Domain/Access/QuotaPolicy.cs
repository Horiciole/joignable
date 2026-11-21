namespace Joignable.Domain.Access;

/// <summary>Limites de demandes d’accès (valeurs de départ, à calibrer après le pilote).</summary>
public sealed record QuotaLimits
{
    public int RequestsPerDay { get; init; } = 5;
    public int RequestsPerDayNewAccount { get; init; } = 2;
    public TimeSpan NewAccountAge { get; init; } = TimeSpan.FromDays(7);
    public int DistinctProfilesPerHour { get; init; } = 3;
}

/// <summary>Consommation actuelle d’un demandeur, calculée par la couche Application.</summary>
public sealed record QuotaUsage(
    DateTimeOffset AccountCreatedAt,
    int RequestsLast24Hours,
    int DistinctProfilesLastHour);

public static class QuotaPolicy
{
    /// <summary>
    /// Vrai si une nouvelle demande dépasserait les quotas.
    /// <paramref name="isNewProfile"/> indique si le profil visé n’a pas encore été consulté dans l’heure.
    /// </summary>
    public static bool WouldExceed(QuotaUsage usage, QuotaLimits limits, DateTimeOffset now, bool isNewProfile)
    {
        ArgumentNullException.ThrowIfNull(usage);
        ArgumentNullException.ThrowIfNull(limits);

        var isNewAccount = now - usage.AccountCreatedAt < limits.NewAccountAge;
        var dailyLimit = isNewAccount ? limits.RequestsPerDayNewAccount : limits.RequestsPerDay;

        if (usage.RequestsLast24Hours >= dailyLimit)
        {
            return true;
        }

        return isNewProfile && usage.DistinctProfilesLastHour >= limits.DistinctProfilesPerHour;
    }
}
