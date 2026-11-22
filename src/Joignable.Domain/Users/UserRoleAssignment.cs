using Joignable.Domain.Enums;

namespace Joignable.Domain.Users;

/// <summary>Ligne de la table <c>UserRoles</c> : un rôle détenu par un utilisateur.</summary>
public sealed class UserRoleAssignment
{
    internal UserRoleAssignment(Guid userId, UserRole role)
    {
        UserId = userId;
        Role = role;
    }

    public Guid UserId { get; private set; }

    public UserRole Role { get; private set; }
}
