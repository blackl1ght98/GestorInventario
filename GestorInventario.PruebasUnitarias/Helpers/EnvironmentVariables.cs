namespace GestorInventario.PruebasUnitarias.Helpers;

/// <summary>
/// Colección serial: los tests que cambian variables de entorno no pueden
/// ejecutarse en paralelo con otros tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class EnvironmentVariablesCollection
{
    public const string Name = "EnvironmentVariables";
}

/// <summary>
/// Fija temporalmente variables de entorno y las restaura al dispose.
/// </summary>
public sealed class EnvironmentVariableScope : IDisposable
{
    private readonly List<(string Key, string? Value)> _original = new();

    public EnvironmentVariableScope(params (string Key, string? Value)[] variables)
    {
        foreach (var (key, value) in variables)
        {
            _original.Add((key, Environment.GetEnvironmentVariable(key)));
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    public void Dispose()
    {
        foreach (var (key, value) in _original)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
