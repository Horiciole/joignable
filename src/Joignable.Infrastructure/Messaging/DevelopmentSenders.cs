using Joignable.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Joignable.Infrastructure.Messaging;

/// <summary>
/// Remplaçants pour le développement : ils n’envoient rien. Ils ne journalisent ni le numéro,
/// ni l’adresse, ni le contenu, pour respecter la règle « aucune donnée personnelle dans les journaux ».
/// </summary>
public sealed partial class NullSmsSender(ILogger<NullSmsSender> logger) : ISmsSender
{
    public Task SendAsync(string e164, string message, CancellationToken cancellationToken)
    {
        LogSkipped(logger, message?.Length ?? 0);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS non envoyé (fournisseur non configuré), {Length} caractères")]
    private static partial void LogSkipped(ILogger logger, int length);
}

public sealed partial class NullEmailSender(ILogger<NullEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string recipient, string subject, string textBody, CancellationToken cancellationToken)
    {
        LogSkipped(logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail non envoyé (fournisseur non configuré)")]
    private static partial void LogSkipped(ILogger logger);
}
