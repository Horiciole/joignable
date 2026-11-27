using Joignable.Application.Abstractions;
using Joignable.Application.Outbox;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Domain.Notifications;

namespace Joignable.Application.Notifications;

public interface INotificationRepository
{
    void Add(Notification notification);

    Task<List<Notification>> ListAsync(Guid userId, int take, CancellationToken cancellationToken = default);

    Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken = default);

    Task MarkAllReadAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

/// <summary>
/// Notifications (spécifications §10) : dans l’application, avec le texte complet ; et par e-mail si l’adresse
/// est connue, avec un message générique qui ne contient ni numéro ni nom de proche et renvoie vers l’application.
/// Jamais de SMS. N’enregistre rien : part avec l’unité de travail de l’appelant.
/// </summary>
public sealed class NotificationService(
    INotificationRepository notifications, IUserRepository users, UserContacts contacts, OutboxWriter outbox, IClock clock)
{
    public async Task NotifyAsync(Guid userId, NotificationKind kind, string message, string? link, CancellationToken cancellationToken = default)
    {
        notifications.Add(Notification.Create(userId, kind, message, link, clock.UtcNow));

        var user = await users.FindByIdAsync(userId, cancellationToken);
        // Seule une adresse vérifiée reçoit des notifications (JOI-015).
        var email = user?.EmailVerifiedAt is null ? null : contacts.ReadEmail(user);
        if (email is not null)
        {
            outbox.EnqueueEmail(email, NotificationEmailTemplate.TemplateName, new Dictionary<string, string>
            {
                ["kind"] = kind.ToString(),
                ["link"] = link ?? "/",
            });
        }
    }
}

/// <summary>E-mail de notification : générique par type, sans aucune donnée personnelle.</summary>
public sealed class NotificationEmailTemplate(string publicBaseUrl) : IEmailTemplate
{
    public const string TemplateName = "Notification";

    public string Name => TemplateName;

    public RenderedEmail Render(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var kind = Enum.TryParse<NotificationKind>(data.GetValueOrDefault("kind"), out var k) ? k : NotificationKind.AccessOccurred;
        var link = data.GetValueOrDefault("link") is { } l && l.StartsWith('/') ? l : "/";
        var (subject, paragraph) = kind switch
        {
            NotificationKind.AccessOccurred => ("Joignable : un accès a eu lieu",
                "Une personne vérifiée a consulté l’un de vos contacts. Le détail est dans votre journal d’accès. Si cet accès vous semble abusif, signalez-le depuis le journal."),
            NotificationKind.RelayRequested => ("Joignable : quelqu’un cherche à joindre un proche",
                "Une personne vérifiée cherche à joindre quelqu’un dont vous êtes le contact. Ouvrez l’application pour voir la demande et décider de rappeler ou non."),
            NotificationKind.RelationValidated => ("Joignable : un proche a accepté",
                "Un de vos proches a confirmé qu’il accepte d’être votre contact."),
            NotificationKind.RelationRefused or NotificationKind.RelationWithdrawn => ("Joignable : un proche a changé d’avis",
                "Un de vos proches ne souhaite plus être votre contact. Vous pouvez en ajouter un autre."),
            _ => ("Joignable : du nouveau", "Il y a du nouveau sur votre compte."),
        };
        return EmailLayout.Compose(subject, [paragraph], ("Ouvrir Joignable", publicBaseUrl.TrimEnd('/') + link));
    }
}
