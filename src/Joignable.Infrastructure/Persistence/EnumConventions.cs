using Joignable.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Joignable.Infrastructure.Persistence;

/// <summary>
/// Énumérations stockées en texte, avec une contrainte <c>CHECK</c> par colonne listant les valeurs
/// admises (spécifications §4). Ajouter une valeur à une énumération produit donc une migration.
/// </summary>
internal static class EnumConventions
{
    public static IReadOnlyList<Type> DomainEnums { get; } =
        typeof(UserStatus).Assembly.GetTypes()
            .Where(t => t.IsEnum && t.Namespace == typeof(UserStatus).Namespace)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToArray();

    public static void AddCheckConstraints(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            var table = entityType.GetTableName();
            if (table is null)
            {
                continue;
            }

            var storeObject = StoreObjectIdentifier.Table(table, entityType.GetSchema());
            foreach (var property in entityType.GetDeclaredProperties())
            {
                var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (!enumType.IsEnum)
                {
                    continue;
                }

                var column = property.GetColumnName(storeObject);
                var values = string.Join(", ", Enum.GetNames(enumType).Select(n => $"'{n}'"));
                modelBuilder.Entity(entityType.ClrType).ToTable(t =>
                    t.HasCheckConstraint($"CK_{table}_{column}", $"\"{column}\" IN ({values})"));
            }
        }
    }
}
