using System.Reflection;

namespace IcebergSharp.Tests.Fixtures;

internal static class FixtureLoader
{
    private static readonly Assembly _asm = typeof(FixtureLoader).Assembly;
    private const string _asmRoot = "IcebergSharp.Tests.Fixtures.";

    /// <summary>Loads a fixture by its filesystem path under Fixtures/, e.g. "types/primitive-int.json".</summary>
    public static string Load(string relativePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(relativePath);
        var resourceName = ToResourceName(relativePath);
        return LoadResource(resourceName);
    }

    public static string LoadResource(string resourceName)
    {
        using Stream stream = _asm.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"missing embedded fixture '{resourceName}'");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Enumerates fixtures under a Fixtures/ subdirectory, returning their relative
    /// paths (e.g. "types/primitive-int.json") sorted ordinally.
    /// </summary>
    public static IEnumerable<string> EnumerateUnder(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        var prefix = $"{_asmRoot}{directory.Replace('/', '.').Replace('\\', '.')}.";
        const string Ext = ".json";

        foreach (var name in _asm.GetManifestResourceNames())
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || !name.EndsWith(Ext, StringComparison.Ordinal))
            {
                continue;
            }

            // Strip the dir prefix and the .json suffix; the rest is the bare filename
            // (no further dots in our fixtures, so this is safe).
            var bare = name.Substring(prefix.Length, name.Length - prefix.Length - Ext.Length);
            yield return $"{directory}/{bare}{Ext}";
        }
    }

    private static string ToResourceName(string relativePath)
    {
        var unified = relativePath.Replace('\\', '/');
        var lastSlash = unified.LastIndexOf('/');
        if (lastSlash < 0)
        {
            return $"{_asmRoot}{unified}";
        }

        var dir = unified[..lastSlash].Replace('/', '.');
        var file = unified[(lastSlash + 1)..];
        return $"{_asmRoot}{dir}.{file}";
    }
}
