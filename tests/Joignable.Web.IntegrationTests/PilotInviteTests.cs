using Joignable.Application.Abstractions;
using Joignable.Application.Invites;
using Joignable.Application.Users;
using Joignable.Web.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Web.IntegrationTests;

/// <summary>Codes d’invitation du pilote (JOI-017).</summary>
[Collection(WebFixtureGroup.Name)]
public sealed class PilotInviteTests(JoignableFactory factory)
{
    private static int _sequence;

    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private async Task<Guid> NewUserAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
        var user = contacts.NewUser($"+2376{Interlocked.Increment(ref _sequence) + 80000000:D8}");
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return user.Id;
    }

    private async Task<string> NewCodeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var codes = await scope.ServiceProvider.GetRequiredService<PilotInviteService>()
            .CreateBatchAsync(1, TimeSpan.FromDays(1), null);
        return Assert.Single(codes);
    }

    private async Task<bool> ConsumeAsync(string code, Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PilotInviteService>().TryConsumeAsync(code, userId);
    }

    [Fact]
    public async Task Code_NeSertQuUneFois_MemeAvecDeuxInscriptionsSimultanees()
    {
        var code = await NewCodeAsync();
        var first = await NewUserAsync();
        var second = await NewUserAsync();

        // Plusieurs essais pour laisser une vraie chance à la concurrence.
        var results = await Task.WhenAll(
            ConsumeAsync(code, first), ConsumeAsync(code, second),
            ConsumeAsync(code, first), ConsumeAsync(code, second));

        Assert.Equal(1, results.Count(r => r));
        Assert.False(await ConsumeAsync(code, first));
    }

    [Fact]
    public async Task Code_SaisiEnMinusculesAvecEspaces_EstAccepte()
    {
        var code = await NewCodeAsync();
        await using var scope = Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<PilotInviteService>();

        var typed = $"  {code.Replace('-', ' ').ToLowerInvariant()} ";
        Assert.True(await service.IsValidAsync(typed));
        Assert.True(await service.TryConsumeAsync(typed, await NewUserAsync()));
        Assert.False(await service.IsValidAsync(code));
    }

    [Fact]
    public async Task CodeInconnu_EstRefuse()
    {
        await using var scope = Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<PilotInviteService>();
        Assert.False(await service.IsValidAsync("ABCD-EFGH-JKMN"));
        Assert.False(await service.IsValidAsync("trop-court"));
        Assert.False(await service.TryConsumeAsync("ABCD-EFGH-JKMN", Guid.CreateVersion7()));
    }

    [Fact]
    public async Task Commande_CreeLeNombreDemandeDeCodesUtilisables()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = await AdminCommands.RunAsync(
            Services, ["invitations", "creer", "--nombre", "3", "--jours", "10"], output, error);

        Assert.Equal(0, exit);
        var codes = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(3, codes.Length);
        Assert.All(codes, c => Assert.Matches("^[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}$", c));

        await using var scope = Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<PilotInviteService>().IsValidAsync(codes[0]));
    }

    [Theory]
    [InlineData("invitations")]
    [InlineData("invitations creer --nombre 0")]
    [InlineData("invitations creer --nombre 501")]
    [InlineData("invitations creer --jours abc")]
    [InlineData("email")]
    [InlineData("email tester pas-une-adresse")]
    public async Task Commande_ArgumentsInvalides_AfficheLUsage(string commandLine)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = await AdminCommands.RunAsync(Services, commandLine.Split(' '), output, error);

        Assert.Equal(2, exit);
        Assert.Empty(output.ToString());
        Assert.Contains("Usage", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CommandeEmail_SansSmtpConfigure_EchoueSansRienEnvoyer()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = await AdminCommands.RunAsync(Services, ["email", "tester", "essai@exemple.test"], output, error);

        Assert.Equal(1, exit);
        Assert.Contains("SMTP non configuré", error.ToString(), StringComparison.Ordinal);
    }
}
