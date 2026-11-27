using Joignable.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Joignable.Infrastructure.Messaging;

/// <summary>SMS reçu par le fournisseur simulé.</summary>
public sealed record SimulatedSms(DateTimeOffset At, string To, string Text);

/// <summary>
/// Fournisseur SMS simulé (développement et tests de bout en bout, JOI-018) : rien ne part, les messages sont gardés
/// en mémoire (les 100 derniers) et lisibles sur <c>/dev/sms</c>. Jamais en production (refusé au démarrage).
/// </summary>
public sealed partial class SimulatedSmsSender(TimeProvider time, ILogger<SimulatedSmsSender> logger) : ISmsSender
{
    private readonly LinkedList<SimulatedSms> _messages = new();

    public IReadOnlyList<SimulatedSms> Messages
    {
        get
        {
            lock (_messages)
            {
                return [.. _messages];
            }
        }
    }

    public Task SendAsync(string e164, string message, CancellationToken cancellationToken)
    {
        lock (_messages)
        {
            _messages.AddFirst(new SimulatedSms(time.GetUtcNow(), e164, message));
            while (_messages.Count > 100)
            {
                _messages.RemoveLast();
            }
        }

        LogSimulated(logger, message.Length);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS simulé gardé pour /dev/sms ({Length} caractères)")]
    private static partial void LogSimulated(ILogger logger, int length);
}
