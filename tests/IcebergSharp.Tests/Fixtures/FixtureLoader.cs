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
    /// paths (e.g. "types/primitive-int.json") sorted ordinally. The sort is
    /// load-bearing — <c>xunit</c>'s <c>[MemberData]</c> stable-ordering depends
    /// on it for reproducible test ids across machines and runtimes.
    /// </summary>
    public static IEnumerable<string> EnumerateUnder(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        var prefix = $"{_asmRoot}{directory.Replace('/', '.').Replace('\\', '.')}.";
        const string Ext = ".json";

        return _asm.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(Ext, StringComparison.Ordinal))
            // Strip the dir prefix and the .json suffix; the rest is the bare
            // filename (no further dots in our fixtures, so this is safe).
            .Select(n => $"{directory}/{n.Substring(prefix.Length, n.Length - prefix.Length - Ext.Length)}{Ext}")
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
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
