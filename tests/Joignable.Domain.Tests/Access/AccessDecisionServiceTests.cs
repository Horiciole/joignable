using Joignable.Domain.Access;
using Joignable.Domain.Enums;

namespace Joignable.Domain.Tests.Access;

/// <summary>Un test par ligne du tableau de décision (spécifications §7), plus des propriétés générales.</summary>
public sealed class AccessDecisionServiceTests
{
    private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Third = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Fourth = Guid.Parse("00000000-0000-0000-0000-000000000004");

    private readonly AccessDecisionService _service = new();

    private static AccessContext ValidContext(params RelationCandidate[] relations) => new()
    {
        RequesterStatus = UserStatus.Active,
        IdentityApproved = true,
        Reason = AccessReason.Unreachable,
        ReasonText = "Il ne répond plus depuis hier soir.",
        OathAccepted = true,
        QuotaExceeded = false,
        ValidatedRelations = relations.Length > 0 ? relations : [new(First, 1, RelationMode.Direct)],
    };

    [Theory]
    [InlineData(UserStatus.Suspended)]
    [InlineData(UserStatus.Banned)]
    public void Regle1_DemandeurSuspenduOuBanni_EstRefuse(UserStatus status)
    {
        var decision = _service.Decide(ValidContext() with { RequesterStatus = status, IdentityApproved = false });

        Assert.Equal(new AccessDecision.Deny(DenyReason.AccountSuspended), decision);
    }

    [Fact]
    public void Regle2_IdentiteNonApprouvee_EstRefusee()
    {
        var decision = _service.Decide(ValidContext() with { IdentityApproved = false, OathAccepted = false });

        Assert.Equal(new AccessDecision.Deny(DenyReason.IdentityRequired), decision);
    }

    [Fact]
    public void Regle3_MotifAbsent_EstRefuse()
    {
        var decision = _service.Decide(ValidContext() with { Reason = null });

        Assert.Equal(new AccessDecision.Deny(DenyReason.InvalidRequest), decision);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Regle3_MotifAutreSansExplication_EstRefuse(string? text)
    {
        var decision = _service.Decide(ValidContext() with { Reason = AccessReason.Other, ReasonText = text });

        Assert.Equal(new AccessDecision.Deny(DenyReason.InvalidRequest), decision);
    }

    [Fact]
    public void Regle3_DeclarationNonCochee_EstRefusee()
    {
        var decision = _service.Decide(ValidContext() with { OathAccepted = false });

        Assert.Equal(new AccessDecision.Deny(DenyReason.InvalidRequest), decision);
    }

    [Fact]
    public void Regle4_QuotaDepasse_EstRefuse()
    {
        var decision = _service.Decide(ValidContext() with { QuotaExceeded = true });

        Assert.Equal(new AccessDecision.Deny(DenyReason.QuotaExceeded), decision);
    }

    [Fact]
    public void Regle5_AucuneRelationValidee_EstRefusee()
    {
        var decision = _service.Decide(ValidContext() with { ValidatedRelations = [] });

        Assert.Equal(new AccessDecision.Deny(DenyReason.NoContact), decision);
    }

    [Fact]
    public void Regle6_RelationPrioritaireDirecte_EstRevelee()
    {
        var context = ValidContext(
            new(Second, 2, RelationMode.Direct),
            new(First, 1, RelationMode.Direct));

        Assert.Equal(new AccessDecision.RevealOne(First), _service.Decide(context));
    }

    [Fact]
    public void Regle7_RelationPrioritaireEnRelais_EstRelayee()
    {
        var context = ValidContext(
            new(First, 1, RelationMode.Relay),
            new(Second, 2, RelationMode.Direct));

        Assert.Equal(new AccessDecision.Relay(First), _service.Decide(context));
    }

    [Fact]
    public void Regle8_ContactSuivantAvecConfirmation_PasseALaRelationSuivante()
    {
        var context = ValidContext(
            new(First, 1, RelationMode.Direct),
            new(Second, 2, RelationMode.Relay)) with
        {
            AlreadyShown = [First],
            PreviousDidNotAnswer = true,
        };

        Assert.Equal(new AccessDecision.Relay(Second), _service.Decide(context));
    }

    [Fact]
    public void Regle8_ContactSuivantSansConfirmation_EstRefuse()
    {
        var context = ValidContext(
            new(First, 1, RelationMode.Direct),
            new(Second, 2, RelationMode.Direct)) with
        {
            AlreadyShown = [First],
            PreviousDidNotAnswer = false,
        };

        Assert.Equal(new AccessDecision.Deny(DenyReason.InvalidRequest), _service.Decide(context));
    }

    [Fact]
    public void Regle8_PlafondDeContactsParDemande_EstRespecte()
    {
        var context = ValidContext(
            new(First, 1, RelationMode.Direct),
            new(Second, 2, RelationMode.Direct),
            new(Third, 3, RelationMode.Direct),
            new(Fourth, 4, RelationMode.Direct)) with
        {
            AlreadyShown = [First, Second, Third],
            PreviousDidNotAnswer = true,
            MaxContactsPerRequest = 3,
        };

        Assert.Equal(new AccessDecision.Deny(DenyReason.ContactLimitReached), _service.Decide(context));
    }

    [Fact]
    public void Regle8_ToutesLesRelationsDejaMontrees_PlusDeContact()
    {
        var context = ValidContext(new RelationCandidate(First, 1, RelationMode.Direct)) with
        {
            AlreadyShown = [First],
            PreviousDidNotAnswer = true,
        };

        Assert.Equal(new AccessDecision.Deny(DenyReason.NoContact), _service.Decide(context));
    }

    [Fact]
    public void Propriete_JamaisUneRelationDejaMontree()
    {
        var relations = Enumerable.Range(1, 6)
            .Select(i => new RelationCandidate(Guid.NewGuid(), i, i % 2 == 0 ? RelationMode.Relay : RelationMode.Direct))
            .ToArray();
        var shown = new List<Guid>();

        for (var step = 0; step < 10; step++)
        {
            var decision = _service.Decide(ValidContext(relations) with
            {
                AlreadyShown = shown.ToArray(),
                PreviousDidNotAnswer = shown.Count > 0,
                MaxContactsPerRequest = 10,
            });

            var id = decision switch
            {
                AccessDecision.RevealOne r => r.RelationId,
                AccessDecision.Relay r => r.RelationId,
                _ => (Guid?)null,
            };

            if (id is null)
            {
                break;
            }

            Assert.DoesNotContain(id.Value, shown);
            shown.Add(id.Value);
        }

        Assert.Equal(relations.OrderBy(r => r.Priority).Select(r => r.Id), shown);
    }
}
