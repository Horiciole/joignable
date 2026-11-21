namespace Joignable.Application.Abstractions;

/// <summary>Horloge injectable. Toutes les heures sont en UTC (affichage en heure du Cameroun).</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
