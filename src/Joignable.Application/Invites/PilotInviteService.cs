using Joignable.Application.Abstractions;
using Joignable.Domain.Invites;

namespace Joignable.Application.Invites;

/// <summary>Génération et consommation des codes d’invitation du pilote (spécifications §11).</summary>
public sealed class PilotInviteService(
    IPilotInviteRepository invites,
    IUnitOfWork unitOfWork,
    ISecretGenerator generator,
    ISecretHasher hasher,
    IClock clock)
{
    public const int MaxBatchSize = 500;

    /// <summary>
    /// Crée <paramref name="count"/> codes et les renvoie en clair, formatés pour l’affichage.
    /// C’est la seule fois où ils existent en clair : seule leur empreinte est enregistrée.
    /// </summary>
    public async Task<IReadOnlyList<string>> CreateBatchAsync(
        int count, TimeSpan validity, Guid? createdBy, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxBatchSize);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validity, TimeSpan.Zero);

        var now = clock.UtcNow;
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var code = generator.NewCode(PilotInviteCode.Length);
            invites.Add(PilotInvite.Create(hasher.Hash(code), createdBy, now + validity, now));
            codes.Add(PilotInviteCode.Format(code));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return codes;
    }

    /// <summary>Le code saisi existe-t-il, sans être utilisé ni expiré ? (contrôle avant l’inscription)</summary>
    public async Task<bool> IsValidAsync(string? input, CancellationToken cancellationToken = default)
    {
        var code = PilotInviteCode.Normalize(input);
        if (code.Length != PilotInviteCode.Length)
        {
            return false;
        }

        var invite = await invites.FindByCodeAsync(code, cancellationToken);
        return invite?.IsUsableAt(clock.UtcNow) == true;
    }

    /// <summary>Consommation atomique, à appeler dans la transaction qui crée le compte.</summary>
    public Task<bool> TryConsumeAsync(string? input, Guid userId, CancellationToken cancellationToken = default)
    {
        var code = PilotInviteCode.Normalize(input);
        return code.Length != PilotInviteCode.Length
            ? Task.FromResult(false)
            : invites.TryConsumeAsync(code, userId, clock.UtcNow, cancellationToken);
    }
}
