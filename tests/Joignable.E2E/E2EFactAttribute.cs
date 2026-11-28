namespace Joignable.E2E;

/// <summary>
/// Test de parcours complet : ignoré tant que <c>JOIGNABLE_E2E_BASE_URL</c> n’est pas définie
/// (par exemple <c>http://localhost:5080</c> avec l’application lancée).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2EFactAttribute : FactAttribute
{
    public const string BaseUrlVariable = "JOIGNABLE_E2E_BASE_URL";

    public E2EFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BaseUrlVariable)))
        {
            Skip = $"Définir {BaseUrlVariable} pour lancer les parcours complets.";
        }
    }

    public static Uri BaseUrl => new(Environment.GetEnvironmentVariable(BaseUrlVariable)!);
}

/// <summary>Variante paramétrée de <see cref="E2EFactAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2ETheoryAttribute : TheoryAttribute
{
    public E2ETheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(E2EFactAttribute.BaseUrlVariable)))
        {
            Skip = $"Définir {E2EFactAttribute.BaseUrlVariable} pour lancer les parcours complets.";
        }
    }
}
