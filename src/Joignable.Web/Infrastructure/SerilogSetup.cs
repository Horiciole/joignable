using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Joignable.Web.Infrastructure;

internal static class SerilogSetup
{
    public static Logger CreateBootstrapLogger() => new LoggerConfiguration()
        .MinimumLevel.Information()
        .Enrich.With<SensitivePropertyMasker>()
        .WriteTo.Console(new RenderedCompactJsonFormatter())
        .CreateLogger();

    public static void Configure(LoggerConfiguration logger, IConfiguration configuration, IServiceProvider services)
    {
        logger
            .ReadFrom.Configuration(configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.With<SensitivePropertyMasker>()
            .WriteTo.Console(new RenderedCompactJsonFormatter());
    }
}

/// <summary>
/// Masque toute propriété de journal nommée comme un numéro ou un e-mail
/// (spécifications §8, « Journaux techniques »). Filet de sécurité : le code ne doit de toute
/// façon jamais journaliser de coordonnées.
/// </summary>
internal sealed class SensitivePropertyMasker : ILogEventEnricher
{
    private static readonly string[] SensitiveFragments =
        ["phone", "telephone", "téléphone", "numero", "numéro", "email", "mail", "e164", "msisdn"];

    private static readonly LogEventPropertyValue Masked = new ScalarValue("***");

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);

        List<string>? toMask = null;
        foreach (var name in logEvent.Properties.Keys)
        {
            if (IsSensitive(name))
            {
                (toMask ??= []).Add(name);
            }
        }

        if (toMask is null)
        {
            return;
        }

        foreach (var name in toMask)
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty(name, Masked));
        }
    }

    internal static bool IsSensitive(string propertyName) =>
        SensitiveFragments.Any(f => propertyName.Contains(f, StringComparison.OrdinalIgnoreCase));
}
