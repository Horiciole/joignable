using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Joignable.Application.Consents;
using Joignable.Domain.Enums;
using Markdig;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Web.Legal;

/// <summary>Texte juridique versionné, tel qu’il est affiché et accepté.</summary>
public sealed record LegalDocument(
    ConsentDocumentKind Kind, string Slug, int Version, DateOnly PublishedOn, bool IsDraft, string Title, string Html, byte[] ContentHash);

/// <summary>
/// Textes juridiques du dossier <c>Legal/</c> (JOI-011) : en-tête (version, date de publication, statut) puis
/// Markdown. L’empreinte SHA-256 porte sur le fichier entier, fins de ligne normalisées : elle est la même
/// sous Windows et sous Linux.
/// </summary>
public sealed class LegalDocuments
{
    private static readonly (ConsentDocumentKind Kind, string Slug)[] Files =
    [
        (ConsentDocumentKind.Terms, "cgu"),
        (ConsentDocumentKind.Privacy, "confidentialite"),
        (ConsentDocumentKind.RelationConsent, "consentement-proche"),
    ];

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePipeTables().DisableHtml().Build();

    private readonly Dictionary<ConsentDocumentKind, LegalDocument> _documents;

    public LegalDocuments(IWebHostEnvironment environment)
        : this(Path.Combine(environment.ContentRootPath, "Legal"))
    {
    }

    public LegalDocuments(string directory)
    {
        _documents = Files.ToDictionary(f => f.Kind, f => Load(f.Kind, f.Slug, Path.Combine(directory, f.Slug + ".md")));
    }

    public IReadOnlyCollection<LegalDocument> All => _documents.Values;

    public LegalDocument Get(ConsentDocumentKind kind) => _documents[kind];

    public LegalDocument? FindBySlug(string slug) => _documents.Values.FirstOrDefault(d => d.Slug == slug);

    internal static LegalDocument Load(ConsentDocumentKind kind, string slug, string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8).ReplaceLineEndings("\n");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));

        if (!text.StartsWith("---\n", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{path} : en-tête « --- » manquant.");
        }

        var end = text.IndexOf("\n---\n", 4, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new InvalidOperationException($"{path} : en-tête non fermé.");
        }

        var header = text[4..end].Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Split(':', 2))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0].Trim(), p => p[1].Trim(), StringComparer.Ordinal);
        var body = text[(end + 5)..];

        if (!header.TryGetValue("version", out var v) || !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version < 1)
        {
            throw new InvalidOperationException($"{path} : « version » doit être un entier positif.");
        }

        if (!header.TryGetValue("publie", out var p) || !DateOnly.TryParseExact(p, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published))
        {
            throw new InvalidOperationException($"{path} : « publie » doit être une date AAAA-MM-JJ.");
        }

        var isDraft = header.TryGetValue("statut", out var status) && status == "brouillon";
        var title = body.Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..].Trim() ?? slug;
        return new LegalDocument(kind, slug, version, published, isDraft, title, Markdown.ToHtml(body, Pipeline), hash);
    }
}

internal static class LegalDocumentsStartup
{
    /// <summary>
    /// Enregistre chaque version dans <c>ConsentDocuments</c> au démarrage, après les migrations. Arrête le
    /// démarrage si un texte publié a été modifié sans changer de version.
    /// </summary>
    public static async Task PublishConsentDocumentsAsync(this WebApplication app)
    {
        var documents = app.Services.GetRequiredService<LegalDocuments>();
        foreach (var document in documents.All)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var consents = scope.ServiceProvider.GetRequiredService<ConsentService>();
            var publishedAt = new DateTimeOffset(document.PublishedOn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            try
            {
                await consents.EnsurePublishedAsync(document.Kind, document.Version, document.ContentHash, publishedAt);
            }
            catch (DbUpdateException)
            {
                // Une autre instance l’a publiée au même moment : on vérifie simplement l’empreinte.
                await using var retry = app.Services.CreateAsyncScope();
                await retry.ServiceProvider.GetRequiredService<ConsentService>()
                    .EnsurePublishedAsync(document.Kind, document.Version, document.ContentHash, publishedAt);
            }
        }
    }
}
