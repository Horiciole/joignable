using Joignable.Web.Infrastructure;
using Serilog.Events;
using Serilog.Parsing;

namespace Joignable.Web.IntegrationTests;

public sealed class LogMaskingTests
{
    [Theory]
    [InlineData("Phone", true)]
    [InlineData("PhoneE164", true)]
    [InlineData("RecipientEmail", true)]
    [InlineData("Numero", true)]
    [InlineData("RequestId", false)]
    [InlineData("ProfileId", false)]
    public void ProprietesSensibles_SontReconnues(string name, bool expected)
    {
        Assert.Equal(expected, SensitivePropertyMasker.IsSensitive(name));
    }

    [Fact]
    public void ProprieteTelephone_EstMasqueeDansLeJournal()
    {
        var template = new MessageTemplateParser().Parse("Vérification pour {Phone} ({VerificationId})");
        var logEvent = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, template,
        [
            new LogEventProperty("Phone", new ScalarValue("+237690000012")),
            new LogEventProperty("VerificationId", new ScalarValue("abc")),
        ]);

        new SensitivePropertyMasker().Enrich(logEvent, null!);

        var rendered = logEvent.RenderMessage(System.Globalization.CultureInfo.InvariantCulture);
        Assert.DoesNotContain("690000012", rendered, StringComparison.Ordinal);
        Assert.Contains("abc", rendered, StringComparison.Ordinal);
    }
}
