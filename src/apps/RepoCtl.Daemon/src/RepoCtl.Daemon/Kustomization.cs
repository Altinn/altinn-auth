using System.Text.Json.Serialization;
using k8s.Models;

namespace RepoCtl.Daemon;

internal sealed class Kustomization
{
    [JsonPropertyName("metadata")]
    public KustomizationMetadata Metadata { get; set; } = new();

    [JsonPropertyName("status")]
    public KustomizationStatus? Status { get; set; }
}

internal sealed class KustomizationList
{
    [JsonPropertyName("metadata")]
    public KustomizationMetadata Metadata { get; set; } = new();

    [JsonPropertyName("items")]
    public List<Kustomization> Items { get; set; } = [];
}

internal sealed class KustomizationMetadata
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }
}

internal sealed class KustomizationStatus
{
    [JsonPropertyName("conditions")]
    public List<V1Condition>? Conditions { get; set; }

    [JsonPropertyName("lastAttemptedRevision")]
    public string? LastAttemptedRevision { get; set; }

    [JsonIgnore]
    public string? LastAttemptedOriginRevision
        => string.IsNullOrEmpty(LastAttemptedRevision)
            ? null
            : History?.FirstOrDefault(entry => entry.Metadata?.Revision == LastAttemptedRevision)?.Metadata?.OriginRevision;

    [JsonPropertyName("history")]
    public List<KustomizationHistoryEntry>? History { get; set; }
}

internal sealed class KustomizationHistoryEntry
{
    [JsonPropertyName("metadata")]
    public KustomizationHistoryMetadata? Metadata { get; set; }
}

internal sealed class KustomizationHistoryMetadata
{
    [JsonPropertyName("revision")]
    public string? Revision { get; set; }

    [JsonPropertyName("originRevision")]
    public string? OriginRevision { get; set; }
}
