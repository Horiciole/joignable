using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Joignable.Infrastructure.Jobs;

/// <summary>
/// Verrou consultatif PostgreSQL de session, sur une connexion à part : une tâche ne tourne que sur une
/// instance à la fois (spécifications §10). Si l’instance tombe, la connexion se ferme et le verrou est
/// rendu par PostgreSQL.
/// </summary>
public sealed class PostgresJobLock(JoignableDbContext db)
{
    /// <summary>Renvoie le verrou tenu (à libérer par <c>DisposeAsync</c>), ou <c>null</c> s’il est déjà pris.</summary>
    public async Task<IAsyncDisposable?> TryAcquireAsync(long key, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock($1)", connection);
            command.Parameters.AddWithValue(key);
            if (await command.ExecuteScalarAsync(cancellationToken) is true)
            {
                return new Held(connection, key);
            }
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        await connection.DisposeAsync();
        return null;
    }

    private sealed class Held(NpgsqlConnection connection, long key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
                command.Parameters.AddWithValue(key);
                await command.ExecuteScalarAsync();
            }
            finally
            {
                // Fermer la connexion rend aussi le verrou, même si le déverrouillage a échoué.
                await connection.DisposeAsync();
            }
        }
    }
}
