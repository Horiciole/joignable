using Joignable.Application.Audit;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Joignable.Web.IntegrationTests;

/// <summary>Journaux à ajout seul et chaîne d’empreintes (JOI-035).</summary>
[Collection(WebFixtureGroup.Name)]
public sealed class AuditLogTests(JoignableFactory factory)
{
    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private static AccessLogRecord NewAccess(string ip = "203.0.113.7") => new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
        AccessAction.RevealOne, ip, "Mozilla/5.0 test");

    private async Task<long> AppendAccessAsync(AccessLogRecord? record = null)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAuditLog>().AppendAccessAsync(record ?? NewAccess());
    }

    private async Task<AuditChainReport> VerifyAsync(AuditJournal journal)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAuditChainVerifier>().VerifyAsync(journal);
    }

    [Theory]
    [InlineData("""UPDATE "AccessLog" SET "Action" = 'Relay'""")]
    [InlineData("""DELETE FROM "AccessLog" """)]
    [InlineData("""TRUNCATE "AccessLog" """)]
    [InlineData("""UPDATE "AdminAuditLog" SET "Reason" = 'modifié'""")]
    [InlineData("""DELETE FROM "AdminAuditLog" """)]
    public async Task RoleDeLApplication_NePeutNiModifierNiSupprimer(string sql)
    {
        await AppendAccessAsync();

        await using var connection = new NpgsqlConnection(factory.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task Ajouts_FormentUneChaineIntacte_MemeEnParallele()
    {
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => AppendAccessAsync()));

        await using (var scope = Services.CreateAsyncScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<IAuditLog>();
            await log.AppendAdminAsync(new(Guid.CreateVersion7(), "ContactViewed", "User", Guid.CreateVersion7().ToString(), "Réquisition"));
            await log.AppendAdminAsync(new(Guid.CreateVersion7(), "InviteCreated", "PilotInvite", null, null));
        }

        var access = await VerifyAsync(AuditJournal.AccessLog);
        Assert.True(access.IsIntact);
        Assert.True(access.RowsChecked >= 20);

        var admin = await VerifyAsync(AuditJournal.AdminAuditLog);
        Assert.True(admin.IsIntact);
        Assert.True(admin.RowsChecked >= 2);
    }

    [Fact]
    public async Task AdresseEtAppareil_StockesEnEmpreinte()
    {
        var id = await AppendAccessAsync(NewAccess("198.51.100.23"));

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
        var entry = await db.AccessLog.AsNoTracking().SingleAsync(e => e.Id == id);

        Assert.Equal(32, entry.IpHash?.Length);
        Assert.Equal(32, entry.DeviceHash?.Length);
        Assert.False(entry.IpHash.AsSpan().IndexOf("198.51.100.23"u8) >= 0);
    }

    [Fact]
    public async Task ModificationParUnSuperutilisateur_EstDetecteeParLaVerification()
    {
        // Ce test altère le journal : il utilise une collection à part pour ne pas gêner les autres.
        await using var isolated = new JoignableFactory();
        await isolated.InitializeAsync();
        _ = isolated.Server;

        long tampered;
        await using (var scope = isolated.Services.CreateAsyncScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<IAuditLog>();
            await log.AppendAccessAsync(NewAccess());
            tampered = await log.AppendAccessAsync(NewAccess());
            await log.AppendAccessAsync(NewAccess());
        }

        await using (var connection = new NpgsqlConnection(isolated.AdminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                $"""UPDATE "AccessLog" SET "Action" = 'Relay' WHERE "Id" = {tampered}""", connection);
            await command.ExecuteNonQueryAsync();
        }

        await using (var scope = isolated.Services.CreateAsyncScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<IAuditChainVerifier>()
                .VerifyAsync(AuditJournal.AccessLog);
            Assert.False(report.IsIntact);
            Assert.Equal(tampered, report.FirstBrokenId);
        }
    }
}
