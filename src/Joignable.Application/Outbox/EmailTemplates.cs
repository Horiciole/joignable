using System.Net;
using System.Text;

namespace Joignable.Application.Outbox;

/// <summary>E-mail prêt à partir : sujet, texte brut, HTML minimal.</summary>
public sealed record RenderedEmail(string Subject, string TextBody, string HtmlBody);

/// <summary>
/// Gabarit d’e-mail, en français. Il ne reçoit que des données sans coordonnées (liens, dates,
/// prénom du titulaire) et ne doit jamais afficher de numéro ni de nom de relation (spécifications §10).
/// </summary>
public interface IEmailTemplate
{
    string Name { get; }

    RenderedEmail Render(IReadOnlyDictionary<string, string> data);
}

/// <summary>Gabarits connus, par nom.</summary>
public sealed class EmailTemplateRegistry(IEnumerable<IEmailTemplate> templates)
{
    private readonly Dictionary<string, IEmailTemplate> _templates =
        templates.ToDictionary(t => t.Name, StringComparer.Ordinal);

    public bool Contains(string name) => _templates.ContainsKey(name);

    public IEmailTemplate Get(string name) =>
        _templates.TryGetValue(name, out var template)
            ? template
            : throw new KeyNotFoundException($"Gabarit d’e-mail inconnu : {name}.");
}

/// <summary>
/// Mise en forme commune : paragraphes de texte, lien d’action facultatif, pied de page. Le HTML est
/// minimal et entièrement encodé, sans image ni ressource externe.
/// </summary>
public static class EmailLayout
{
    private const string Footer =
        "Joignable n’est pas un service d’urgence officiel. Cet e-mail est automatique : merci de ne pas y répondre.";

    public static RenderedEmail Compose(string subject, IReadOnlyList<string> paragraphs, (string Label, string Url)? action = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentNullException.ThrowIfNull(paragraphs);

        var text = new StringBuilder();
        var html = new StringBuilder("<!doctype html><html lang=\"fr\"><body style=\"font-family:sans-serif;line-height:1.5\">");
        foreach (var paragraph in paragraphs)
        {
            text.Append(paragraph).Append("\n\n");
            html.Append("<p>").Append(WebUtility.HtmlEncode(paragraph)).Append("</p>");
        }

        if (action is { } a)
        {
            text.Append(a.Label).Append(" : ").Append(a.Url).Append("\n\n");
            html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(a.Url)).Append("\">")
                .Append(WebUtility.HtmlEncode(a.Label)).Append("</a></p>");
        }

        text.Append("--\n").Append(Footer).Append('\n');
        html.Append("<hr><p style=\"font-size:smaller;color:#555\">").Append(WebUtility.HtmlEncode(Footer)).Append("</p></body></html>");
        return new RenderedEmail(subject, text.ToString(), html.ToString());
    }
}

/// <summary>E-mail d’essai de la file d’envoi (contrôle de la configuration).</summary>
public sealed class TestEmailTemplate : IEmailTemplate
{
    public const string TemplateName = "Test";

    public string Name => TemplateName;

    public RenderedEmail Render(IReadOnlyDictionary<string, string> data) =>
        EmailLayout.Compose(
            "Joignable : e-mail d’essai",
            ["Cet e-mail confirme que Joignable peut envoyer des messages. Vous n’avez rien à faire."]);
}
