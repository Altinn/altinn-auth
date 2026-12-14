using System.Collections.Frozen;
using System.Text.Json;
using k8s;
using k8s.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace RepoCtl.Daemon;

/// <summary>
/// Watches configured Flux Kustomizations and logs their status changes.
/// </summary>
internal sealed partial class KustomizationWatcher(
    IKubernetes client,
    IOptions<KustomizationWatchOptions> options,
    ILogger<KustomizationWatcher> logger)
    : BackgroundService
{
    private const string Group = "kustomize.toolkit.fluxcd.io";
    private const string Version = "v1";
    private const string Plural = "kustomizations";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(options.Value.Namespaces
            .Where(entry => entry.Value.Enabled)
            .Select(entry => (
                Namespace: entry.Key,
                Names: entry.Value.Kustomizations
                    .Where(target => target.Value.Enabled)
                    .Select(target => target.Key)
                    .ToFrozenSet(StringComparer.Ordinal)))
            .Where(entry => entry.Names.Count > 0)
            .Select(entry => WatchNamespaceAsync(
                entry.Namespace,
                entry.Names,
                stoppingToken)));

    private async Task WatchNamespaceAsync(string ns, FrozenSet<string> names, CancellationToken stoppingToken)
    {
        string? resourceVersion = null;
        Dictionary<string, (string Ready, string? OriginRevision)?> observed = new(StringComparer.Ordinal);

        LogWatching(logger, ns);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (resourceVersion is null)
                {
                    // List first, then watch from the list's version to avoid a gap between the two requests.
                    KustomizationList list = await client.CustomObjects.ListNamespacedCustomObjectAsync<KustomizationList>(
                        Group, Version, ns, Plural,
                        cancellationToken: stoppingToken);

                    resourceVersion = list.Metadata.ResourceVersion;
                    HashSet<string> found = new(StringComparer.Ordinal);
                    foreach (Kustomization item in list.Items)
                    {
                        string? name = item.Metadata.Name;
                        if (name is not null && names.Contains(name))
                        {
                            found.Add(name);
                            ReportStatus(name, item);
                        }
                    }

                    foreach (string name in names.Except(found))
                    {
                        ReportMissing(name);
                    }
                }

                var events = client.CustomObjects.WatchListNamespacedCustomObjectAsync(
                    Group, Version, ns, Plural,
                    resourceVersion: resourceVersion,
                    timeoutSeconds: Random.Shared.Next(300, 600),
                    allowWatchBookmarks: true,
                    onError: error => throw new IOException("Kubernetes watch failed.", error),
                    cancellationToken: stoppingToken);

                await foreach ((WatchEventType type, object item) in events)
                {
                    Kustomization resource = item switch
                    {
                        Kustomization typed => typed,
                        JsonElement element => KubernetesJson.Deserialize<Kustomization>(element),
                        _ => KubernetesJson.Deserialize<Kustomization>(KubernetesJson.Serialize(item)),
                    };
                    resourceVersion = resource.Metadata.ResourceVersion;

                    // Bookmarks and events for unconfigured objects still advance the namespace's cursor.
                    if (type == WatchEventType.Bookmark)
                    {
                        continue;
                    }

                    string? name = resource.Metadata.Name;
                    if (name is null || !names.Contains(name))
                    {
                        continue;
                    }

                    if (type == WatchEventType.Deleted)
                    {
                        ReportMissing(name);
                    }
                    else if (type is WatchEventType.Added or WatchEventType.Modified)
                    {
                        ReportStatus(name, resource);
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // Relist after errors, including an expired resource version (HTTP 410).
                resourceVersion = null;
                LogWatchFailed(logger, exception, ns);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        void ReportStatus(string name, Kustomization resource)
        {
            V1Condition? condition = resource.Status?.Conditions?.FirstOrDefault(condition => condition.Type == "Ready");
            string ready = condition?.Status ?? "Unknown";
            string? originRevision = resource.Status?.LastAttemptedOriginRevision;
            var current = (ready, originRevision);

            if (observed.TryGetValue(name, out var previous) && current == previous)
            {
                return;
            }

            LogStatusChanged(logger, ns, name, ready, condition?.Reason, condition?.Message, originRevision);
            observed[name] = current;
        }

        void ReportMissing(string name)
        {
            if (!observed.TryGetValue(name, out var previous) || previous is not null)
            {
                LogMissing(logger, ns, name);
            }

            observed[name] = null;
        }
    }

    [LoggerMessage(1, LogLevel.Information, "Watching Kustomizations in namespace {Namespace}")]
    private static partial void LogWatching(ILogger logger, string @namespace);

    [LoggerMessage(2, LogLevel.Information, "Kustomization {Namespace}/{Name}: Ready={Ready}, Reason={Reason}, Message={Message}, OriginRevision={OriginRevision}")]
    private static partial void LogStatusChanged(ILogger logger, string @namespace, string name, string ready, string? reason, string? message, string? originRevision);

    [LoggerMessage(3, LogLevel.Information, "Kustomization {Namespace}/{Name} is absent or was deleted")]
    private static partial void LogMissing(ILogger logger, string @namespace, string name);

    [LoggerMessage(4, LogLevel.Warning, "Watch failed for Kustomizations in namespace {Namespace}; relisting in 5 seconds")]
    private static partial void LogWatchFailed(ILogger logger, Exception exception, string @namespace);
}
