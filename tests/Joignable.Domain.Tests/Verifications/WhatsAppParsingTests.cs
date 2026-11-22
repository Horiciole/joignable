using System.Text;
using Joignable.Application.Verifications;
using Joignable.Infrastructure.WhatsApp;

namespace Joignable.Domain.Tests.Verifications;

public sealed class WhatsAppParsingTests
{
    [Theory]
    [InlineData("Joignable : mon code est ABCD-EFGH", "ABCDEFGH")]
    [InlineData("abcd efgh", "ABCDEFGH")]
    [InlineData("ABCDEFGH", "ABCDEFGH")]
    [InlineData("  code\nK7M2-P9QR\n", "K7M2P9QR")]
    public void ExtractCandidates_TrouveLeCode(string text, string expected)
    {
        Assert.Contains(expected, VerificationCode.ExtractCandidates(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bonjour")]
    [InlineData("ABCDEFG")]
    public void ExtractCandidates_SansCode_RenvoieRien(string? text)
    {
        Assert.Empty(VerificationCode.ExtractCandidates(text));
    }

    [Fact]
    public void ExtractCandidates_TexteLong_LimiteLeNombreDeCandidats()
    {
        var text = string.Join(' ', Enumerable.Range(0, 100).Select(i => $"ABCD{i + 1000}"));
        Assert.Equal(10, VerificationCode.ExtractCandidates(text).Count);
    }

    [Fact]
    public void Format_GroupeParQuatre()
    {
        Assert.Equal("ABCD-EFGH", VerificationCode.Format("ABCDEFGH"));
    }

    [Fact]
    public void Signature_Valide_EstAcceptee()
    {
        var body = Encoding.UTF8.GetBytes("""{"object":"whatsapp_business_account"}""");
        var header = WhatsAppSignature.Compute(body, "secret");

        Assert.StartsWith("sha256=", header, StringComparison.Ordinal);
        Assert.True(WhatsAppSignature.IsValid(body, header, "secret"));
        Assert.True(WhatsAppSignature.IsValid(body, header.ToUpperInvariant().Replace("SHA256=", "sha256=", StringComparison.Ordinal), "secret"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256=")]
    [InlineData("sha256=zz")]
    [InlineData("sha1=abcdef")]
    [InlineData("sha256=0000000000000000000000000000000000000000000000000000000000000000")]
    public void Signature_Invalide_EstRefusee(string? header)
    {
        Assert.False(WhatsAppSignature.IsValid("{}"u8, header, "secret"));
    }

    [Fact]
    public void Signature_SansSecretConfigure_EstRefusee()
    {
        var header = WhatsAppSignature.Compute("{}"u8, "secret");
        Assert.False(WhatsAppSignature.IsValid("{}"u8, header, ""));
    }

    [Fact]
    public void Payload_LitLesMessagesTexteEtIgnoreLeReste()
    {
        var body = """
            {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[
              {"field":"messages","value":{"messaging_product":"whatsapp",
                "metadata":{"display_phone_number":"237600000000","phone_number_id":"PNID"},
                "messages":[
                  {"from":"237670000001","id":"wamid.A","timestamp":"1","type":"text","text":{"body":"ABCD-EFGH"}},
                  {"from":"237670000002","id":"wamid.B","timestamp":"1","type":"image","image":{"id":"x"}}
                ]}},
              {"field":"messages","value":{"metadata":{"phone_number_id":"PNID"},
                "statuses":[{"id":"wamid.C","status":"read"}]}}
            ]}]}
            """u8;

        var messages = WhatsAppPayload.ReadTextMessages(body, "PNID");

        Assert.Equal(2, messages.Count);
        Assert.Equal(new InboundWhatsAppMessage("wamid.A", "237670000001", "ABCD-EFGH"), messages[0]);
        Assert.Equal(new InboundWhatsAppMessage("wamid.B", "237670000002", null), messages[1]);
    }

    [Fact]
    public void Payload_AutreNumeroDeLApplication_EstIgnore()
    {
        var body = """
            {"entry":[{"changes":[{"value":{"metadata":{"phone_number_id":"AUTRE"},
              "messages":[{"from":"237670000001","id":"wamid.A","type":"text","text":{"body":"x"}}]}}]}]}
            """u8;

        Assert.Empty(WhatsAppPayload.ReadTextMessages(body, "PNID"));
        Assert.Single(WhatsAppPayload.ReadTextMessages(body, ""));
    }

    [Theory]
    [InlineData("pas du json")]
    [InlineData("[]")]
    [InlineData("""{"entry":"x"}""")]
    [InlineData("""{"entry":[{"changes":[{"value":{"messages":[{"from":"1"}]}}]}]}""")]
    public void Payload_Inattendu_NeLevePasDException(string json)
    {
        Assert.Empty(WhatsAppPayload.ReadTextMessages(Encoding.UTF8.GetBytes(json), null));
    }
}
