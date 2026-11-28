using Joignable.Domain.Enums;

namespace Joignable.Domain.Reports;

/// <summary>Signalement d’un abus sur une ligne du journal d’accès (JOI-038), instruit par la modération (JOI-041).</summary>
public sealed class Report
{
    public const int TextMaxLength = 2000;

    private Report()
    {
    }

    public Guid Id { get; private set; }

    public long AccessLogId { get; private set; }

    /// <summary>Demande d’accès concernée (pour retrouver le demandeur sans parcourir le journal).</summary>
    public Guid RequestId { get; private set; }

    /// <summary>Demandeur visé par le signalement.</summary>
    public Guid? SubjectUserId { get; private set; }

    public ReportAuthorKind AuthorKind { get; private set; }

    /// <summary>Compte de l’auteur (nul pour un signalement automatique).</summary>
    public Guid? AuthorId { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public ReportStatus Status { get; private set; }

    public Sanction Sanction { get; private set; }

    /// <summary>Décision motivée de la modération.</summary>
    public string? Decision { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public static Report Create(long accessLogId, Guid requestId, ReportAuthorKind authorKind, Guid? authorId, string text, DateTimeOffset now, Guid? subjectUserId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var trimmed = text.Trim();
        return new Report
        {
            Id = Guid.CreateVersion7(now),
            AccessLogId = accessLogId,
            RequestId = requestId,
            AuthorKind = authorKind,
            AuthorId = authorId,
            SubjectUserId = subjectUserId,
            Text = trimmed.Length > TextMaxLength ? trimmed[..TextMaxLength] : trimmed,
            Status = ReportStatus.New,
            CreatedAt = now,
        };
    }

    public bool IsOpen => Status is ReportStatus.New or ReportStatus.UnderReview;

    public void StartReview()
    {
        if (Status == ReportStatus.New)
        {
            Status = ReportStatus.UnderReview;
        }
    }

    public void Close(bool upheld, Sanction sanction, string decision, Guid adminId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(decision);
        if (!IsOpen)
        {
            throw new InvalidOperationException("Ce signalement est déjà clos.");
        }

        Status = upheld ? ReportStatus.Upheld : ReportStatus.Rejected;
        Sanction = upheld ? sanction : Sanction.None;
        Decision = decision.Trim();
        DecidedBy = adminId;
        ClosedAt = now;
    }
}
