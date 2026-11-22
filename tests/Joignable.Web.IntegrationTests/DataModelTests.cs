using System.Security.Cryptography;
using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Consents;
using Joignable.Domain.Enums;
using Joignable.Domain.Invites;
using Joignable.Domain.Verifications;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Joignable.Web.IntegrationTests;

/// <summary>Modèle de données socle (JOI-010) sur une vraie base PostgreSQL migrée.</summary>
[Collection(WebFixtureGroup.Name)]
public sealed class DataModelTests(JoignableFactory factory)
{
    private static int _sequence;

    // Numéros fictifs de la plage camerounaise, uniques par test.
    private static string NewPhone() => $"+2376{Interlocked.Increment(ref _sequence) + 90000000:D8}";

    private AsyncServiceScope Scope()
    {
        _ = factory.Server; // démarre l’application (et applique les migrations)
        return factory.Services.CreateAsyncScope();
    }

    [Fact]
    public async Task Utilisateur_EnregistreChiffreEtRetrouveParEmpreinte()
    {
        var phone = NewPhone();
        Guid id;
        await using (var scope = Scope())
        {
            var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
            var user = contacts.NewUser(phone);
            contacts.SetEmail(user, " Exemple@Exemple.TEST ");
            user.AddRole(UserRole.Holder);
            scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            id = user.Id;
        }

        await using (var scope = Scope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();

            var byPhone = await users.FindByPhoneAsync(phone);
            Assert.NotNull(byPhone);
            Assert.Equal(id, byPhone.Id);
            Assert.Equal(phone, contacts.ReadPhone(byPhone));
            Assert.Equal("exemple@exemple.test", contacts.ReadEmail(byPhone));
            Assert.True(byPhone.HasRole(UserRole.Holder));
            Assert.False(string.IsNullOrEmpty(byPhone.SecurityStamp));

            var byEmail = await users.FindByEmailAsync(EmailNormalizer.Normalize("exemple@exemple.test"));
            Assert.Equal(id, byEmail?.Id);

            // Le numéro en clair n’apparaît nulle part dans la ligne.
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            var raw = await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
            Assert.False(ContainsSequence(raw.PhoneEnc, System.Text.Encoding.UTF8.GetBytes(phone)));
        }
    }

    [Fact]
    public async Task PhoneEnc_CopieDUneLigneALAutre_NeSeDechiffrePas()
    {
        Guid victimId;
        await using (var scope = Scope())
        {
            var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var source = contacts.NewUser(NewPhone());
            var victim = contacts.NewUser(NewPhone());
            users.Add(source);
            users.Add(victim);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            victimId = victim.Id;

            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            await db.Database.ExecuteSqlAsync(
                $"""UPDATE "Users" SET "PhoneEnc" = (SELECT "PhoneEnc" FROM "Users" WHERE "Id" = {source.Id}) WHERE "Id" = {victim.Id}""");
        }

        await using (var scope = Scope())
        {
            var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
            var victim = await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(victimId);
            Assert.NotNull(victim);
            Assert.ThrowsAny<CryptographicException>(() => contacts.ReadPhone(victim));
        }
    }

    [Fact]
    public async Task PhoneHash_EstUnique()
    {
        var phone = NewPhone();
        await using var scope = Scope();
        var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        users.Add(contacts.NewUser(phone));
        users.Add(contacts.NewUser(phone));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(
            () => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task Enumerations_StockeesEnTexteAvecContrainteCheck()
    {
        await using var scope = Scope();
        var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
        var user = contacts.NewUser(NewPhone());
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
        var status = await db.Database
            .SqlQuery<string>($"""SELECT "Status" AS "Value" FROM "Users" WHERE "Id" = {user.Id}""")
            .SingleAsync();
        Assert.Equal("Active", status);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"""UPDATE "Users" SET "Status" = 'Inconnu' WHERE "Id" = {user.Id}"""));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }

    [Fact]
    public async Task Verification_ProviderMessageIdUnique_EtRechercheDesVerificationsOuvertes()
    {
        var phone = NewPhone();
        await using var scope = Scope();
        var sp = scope.ServiceProvider;
        var hasher = sp.GetRequiredService<ILookupHasher>();
        var secrets = sp.GetRequiredService<ISecretHasher>();
        var repo = sp.GetRequiredService<IVerificationRepository>();
        var now = DateTimeOffset.UtcNow;

        Verification New() => Verification.Create(
            VerificationPurpose.Register, null, hasher.Hash(phone), secrets.Hash("ABCD2345"),
            VerificationChannel.WhatsApp, now, TimeSpan.FromMinutes(30));

        var first = New();
        var second = New();
        repo.Add(first);
        repo.Add(second);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        Assert.Equal(2, (await repo.ListOpenForPhoneAsync(phone, now)).Count);
        Assert.Equal(2, await repo.CountCreatedForPhoneSinceAsync(phone, now.AddHours(-1)));
        Assert.Empty(await repo.ListOpenForPhoneAsync(phone, now.AddMinutes(31)));

        var messageId = $"wamid.{Guid.NewGuid():N}";
        Assert.True(first.TryVerify(messageId, now));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Assert.True(await repo.ProviderMessageExistsAsync(messageId));
        Assert.Single(await repo.ListOpenForPhoneAsync(phone, now));

        Assert.True(second.TryVerify(messageId, now));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task Consentements_VersionUniqueParTypeEtDerniereVersion()
    {
        await using var scope = Scope();
        var sp = scope.ServiceProvider;
        var repo = sp.GetRequiredService<IConsentRepository>();
        var now = DateTimeOffset.UtcNow;
        var hash = SHA256.HashData("texte"u8);

        // Version très haute pour ne pas croiser d’autres tests ou des documents réels.
        var baseVersion = 1000 + Interlocked.Increment(ref _sequence) * 10;
        var v1 = ConsentDocument.Publish(ConsentDocumentKind.Privacy, baseVersion, hash, now);
        var v2 = ConsentDocument.Publish(ConsentDocumentKind.Privacy, baseVersion + 1, hash, now);
        repo.Add(v1);
        repo.Add(v2);
        var subject = Guid.CreateVersion7();
        repo.Add(ConsentRecord.Accept(ConsentSubjectKind.Holder, subject, v2, ConsentProof.Web, now));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        Assert.Equal(v2.Id, (await repo.FindAsync(ConsentDocumentKind.Privacy, baseVersion + 1))?.Id);
        var record = Assert.Single(await repo.ListRecordsAsync(ConsentSubjectKind.Holder, subject));
        Assert.Equal(v2.Id, record.DocumentId);

        repo.Add(ConsentDocument.Publish(ConsentDocumentKind.Privacy, baseVersion, hash, now));
        await Assert.ThrowsAsync<DbUpdateException>(() => sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
    }

    [Fact]
    public async Task InvitationPilote_RetrouveeParCodeEtUtilisableUneFois()
    {
        var code = $"TEST{Interlocked.Increment(ref _sequence):D4}";
        var now = DateTimeOffset.UtcNow;
        Guid userId;
        await using (var scope = Scope())
        {
            var sp = scope.ServiceProvider;
            var contacts = sp.GetRequiredService<UserContacts>();
            var user = contacts.NewUser(NewPhone());
            sp.GetRequiredService<IUserRepository>().Add(user);
            sp.GetRequiredService<IPilotInviteRepository>().Add(
                PilotInvite.Create(sp.GetRequiredService<ISecretHasher>().Hash(code), null, now.AddDays(7), now));
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            userId = user.Id;
        }

        await using (var scope = Scope())
        {
            var sp = scope.ServiceProvider;
            var invite = await sp.GetRequiredService<IPilotInviteRepository>().FindByCodeAsync(code);
            Assert.NotNull(invite);
            Assert.True(invite.TryUse(userId, now));
            Assert.False(invite.TryUse(userId, now));
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await using (var scope = Scope())
        {
            var invite = await scope.ServiceProvider.GetRequiredService<IPilotInviteRepository>().FindByCodeAsync(code);
            Assert.Equal(userId, invite?.UsedByUserId);
            Assert.False(invite!.IsUsableAt(now));
        }
    }

    [Fact]
    public async Task Modele_SansMigrationEnAttente()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    private static bool ContainsSequence(byte[] haystack, byte[] needle) =>
        haystack.AsSpan().IndexOf(needle) >= 0;
}
