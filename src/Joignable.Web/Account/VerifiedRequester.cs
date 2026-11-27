using Joignable.Application.Identity;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;

namespace Joignable.Web.Account;

/// <summary>Demandeur vérifié : compte actif et pièce d’identité approuvée, lus en base (pas de reconnexion après l’approbation).</summary>
public sealed class VerifiedRequesterRequirement : IAuthorizationRequirement;

public sealed class VerifiedRequesterHandler(IUserRepository users, IdentityService identities) : AuthorizationHandler<VerifiedRequesterRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, VerifiedRequesterRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var userId = context.User.Id();
        if (await users.FindByIdAsync(userId) is { Status: UserStatus.Active } && await identities.IsApprovedAsync(userId))
        {
            context.Succeed(requirement);
        }
    }
}
