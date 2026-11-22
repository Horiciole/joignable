using System.Text.Json;
using Joignable.Application.Verifications;

namespace Joignable.Infrastructure.WhatsApp;

/// <summary>
/// Lecture du corps d’un webhook WhatsApp Cloud API :
/// <c>entry[].changes[].value.messages[]</c> avec <c>id</c>, <c>from</c> et <c>text.body</c>.
/// Les accusés de lecture (<c>statuses</c>) et les messages non textuels sont ignorés.
/// </summary>
public static class WhatsAppPayload
{
    /// <summary>Messages texte du corps ; liste vide si le JSON est invalide ou ne contient aucun message.</summary>
    public static IReadOnlyList<InboundWhatsAppMessage> ReadTextMessages(ReadOnlySpan<byte> body, string? expectedPhoneNumberId)
    {
        JsonDocument document;
        try
        {
            var reader = new Utf8JsonReader(body, new JsonReaderOptions { MaxDepth = 16 });
            document = JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException)
        {
            return [];
        }

        using (document)
        {
            var messages = new List<InboundWhatsAppMessage>();
            foreach (var value in Values(document.RootElement))
            {
                if (!string.IsNullOrEmpty(expectedPhoneNumberId)
                    && !string.Equals(
                        String(Property(Property(value, "metadata"), "phone_number_id")),
                        expectedPhoneNumberId,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                if (Property(value, "messages") is not { ValueKind: JsonValueKind.Array } list)
                {
                    continue;
                }

                foreach (var message in list.EnumerateArray())
                {
                    var id = String(Property(message, "id"));
                    if (string.IsNullOrEmpty(id) || id.Length > 256)
                    {
                        continue;
                    }

                    var text = String(Property(message, "type")) == "text"
                        ? String(Property(Property(message, "text"), "body"))
                        : null;
                    messages.Add(new InboundWhatsAppMessage(id, String(Property(message, "from")), text));
                }
            }

            return messages;
        }
    }

    /// <summary>
    /// Corps d’un message texte entrant, au format de Meta. Sert au simulateur de développement
    /// (JOI-013) et aux tests ; l’application n’envoie jamais de message.
    /// </summary>
    public static byte[] BuildTextMessage(string fromE164, string text, string messageId, string phoneNumberId = "0")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fromE164);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        var from = fromE164.Trim().TrimStart('+');
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            @object = "whatsapp_business_account",
            entry = new[]
            {
                new
                {
                    id = "0",
                    changes = new[]
                    {
                        new
                        {
                            field = "messages",
                            value = new
                            {
                                messaging_product = "whatsapp",
                                metadata = new { display_phone_number = "0", phone_number_id = phoneNumberId },
                                contacts = new[] { new { profile = new { name = "Simulateur" }, wa_id = from } },
                                messages = new[]
                                {
                                    new
                                    {
                                        from,
                                        id = messageId,
                                        timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
                                        type = "text",
                                        text = new { body = text },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        });
    }

    private static IEnumerable<JsonElement> Values(JsonElement root)
    {
        if (Property(root, "entry") is not { ValueKind: JsonValueKind.Array } entries)
        {
            yield break;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (Property(entry, "changes") is not { ValueKind: JsonValueKind.Array } changes)
            {
                continue;
            }

            foreach (var change in changes.EnumerateArray())
            {
                if (Property(change, "value") is { ValueKind: JsonValueKind.Object } value)
                {
                    yield return value;
                }
            }
        }
    }

    private static JsonElement? Property(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var p) ? p : null;

    private static string? String(JsonElement? element) =>
        element is { ValueKind: JsonValueKind.String } e ? e.GetString() : null;
}
