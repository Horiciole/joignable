using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using Joignable.Application.Verifications;
using Joignable.Infrastructure.WhatsApp;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Webhooks;

/// <summary>
/// Webhook WhatsApp entrant (spécifications §6). Ne journalise que des identifiants de message et
/// l’issue du traitement : jamais le numéro de l’expéditeur ni le texte.
/// </summary>
internal static partial class WhatsAppWebhook
{
    public const string Path = "/webhooks/whatsapp";

    /// <summary>Corps maximal accepté (256 Ko) ; au-delà, <c>401</c> sans rien lire de plus.</summary>
    public const int MaxBodyBytes = 256 * 1024;

    public static IEndpointRouteBuilder MapWhatsAppWebhook(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(Path)
            .RequireRateLimiting(RateLimits.WhatsAppWebhook)
            .DisableAntiforgery()
            .AddEndpointFilter(async (context, next) =>
            {
                // Réponses vides pour Meta : pas de page d’erreur HTML ré-exécutée.
                context.HttpContext.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
                return await next(context);
            });

        group.MapGet(string.Empty, VerifySubscription);
        group.MapPost(string.Empty, ReceiveAsync);
        return endpoints;
    }

    /// <summary>Étape de vérification de Meta : renvoie <c>hub.challenge</c> si le jeton correspond.</summary>
    private static IResult VerifySubscription(HttpRequest request, IOptionsSnapshot<WhatsAppOptions> options)
    {
        var expected = options.Value.VerifyToken;
        var mode = request.Query["hub.mode"].ToString();
        var token = request.Query["hub.verify_token"].ToString();
        var challenge = request.Query["hub.challenge"].ToString();

        var matches = !string.IsNullOrEmpty(expected)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(expected));
        return mode == "subscribe" && matches && challenge.Length is > 0 and <= 256
            ? Results.Text(challenge, "text/plain")
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> ReceiveAsync(
        HttpContext context,
        IOptionsSnapshot<WhatsAppOptions> options,
        IServiceScopeFactory scopes,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(typeof(WhatsAppWebhook));
        if (context.Request.ContentLength > MaxBodyBytes)
        {
            LogRejected(logger, "corps trop gros");
            return Results.Unauthorized();
        }

        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = MaxBodyBytes + 1;
        }

        var body = await ReadBodyAsync(context.Request, cancellationToken);
        if (body is null)
        {
            LogRejected(logger, "corps trop gros");
            return Results.Unauthorized();
        }

        var settings = options.Value;
        if (!WhatsAppSignature.IsValid(body, context.Request.Headers[WhatsAppSignature.HeaderName], settings.AppSecret))
        {
            LogRejected(logger, string.IsNullOrEmpty(settings.AppSecret) ? "secret non configuré" : "signature invalide");
            return Results.Unauthorized();
        }

        foreach (var message in WhatsAppPayload.ReadTextMessages(body, settings.PhoneNumberId))
        {
            InboundOutcome outcome;
            try
            {
                // Une portée par message : une erreur sur l’un ne laisse pas d’état suivi pour les autres.
                await using var scope = scopes.CreateAsyncScope();
                outcome = await scope.ServiceProvider.GetRequiredService<WhatsAppInboundProcessor>()
                    .ProcessAsync(message, cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Deux livraisons simultanées du même message : l’autre l’a déjà traité.
                outcome = InboundOutcome.AlreadyProcessed;
            }

            LogProcessed(logger, message.ProviderMessageId, outcome);
        }

        // Toujours 200 pour un appel authentique, même sans correspondance : Meta ne rediffuse pas.
        return Results.Ok();
    }

    /// <summary>Lit le corps brut, ou renvoie <c>null</c> s’il dépasse la limite.</summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>(4096);
        try
        {
            while (true)
            {
                var memory = buffer.GetMemory(8192);
                var read = await request.Body.ReadAsync(memory, cancellationToken);
                if (read == 0)
                {
                    return buffer.WrittenSpan.ToArray();
                }

                buffer.Advance(read);
                if (buffer.WrittenCount > MaxBodyBytes)
                {
                    return null;
                }
            }
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Webhook WhatsApp refusé : {Raison}")]
    private static partial void LogRejected(ILogger logger, string raison);

    [LoggerMessage(Level = LogLevel.Information, Message = "Message WhatsApp {ProviderMessageId} : {Outcome}")]
    private static partial void LogProcessed(ILogger logger, string providerMessageId, InboundOutcome outcome);
}
