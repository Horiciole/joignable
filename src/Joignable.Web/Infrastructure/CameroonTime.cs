namespace Joignable.Web.Infrastructure;

/// <summary>Les heures sont stockées en UTC et affichées en heure du Cameroun (UTC+1, sans heure d’été).</summary>
public static class CameroonTime
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public static DateTimeOffset ToLocal(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone);

    private static TimeZoneInfo FindZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Douala");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("WAT", TimeSpan.FromHours(1), "Heure du Cameroun", "WAT");
        }
    }
}
