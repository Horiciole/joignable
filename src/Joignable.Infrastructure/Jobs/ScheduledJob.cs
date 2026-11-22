using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Jobs;

/// <summary>Réglages des tâches de fond (section <c>Jobs</c>).</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Faux dans les tests : les tâches sont alors lancées à la main par <c>RunOnceAsync</c>.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Socle des tâches planifiées (spécifications §10) : une exécution par intervalle, sous verrou
/// consultatif PostgreSQL (une seule instance à la fois), dans sa propre portée d’injection, avec
/// journalisation de la durée et des erreurs. Une erreur n’arrête pas la tâche : elle reprend au tour suivant.
/// </summary>
public abstract partial class ScheduledJob(IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger logger)
    : BackgroundService
{
    /// <summary>Nom affiché dans les journaux.</summary>
    public abstract string Name { get; }

    public abstract TimeSpan Interval { get; }

    /// <summary>Clé du verrou consultatif, unique par tâche.</summary>
    public abstract long LockKey { get; }

    /// <summary>Travail d’un passage, dans une portée neuve.</summary>
    protected abstract Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken);

    /// <summary>Un passage, sous verrou. Renvoie faux si une autre instance l’exécute déjà.</summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        await using var held = await scope.ServiceProvider.GetRequiredService<PostgresJobLock>()
            .TryAcquireAsync(LockKey, cancellationToken);
        if (held is null)
        {
            LogSkipped(logger, Name);
            return false;
        }

        await ExecuteOnceAsync(scope.ServiceProvider, cancellationToken);
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.CurrentValue.Enabled)
        {
            return;
        }

        // Laisse l’application finir de démarrer avant le premier passage.
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        using var timer = new PeriodicTimer(Interval);
        do
        {
            if (stoppingToken.IsCancellationRequested || !options.CurrentValue.Enabled)
            {
                continue;
            }

            var started = TimeProvider.System.GetTimestamp();
            try
            {
                if (await RunOnceAsync(stoppingToken))
                {
                    var elapsedMs = TimeProvider.System.GetElapsedTime(started).TotalMilliseconds;
                    LogRan(logger, Name, elapsedMs);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex, Name);
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Tâche {Job} terminée en {ElapsedMs} ms")]
    private static partial void LogRan(ILogger logger, string job, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Tâche {Job} déjà en cours sur une autre instance")]
    private static partial void LogSkipped(ILogger logger, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "Tâche {Job} en échec")]
    private static partial void LogFailed(ILogger logger, Exception exception, string job);
}
