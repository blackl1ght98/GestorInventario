using System.Collections.Concurrent;

namespace GestorInventario.Shared.Utilities;

/// <summary>
/// Localiza carpetas y archivos a partir de una raíz conocida, sin que el
/// llamador tenga que escribir la ruta intermedia completa.
/// Pensado para usarse al arrancar (los resultados se cachean).
/// </summary>
public static class FilePathLocator
{
    private static readonly ConcurrentDictionary<(string Root, string Name, bool Recursive), string?> Cache = new();

    public static string Combine(string root, params string[] segments) =>
        Path.Combine(new[] { root }.Concat(segments).ToArray());

    public static string? FindDirectory(string root, string directoryName, bool recursive = true) =>
        Cache.GetOrAdd((root, directoryName, recursive), key =>
            Directory.EnumerateDirectories(
                key.Root,
                key.Name,
                key.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .OrderBy(path => path.Length)
                .FirstOrDefault());

    public static string? FindFile(string root, string fileName, bool recursive = true) =>
        Cache.GetOrAdd((root, fileName, recursive), key =>
            Directory.EnumerateFiles(
                key.Root,
                key.Name,
                key.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .FirstOrDefault());

    public static string RequireDirectory(string root, string directoryName, bool recursive = true) =>
        FindDirectory(root, directoryName, recursive)
        ?? throw new DirectoryNotFoundException(
            $"No se encontró la carpeta '{directoryName}' bajo '{root}'.");

    public static bool HasFiles(string directory, params string[] fileNames) =>
        Directory.Exists(directory) && fileNames.All(f => File.Exists(Path.Combine(directory, f)));

    /// <summary>
    /// Busca la carpeta por nombre, pero solo acepta una que contenga TODOS
    /// los archivos indicados. Evita elegir carpetas vacías de bin/ antiguos.
    /// </summary>
    public static string? FindDirectoryWithFiles(
        string root, string directoryName, params string[] fileNames) =>
        Directory.EnumerateDirectories(root, directoryName, SearchOption.AllDirectories)
            .OrderBy(path => path.Length)
            .FirstOrDefault(path => HasFiles(path, fileNames));

    private static readonly ConcurrentDictionary<(string Root, string Files), string?> ContentCache = new();

    /// <summary>
    /// Localiza una carpeta por su CONTENIDO: devuelve la más cercana que
    /// contenga todos los archivos, sin depender del nombre de la carpeta ni
    /// de la estructura intermedia.
    /// </summary>
    public static string? FindDirectoryContainingFiles(string root, params string[] fileNames)
    {
        var files = fileNames.OrderBy(f => f).ToArray();
        var key = (root, string.Join(";", files));

        return ContentCache.GetOrAdd(key, _ =>
            new[] { root }
                .Concat(Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
                .OrderBy(path => path.Length)
                .FirstOrDefault(path => HasFiles(path, files)));
    }

    /// <summary>
    /// Usa la ruta preferida si está completa; si no, busca por contenido en
    /// las raíces alternativas. Lanza una excepción clara si no hay ninguna.
    /// </summary>
    public static string RequireDirectoryContainingFiles(
        string preferred,
        IEnumerable<string> fallbackRoots,
        params string[] fileNames)
    {
        if (HasFiles(preferred, fileNames))
            return preferred;

        foreach (var root in fallbackRoots)
        {
            var encontrada = FindDirectoryContainingFiles(root, fileNames);
            if (encontrada is not null)
                return encontrada;
        }

        throw new DirectoryNotFoundException(
            "No se encontró ninguna carpeta con todos los archivos requeridos " +
            $"({string.Join(", ", fileNames)}). Revisadas: '{preferred}' y las raíces " +
            $"{string.Join(", ", fallbackRoots.Select(r => $"'{r}'"))}.");
    }
}
