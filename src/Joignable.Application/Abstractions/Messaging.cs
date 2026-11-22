namespace Joignable.Application.Abstractions;

/// <summary>Envoi de SMS en repli uniquement (fournisseur à choisir, voir spécifications §6).</summary>
public interface ISmsSender
{
    Task SendAsync(string e164, string message, CancellationToken cancellationToken);
}

/// <summary>E-mail transactionnel : texte brut obligatoire, HTML minimal facultatif.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null);

/// <summary>
/// Envoi d’e-mails transactionnels. Les messages ne contiennent jamais de coordonnées.
/// En cas d’échec, lève <see cref="EmailDeliveryException"/>, sans adresse ni contenu.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Échec d’envoi. Le message ne contient ni adresse ni contenu, et l’exception d’origine n’est pas
/// attachée (celles de MailKit citent les adresses refusées) : on peut la journaliser telle quelle.
/// </summary>
public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException()
    {
    }

    public EmailDeliveryException(string message)
        : base(message)
    {
    }

    public EmailDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public EmailDeliveryException(string message, bool isTransient)
        : base(message)
    {
        IsTransient = isTransient;
    }

    /// <summary>Vrai si un nouvel essai plus tard a des chances de réussir (serveur injoignable, quota…).</summary>
    public bool IsTransient { get; }
}
