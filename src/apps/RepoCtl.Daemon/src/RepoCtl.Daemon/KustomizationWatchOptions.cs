using System.Text.RegularExpressions;

namespace RepoCtl.Daemon;

/// <summary>
/// Configures the Flux Kustomizations to watch.
/// </summary>
internal sealed partial class KustomizationWatchOptions
{
    public Dictionary<string, NamespaceWatchOptions> Namespaces { get; set; } = new(StringComparer.Ordinal);

    public bool IsValid()
    {
        return Namespaces.All(entry => IsName(entry.Key, maxLength: 63, NamespacePattern)
            && entry.Value is not null
            && entry.Value.Kustomizations.All(target => IsName(target.Key, maxLength: 253, NamePattern) && target.Value is not null));
    }

    [GeneratedRegex("^[a-z0-9]([-a-z0-9]*[a-z0-9])?$")]
    private static partial Regex NamespacePattern { get; }

    [GeneratedRegex("^[a-z0-9]([-a-z0-9.]*[a-z0-9])?$")]
    private static partial Regex NamePattern { get; }

    private static bool IsName(string? value, int maxLength, Regex pattern)
        => !string.IsNullOrEmpty(value) && value.Length <= maxLength && pattern.IsMatch(value);
}

internal sealed class NamespaceWatchOptions
{
    public bool Enabled { get; set; } = true;

    public Dictionary<string, KustomizationWatchTargetOptions> Kustomizations { get; set; } = new(StringComparer.Ordinal);
}

internal sealed class KustomizationWatchTargetOptions
{
    public bool Enabled { get; set; } = true;
}
