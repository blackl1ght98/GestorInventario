using System.Text.Json;
using System.Text.RegularExpressions;

namespace GestorInventario.Shared.Security;

/// <summary>
/// Regla individual de la política de contraseñas.
/// <see cref="ClientPattern"/> es una expresión regular compatible con JavaScript:
/// el servidor y el cliente evalúan exactamente la misma regla.
/// </summary>
public sealed record PasswordRequirement(
    string Key,
    string Description,
    string ErrorMessage,
    string? ClientPattern,
    Func<string, bool> IsSatisfied);

/// <summary>
/// Fuente única de verdad de la política de contraseñas.
/// El servidor valida con <see cref="Validate"/> y las vistas/JS consumen
/// <see cref="ToClientJson"/>, de modo que no existe una copia de las reglas
/// en cada capa.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Todas las reglas. El orden determina qué error se devuelve primero.</summary>
    public static IReadOnlyList<PasswordRequirement> Requirements { get; } =
    [
        new PasswordRequirement(
            "length",
            $"Entre {MinLength} y {MaxLength} caracteres",
            $"La contraseña debe tener entre {MinLength} y {MaxLength} caracteres.",
            null,
            password => password.Length is >= MinLength and <= MaxLength),
        new PasswordRequirement(
            "uppercase",
            "Al menos una mayúscula (A-Z)",
            "La contraseña debe contener al menos una letra mayúscula.",
            "[A-Z]",
            password => HasMatch("[A-Z]", password)),
        new PasswordRequirement(
            "lowercase",
            "Al menos una minúscula (a-z)",
            "La contraseña debe contener al menos una letra minúscula.",
            "[a-z]",
            password => HasMatch("[a-z]", password)),
        new PasswordRequirement(
            "number",
            "Al menos un número (0-9)",
            "La contraseña debe contener al menos un número.",
            "[0-9]",
            password => HasMatch("[0-9]", password)),
        new PasswordRequirement(
            "special",
            "Al menos un carácter especial (@#$%^&*)",
            "La contraseña debe contener al menos un carácter especial (!@#$%^&* etc.).",
            "[^A-Za-z0-9]",
            password => HasMatch("[^A-Za-z0-9]", password))
    ];

    /// <summary>
    /// Reglas que se muestran al usuario en el navegador. Son las mismas que
    /// valida el servidor: no hay una política distinta por capa.
    /// </summary>
    public static IReadOnlyList<PasswordRequirement> ClientRequirements { get; } = Requirements;

    /// <summary>
    /// Devuelve el mensaje de la primera regla incumplida, o <c>null</c> si la
    /// contraseña cumple toda la política.
    /// </summary>
    public static string? Validate(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return "La contraseña es requerida.";

        foreach (var requirement in Requirements)
        {
            if (!requirement.IsSatisfied(password))
                return requirement.ErrorMessage;
        }

        return null;
    }

    /// <summary>
    /// Serializa la política para el navegador. El JS no contiene ninguna regla
    /// propia: lee este JSON y evalúa los mismos patrones que el servidor.
    /// </summary>
    public static string ToClientJson() =>
        JsonSerializer.Serialize(
            new ClientPasswordPolicy(
                MinLength,
                MaxLength,
                ClientRequirements
                    .Where(requirement => requirement.ClientPattern is not null)
                    .Select(requirement => new ClientPasswordRule(
                        requirement.Key, requirement.ClientPattern!, requirement.Description))
                    .ToArray()),
            JsonOptions);

    private static bool HasMatch(string pattern, string password) =>
        Regex.IsMatch(password, pattern, RegexOptions.CultureInvariant);
}

/// <summary>Contrato JSON que consume <c>password-strength.js</c>.</summary>
public sealed record ClientPasswordPolicy(int MinLength, int MaxLength, IReadOnlyList<ClientPasswordRule> Rules);

public sealed record ClientPasswordRule(string Key, string Pattern, string Description);
