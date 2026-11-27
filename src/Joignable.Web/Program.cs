using Joignable.Infrastructure;
using Joignable.Web.Commands;
using Joignable.Web.Infrastructure;
using Joignable.Web.Legal;
using Serilog;

Log.Logger = SerilogSetup.CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Secrets Docker : un fichier par clé, « __ » séparant les niveaux (ex. Crypto__Pepper).
    builder.Configuration.AddKeyPerFile(
        builder.Configuration["SecretsDirectory"] ?? "/run/secrets", optional: true, reloadOnChange: false);

    // Un journal propre à l’hôte (preserveStaticLogger) : le journal statique reste celui de démarrage,
    // et plusieurs hôtes dans un même processus (tests) n’écrivent pas dans le puits les uns des autres.
    builder.Host.UseSerilog(
        (context, services, configuration) => SerilogSetup.Configure(configuration, context.Configuration, services),
        preserveStaticLogger: true);

    builder.Services.AddJoignableInfrastructure(builder.Configuration);
    builder.Services.AddJoignableWeb(builder.Configuration, builder.Environment);

    var app = builder.Build();

    if (AdminCommands.IsCommand(args))
    {
        Environment.ExitCode = await AdminCommands.RunAsync(app.Services, args, Console.Out, Console.Error);
        return;
    }

    await app.ApplyMigrationsIfConfiguredAsync();
    await app.PublishConsentDocumentsAsync();
    app.UseJoignablePipeline();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "L’application s’est arrêtée de façon inattendue");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Point d’entrée, exposé pour <c>WebApplicationFactory</c> dans les tests d’intégration.</summary>
public partial class Program;
