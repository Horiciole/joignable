namespace Joignable.Application.Abstractions;

/// <summary>Envoi de SMS en repli uniquement (fournisseur à choisir, voir spécifications §6).</summary>
public interface ISmsSender
{
    Task SendAsync(string e164, string message, CancellationToken cancellationToken);
}

/// <summary>Envoi d’e-mails transactionnels. Les messages ne contiennent jamais de coordonnées.</summary>
public interface IEmailSender
{
    Task SendAsync(string recipient, string subject, string textBody, CancellationToken cancellationToken);
}
