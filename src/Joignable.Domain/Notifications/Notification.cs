using Joignable.Domain.Enums;

namespace Joignable.Domain.Notifications;

/// <summary>Notification dans l’application (spécifications §10). Les données ne contiennent aucune coordonnée.</summary>
public sealed class Notification
{
    private Notification()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationKind Kind { get; private set; }

    /// <summary>Texte affiché, déjà rédigé, sans numéro ni adresse.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>Lien local vers l’objet concerné (journal, proche, demande).</summary>
    public string? Link { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(Guid userId, NotificationKind kind, string message, string? link, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new Notification { Id = Guid.CreateVersion7(now), UserId = userId, Kind = kind, Message = message, Link = link, CreatedAt = now };
    }

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}
