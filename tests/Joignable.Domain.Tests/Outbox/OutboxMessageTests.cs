using Joignable.Application.Outbox;
using Joignable.Domain.Enums;
using Joignable.Domain.Outbox;

namespace Joignable.Domain.Tests.Outbox;

public sealed class OutboxMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 6, 0, 0, TimeSpan.Zero);

    private static OutboxMessage NewMessage() =>
        OutboxMessage.Create(Guid.CreateVersion7(), OutboxChannel.Email, [1, 2, 3], "Test", "{}", Now);

    [Fact]
    public void Nouveau_EstDuTouteSuite()
    {
        var message = NewMessage();

        Assert.Equal(OutboxStatus.Pending, message.Status);
        Assert.Equal(Now, message.NextAttemptAt);
        Assert.Equal(0, message.Attempts);
    }

    [Fact]
    public void EchecsTemporaires_Reprises1Puis5Puis30Minutes_PuisAbandon()
    {
        var message = NewMessage();

        Assert.False(message.RegisterFailure(Now, "serveur injoignable", transient: true));
        Assert.Equal(Now.AddMinutes(1), message.NextAttemptAt);
        Assert.False(message.RegisterFailure(Now, "serveur injoignable", transient: true));
        Assert.Equal(Now.AddMinutes(5), message.NextAttemptAt);
        Assert.False(message.RegisterFailure(Now, "serveur injoignable", transient: true));
        Assert.Equal(Now.AddMinutes(30), message.NextAttemptAt);
        Assert.Equal(OutboxStatus.Pending, message.Status);

        Assert.True(message.RegisterFailure(Now, "serveur injoignable", transient: true));
        Assert.Equal(OutboxStatus.Failed, message.Status);
        Assert.Equal(4, message.Attempts);
    }

    [Fact]
    public void EchecDefinitif_AbandonImmediat()
    {
        var message = NewMessage();

        Assert.True(message.RegisterFailure(Now, "destinataire refusé", transient: false));
        Assert.Equal(OutboxStatus.Failed, message.Status);
        Assert.Equal("destinataire refusé", message.LastError);
    }

    [Fact]
    public void Envoi_MarqueEnvoyeEtEffaceLErreur()
    {
        var message = NewMessage();
        message.RegisterFailure(Now, "serveur injoignable", transient: true);

        message.MarkSent(Now.AddMinutes(1));

        Assert.Equal(OutboxStatus.Sent, message.Status);
        Assert.Equal(Now.AddMinutes(1), message.SentAt);
        Assert.Null(message.LastError);
    }

    [Theory]
    [InlineData("personne@exemple.org", true)]
    [InlineData("+237 6 70 00 00 01", true)]
    [InlineData("670000001", true)]
    [InlineData("06.70.00.00.01", true)]
    [InlineData("https://joignable.net/journal", false)]
    [InlineData("le 21 novembre 2026 à 06 h 30", false)]
    [InlineData("Awa", false)]
    public void DonneesDeGabarit_CoordonneesDetectees(string value, bool expected)
    {
        Assert.Equal(expected, OutboxWriter.LooksLikeContact(value));
    }

    [Fact]
    public void Gabarit_HtmlEncodeEtTexteBrut()
    {
        var email = EmailLayout.Compose("Sujet", ["Un <b>accès</b> a eu lieu."], ("Voir le journal", "https://joignable.net/journal?a=1&b=2"));

        Assert.Contains("Un <b>accès</b> a eu lieu.", email.TextBody, StringComparison.Ordinal);
        Assert.Contains("Voir le journal : https://joignable.net/journal?a=1&b=2", email.TextBody, StringComparison.Ordinal);
        Assert.Contains("Un &lt;b&gt;acc", email.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://joignable.net/journal?a=1&amp;b=2\"", email.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("pas un service d’urgence officiel", email.TextBody, StringComparison.Ordinal);
    }
}
