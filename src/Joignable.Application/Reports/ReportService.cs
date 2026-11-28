using Joignable.Application.Abstractions;
using Joignable.Application.Access;
using Joignable.Application.Audit;
using Joignable.Application.Identity;
using Joignable.Application.Notifications;
using Joignable.Application.Relations;
using Joignable.Application.Users;
using Joignable.Domain.Audit;
using Joignable.Domain.Enums;
using Joignable.Domain.Reports;

namespace Joignable.Application.Reports;

public interface IReportRepository
{
    void Add(Report report);

    Task<Report?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<Report>> ListOpenAsync(int take, CancellationToken cancellationToken = default);

    Task<int> CountOpenAsync(CancellationToken cancellationToken = default);
}

/// <summary>Ligne du journal d’accès telle que la voit le titulaire (JOI-037).</summary>
public sealed record JournalEntry(long Id, DateTimeOffset At, string RequesterName, AccessReason Reason, string? ReasonText, string? RelationName, AccessAction Action, bool Reported);

/// <summary>Journal du titulaire (JOI-037) et signalements (JOI-038), instruction par la modération (JOI-041).</summary>
public sealed class ReportService(
    IReportRepository reports,
    IAccessLogQueries accessLog,
    IAccessRequestRepository requests,
    IProfileRepository profiles,
    IRelationRepository relations,
    IIdentityCheckRepository identities,
    INotificationRepository notificationRepository,
    NotificationService notifications,
    UserSessions userSessions,
    IUserRepository users,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public static readonly TimeSpan JournalRetention = TimeSpan.FromDays(365);

    /// <summary>Accès au profil du titulaire sur 12 mois, du plus récent au plus ancien ; marque les notifications lues.</summary>
    public async Task<IReadOnlyList<JournalEntry>> JournalAsync(Guid holderId, int take, CancellationToken cancellationToken = default)
    {
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        if (profile is null)
        {
            return [];
        }

        var now = clock.UtcNow;
        var entries = (await accessLog.ListForProfileAsync(profile.Id, now - JournalRetention, cancellationToken)).Take(take).ToList();
        var result = new List<JournalEntry>(entries.Count);
        foreach (var entry in entries)
        {
            var request = await requests.FindAsync(entry.RequestId, cancellationToken);
            var identity = await identities.FindApprovedAsync(entry.RequesterId, cancellationToken);
            var relation = entry.RelationId is { } rid ? await relations.FindAsync(rid, cancellationToken) : null;
            result.Add(new JournalEntry(
                entry.Id, entry.At, identity?.FullName ?? "Demandeur vérifié", request?.Reason ?? AccessReason.Other, request?.ReasonText,
                relation is null ? null : $"{relation.FirstName} {relation.LastName}", entry.Action, Reported: false));
        }

        await notificationRepository.MarkAllReadAsync(holderId, now, cancellationToken);
        return result;
    }

    /// <summary>Qui peut signaler cette ligne : son titulaire, le proche concerné (avec un compte) ou le demandeur.</summary>
    public async Task<(AccessLogEntry Entry, ReportAuthorKind Kind)?> AuthorizeAsync(Guid userId, long accessLogId, CancellationToken cancellationToken = default)
    {
        var entry = await accessLog.FindAsync(accessLogId, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        if (await profiles.FindAsync(entry.ProfileId, cancellationToken) is { } profile && profile.UserId == userId)
        {
            return (entry, ReportAuthorKind.Holder);
        }

        if (entry.RelationId is { } rid && await relations.FindAsync(rid, cancellationToken) is { } relation && relation.UserId == userId)
        {
            return (entry, ReportAuthorKind.Relation);
        }

        return entry.RequesterId == userId ? (entry, ReportAuthorKind.Requester) : null;
    }

    public async Task<Report?> CreateAsync(Guid authorId, long accessLogId, string text, CancellationToken cancellationToken = default)
    {
        var authorized = await AuthorizeAsync(authorId, accessLogId, cancellationToken);
        if (authorized is not { } a || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var report = Report.Create(accessLogId, a.Entry.RequestId, a.Kind, authorId, text, clock.UtcNow, a.Entry.RequesterId);
        reports.Add(report);
        await notifications.NotifyAsync(authorId, NotificationKind.ReportUpdated,
            "Votre signalement est bien reçu. La modération l’examine et vous tiendra informé de sa décision.", "/journal", cancellationToken);
        foreach (var admin in await users.ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            await notifications.NotifyAsync(admin.Id, NotificationKind.ReportUpdated, "Nouveau signalement d’abus à instruire.", "/admin/signalements", cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return report;
    }

    public Task<List<Report>> ListOpenAsync(CancellationToken cancellationToken = default) => reports.ListOpenAsync(100, cancellationToken);

    public Task<Report?> FindAsync(Guid id, CancellationToken cancellationToken = default) => reports.FindAsync(id, cancellationToken);

    /// <summary>Détail pour l’instruction : demande, demandeur (identité), ligne de journal. Journalisé.</summary>
    public async Task<(Report Report, AccessLogEntry? Entry, Domain.Access.AccessRequest? Request, string RequesterName, UserStatus RequesterStatus)?> ReviewAsync(
        Guid adminId, Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = await reports.FindAsync(reportId, cancellationToken);
        if (report is null)
        {
            return null;
        }

        report.StartReview();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.AppendAdminAsync(new AdminAuditRecord(adminId, "ReportViewed", "Report", reportId.ToString(), null), cancellationToken);
        var entry = await accessLog.FindAsync(report.AccessLogId, cancellationToken);
        var request = await requests.FindAsync(report.RequestId, cancellationToken);
        var subjectId = report.SubjectUserId ?? request?.RequesterId;
        var requester = subjectId is null ? null : await users.FindByIdAsync(subjectId.Value, cancellationToken);
        var identity = subjectId is null ? null : await identities.FindApprovedAsync(subjectId.Value, cancellationToken);
        return (report, entry, request, identity?.FullName ?? "—", requester?.Status ?? UserStatus.Active);
    }

    /// <summary>
    /// Décision (JOI-041) : signalement fondé (avertissement, suspension ou exclusion du demandeur) ou rejeté ;
    /// journalisée avec l’administrateur, la date et le motif ; l’auteur est prévenu.
    /// </summary>
    public async Task<bool> DecideAsync(Guid adminId, Guid reportId, bool upheld, Sanction sanction, string decision, CancellationToken cancellationToken = default)
    {
        var report = await reports.FindAsync(reportId, cancellationToken);
        if (report is null || !report.IsOpen || string.IsNullOrWhiteSpace(decision))
        {
            return false;
        }

        var request = await requests.FindAsync(report.RequestId, cancellationToken);
        report.Close(upheld, sanction, decision, adminId, clock.UtcNow);
        if (report.AuthorId is { } author)
        {
            await notifications.NotifyAsync(author, NotificationKind.ReportUpdated,
                upheld ? "Votre signalement a été jugé fondé ; une sanction a été prise." : $"Votre signalement a été examiné et n’a pas été retenu : {report.Decision}",
                "/journal", cancellationToken);
        }

        var subject = report.SubjectUserId ?? request?.RequesterId;
        if (upheld && subject is not null && sanction == Sanction.Warning)
        {
            await notifications.NotifyAsync(subject.Value, NotificationKind.ReportUpdated,
                "Avertissement de la modération : une de vos demandes d’accès a été signalée et jugée abusive. Une récidive entraînera une suspension.", "/", cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (upheld && subject is not null && sanction is Sanction.Suspension or Sanction.Ban)
        {
            await userSessions.ChangeStatusAsync(subject.Value, sanction == Sanction.Ban ? UserStatus.Banned : UserStatus.Suspended, cancellationToken);
        }

        await audit.AppendAdminAsync(new AdminAuditRecord(adminId, upheld ? "ReportUpheld" : "ReportRejected", "Report", reportId.ToString(),
            $"{sanction} : {report.Decision}"), cancellationToken);
        return true;
    }
}
