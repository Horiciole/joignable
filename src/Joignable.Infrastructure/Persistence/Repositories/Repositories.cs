using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Outbox;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Consents;
using Joignable.Domain.Enums;
using Joignable.Domain.Invites;
using Joignable.Domain.Outbox;
using Joignable.Domain.Users;
using Joignable.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(JoignableDbContext db, ILookupHasher hasher) : IUserRepository
{
    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> FindByPhoneAsync(string phoneE164, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(phoneE164);
        return db.Users.FirstOrDefaultAsync(u => u.PhoneHash == hash, cancellationToken);
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(email);
        return db.Users.FirstOrDefaultAsync(u => u.EmailHash == hash, cancellationToken);
    }

    public Task<List<User>> ListByRoleAsync(UserRole role, CancellationToken cancellationToken = default) =>
        db.Users.Where(u => u.Status == UserStatus.Active && u.Roles.Any(r => r.Role == role)).ToListAsync(cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class ProfileRepository(JoignableDbContext db) : IProfileRepository
{
    public void Add(Joignable.Domain.Profiles.Profile profile) => db.Profiles.Add(profile);

    public Task<Joignable.Domain.Profiles.Profile?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId && p.DeletedAt == null, cancellationToken);

    public Task<Joignable.Domain.Profiles.Profile?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Profiles.FirstOrDefaultAsync(p => p.Id == id && p.DeletedAt == null, cancellationToken);

    public Task<Joignable.Domain.Profiles.Profile?> FindByPublicTokenAsync(string token, CancellationToken cancellationToken = default) =>
        db.Profiles.FirstOrDefaultAsync(p => p.PublicToken == token && p.DeletedAt == null, cancellationToken);

    public Task<Joignable.Domain.Profiles.Profile?> FindByShortCodeAsync(string shortCode, CancellationToken cancellationToken = default) =>
        db.Profiles.FirstOrDefaultAsync(p => p.ShortCode == shortCode && p.DeletedAt == null, cancellationToken);
}

internal sealed class RelationRepository(JoignableDbContext db) : Joignable.Application.Relations.IRelationRepository
{
    public void Add(Joignable.Domain.Relations.Relation relation) => db.Relations.Add(relation);

    public Task<Joignable.Domain.Relations.Relation?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Relations.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<Joignable.Domain.Relations.Relation?> FindByInviteTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken = default) =>
        db.Relations.FirstOrDefaultAsync(r => r.InviteTokenHash == tokenHash, cancellationToken);

    public Task<List<Joignable.Domain.Relations.Relation>> ListActiveAsync(Guid profileId, CancellationToken cancellationToken = default) =>
        db.Relations
            .Where(r => r.ProfileId == profileId && (r.Status == RelationStatus.Pending || r.Status == RelationStatus.Validated))
            .OrderBy(r => r.Priority).ThenBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<List<Joignable.Domain.Relations.Relation>> ListForAccountAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Relations
            .Where(r => r.UserId == userId && (r.Status == RelationStatus.Pending || r.Status == RelationStatus.Validated))
            .ToListAsync(cancellationToken);

    public Task<int> ExpireInvitesAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        db.Relations
            .Where(r => r.Status == RelationStatus.Pending && r.InviteTokenHash != null && r.InviteExpiresAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.InviteTokenHash, (byte[]?)null), cancellationToken);
}

internal sealed class EmailVerificationRepository(JoignableDbContext db) : IEmailVerificationRepository
{
    public void Add(EmailVerification verification) => db.EmailVerifications.Add(verification);

    public Task<EmailVerification?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken = default) =>
        db.EmailVerifications.FirstOrDefaultAsync(v => v.TokenHash == tokenHash, cancellationToken);

    public Task<EmailVerification?> FindLatestPendingAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.EmailVerifications.Where(v => v.UserId == userId && v.UsedAt == null).OrderByDescending(v => v.CreatedAt).FirstOrDefaultAsync(cancellationToken);
}

internal sealed class IdentityCheckRepository(JoignableDbContext db) : Joignable.Application.Identity.IIdentityCheckRepository
{
    public void Add(Joignable.Domain.Identity.IdentityCheck check) => db.IdentityChecks.Add(check);

    public Task<Joignable.Domain.Identity.IdentityCheck?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.IdentityChecks.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Joignable.Domain.Identity.IdentityCheck?> FindLatestAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.IdentityChecks.Where(c => c.UserId == userId).OrderByDescending(c => c.SubmittedAt).FirstOrDefaultAsync(cancellationToken);

    public Task<Joignable.Domain.Identity.IdentityCheck?> FindApprovedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.IdentityChecks.Where(c => c.UserId == userId && c.Status == IdentityCheckStatus.Approved).OrderByDescending(c => c.ReviewedAt).FirstOrDefaultAsync(cancellationToken);

    public Task<List<Joignable.Domain.Identity.IdentityCheck>> ListSubmittedAsync(int take, CancellationToken cancellationToken = default) =>
        db.IdentityChecks.Where(c => c.Status == IdentityCheckStatus.Submitted).OrderBy(c => c.SubmittedAt).Take(take).ToListAsync(cancellationToken);

    public Task<int> CountSubmittedAsync(CancellationToken cancellationToken = default) =>
        db.IdentityChecks.CountAsync(c => c.Status == IdentityCheckStatus.Submitted, cancellationToken);

    public Task<List<Joignable.Domain.Identity.IdentityCheck>> ListFilesToPurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        db.IdentityChecks.Where(c => c.RetainUntil <= now && (c.DocumentBlobKey != null || c.SelfieBlobKey != null)).ToListAsync(cancellationToken);
}

internal sealed class AccessRequestRepository(JoignableDbContext db) : Joignable.Application.Access.IAccessRequestRepository
{
    public void Add(Joignable.Domain.Access.AccessRequest request) => db.AccessRequests.Add(request);

    public Task<Joignable.Domain.Access.AccessRequest?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.AccessRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<int> CountSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.AccessRequests.CountAsync(r => r.RequesterId == requesterId && r.CreatedAt >= since, cancellationToken);

    public Task<List<Guid>> DistinctProfilesSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.AccessRequests.Where(r => r.RequesterId == requesterId && r.CreatedAt >= since).Select(r => r.ProfileId).Distinct().ToListAsync(cancellationToken);

    public void Add(Joignable.Domain.Access.ProfileSearch search) => db.ProfileSearches.Add(search);

    public Task<int> CountSearchesSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.ProfileSearches.CountAsync(s => s.RequesterId == requesterId && s.At >= since, cancellationToken);

    public Task<List<Joignable.Domain.Profiles.Profile>> FindProfilesAsync(string lastName, string firstName, string city, int take, CancellationToken cancellationToken = default) =>
        db.Profiles.AsNoTracking()
            .Where(p => p.DeletedAt == null && p.LastNameNormalized == lastName && p.FirstNameNormalized == firstName && p.CityNormalized == city)
            .Take(take).ToListAsync(cancellationToken);
}

internal sealed class ReportRepository(JoignableDbContext db) : Joignable.Application.Reports.IReportRepository
{
    public void Add(Joignable.Domain.Reports.Report report) => db.Reports.Add(report);

    public Task<Joignable.Domain.Reports.Report?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Reports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<List<Joignable.Domain.Reports.Report>> ListOpenAsync(int take, CancellationToken cancellationToken = default) =>
        db.Reports.Where(r => r.Status == ReportStatus.New || r.Status == ReportStatus.UnderReview).OrderBy(r => r.CreatedAt).Take(take).ToListAsync(cancellationToken);

    public Task<int> CountOpenAsync(CancellationToken cancellationToken = default) =>
        db.Reports.CountAsync(r => r.Status == ReportStatus.New || r.Status == ReportStatus.UnderReview, cancellationToken);
}

internal sealed class AccessLogQueries(JoignableDbContext db) : IAccessLogQueries
{
    public Task<List<Joignable.Domain.Audit.AccessLogEntry>> ListForProfileAsync(Guid profileId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.AccessLog.AsNoTracking().Where(e => e.ProfileId == profileId && e.At >= since).OrderByDescending(e => e.Id).ToListAsync(cancellationToken);

    public Task<Joignable.Domain.Audit.AccessLogEntry?> FindAsync(long id, CancellationToken cancellationToken = default) =>
        db.AccessLog.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<List<Joignable.Domain.Audit.AccessLogEntry>> ListForRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        db.AccessLog.AsNoTracking().Where(e => e.RequestId == requestId).OrderBy(e => e.Id).ToListAsync(cancellationToken);
}

internal sealed class NotificationRepository(JoignableDbContext db) : Joignable.Application.Notifications.INotificationRepository
{
    public void Add(Joignable.Domain.Notifications.Notification notification) => db.Notifications.Add(notification);

    public Task<List<Joignable.Domain.Notifications.Notification>> ListAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
        db.Notifications.AsNoTracking().Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).Take(take).ToListAsync(cancellationToken);

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, cancellationToken);

    public Task MarkAllReadAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, now), cancellationToken);
}

internal sealed class RecoveryCodeRepository(JoignableDbContext db) : IRecoveryCodeRepository
{
    public void Add(RecoveryCode code) => db.RecoveryCodes.Add(code);

    public Task<RecoveryCode?> FindUnusedAsync(Guid userId, byte[] codeHash, CancellationToken cancellationToken = default) =>
        db.RecoveryCodes.FirstOrDefaultAsync(c => c.UserId == userId && c.CodeHash == codeHash && c.UsedAt == null, cancellationToken);

    public Task<int> CountUnusedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.RecoveryCodes.CountAsync(c => c.UserId == userId && c.UsedAt == null, cancellationToken);

    public Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.RecoveryCodes.Where(c => c.UserId == userId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class VerificationRepository(JoignableDbContext db, ILookupHasher hasher) : IVerificationRepository
{
    public Task<Verification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Verifications.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

    public Task<bool> ProviderMessageExistsAsync(string providerMessageId, CancellationToken cancellationToken = default) =>
        db.Verifications.AnyAsync(v => v.ProviderMessageId == providerMessageId, cancellationToken);

    public async Task<IReadOnlyList<Verification>> ListOpenForPhoneAsync(
        string phoneE164, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(phoneE164);
        return await db.Verifications
            .Where(v => v.ExpectedPhoneHash == hash && v.Status == VerificationStatus.Pending && v.ExpiresAt > now)
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountCreatedForPhoneSinceAsync(
        string phoneE164, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(phoneE164);
        return db.Verifications.CountAsync(v => v.ExpectedPhoneHash == hash && v.CreatedAt >= since, cancellationToken);
    }

    public Task<int> ExpireDueAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        db.Verifications
            .Where(v => v.Status == VerificationStatus.Pending && v.ExpiresAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Status, VerificationStatus.Expired), cancellationToken);

    public Task<int> CountSmsSinceAsync(byte[]? phoneHash, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.Verifications.CountAsync(
            v => v.Channel == VerificationChannel.Sms && v.CreatedAt >= since && (phoneHash == null || v.ExpectedPhoneHash == phoneHash),
            cancellationToken);

    public void Add(Verification verification) => db.Verifications.Add(verification);
}

internal sealed class OutboxRepository(JoignableDbContext db) : IOutboxRepository
{
    public void Add(OutboxMessage message) => db.Outbox.Add(message);

    public async Task<IReadOnlyList<OutboxMessage>> ListDueAsync(
        DateTimeOffset now, int limit, CancellationToken cancellationToken = default) =>
        await db.Outbox
            .Where(m => m.Status == OutboxStatus.Pending && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<int> CountSentSinceAsync(OutboxChannel channel, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.Outbox.CountAsync(m => m.Channel == channel && m.SentAt >= since, cancellationToken);
}

internal sealed class ConsentRepository(JoignableDbContext db) : IConsentRepository
{
    public Task<ConsentDocument?> FindLatestAsync(ConsentDocumentKind kind, CancellationToken cancellationToken = default) =>
        db.ConsentDocuments.Where(d => d.Kind == kind).OrderByDescending(d => d.Version).FirstOrDefaultAsync(cancellationToken);

    public Task<ConsentDocument?> FindAsync(ConsentDocumentKind kind, int version, CancellationToken cancellationToken = default) =>
        db.ConsentDocuments.FirstOrDefaultAsync(d => d.Kind == kind && d.Version == version, cancellationToken);

    public async Task<IReadOnlyList<ConsentRecord>> ListRecordsAsync(
        ConsentSubjectKind subjectKind, Guid subjectId, CancellationToken cancellationToken = default) =>
        await db.ConsentRecords
            .Where(r => r.SubjectKind == subjectKind && r.SubjectId == subjectId)
            .OrderBy(r => r.AcceptedAt)
            .ToListAsync(cancellationToken);

    public void Add(ConsentDocument document) => db.ConsentDocuments.Add(document);

    public void Add(ConsentRecord record) => db.ConsentRecords.Add(record);
}

internal sealed class PilotInviteRepository(JoignableDbContext db, ISecretHasher hasher) : IPilotInviteRepository
{
    public Task<PilotInvite?> FindByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(code);
        return db.PilotInvites.AsNoTracking().FirstOrDefaultAsync(i => i.CodeHash == hash, cancellationToken);
    }

    public async Task<bool> TryConsumeAsync(
        string code, Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var hash = hasher.Hash(code);
        var updated = await db.PilotInvites
            .Where(i => i.CodeHash == hash && i.UsedAt == null && i.ExpiresAt > now)
            .ExecuteUpdateAsync(
                set => set.SetProperty(i => i.UsedAt, now).SetProperty(i => i.UsedByUserId, userId),
                cancellationToken);
        return updated == 1;
    }

    public void Add(PilotInvite invite) => db.PilotInvites.Add(invite);
}
