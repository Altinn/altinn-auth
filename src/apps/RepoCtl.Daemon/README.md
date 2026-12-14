# RepoCtl.Daemon

TL;DR: A .NET Generic Host that watches configured Flux Kustomizations and logs their status changes. GitHub reporting is not implemented yet.

Drafted with AI assistance. Human reader: unconfirmed.

Configure the objects in `src/RepoCtl.Daemon/appsettings.json`, for example:

```json
{
  "KustomizationWatch": {
    "Namespaces": {
      "product-access-management": {
        "Kustomizations": {
          "deploy": { "Enabled": true },
          "another-kustomization": { "Enabled": false }
        }
      },
      "another-product": {
        "Enabled": false,
        "Kustomizations": {
          "deploy": { "Enabled": true }
        }
      }
    }
  }
}
```

Namespaces and Kustomizations are dictionaries keyed by their Kubernetes names. `Enabled` defaults to `true` at both levels. Configuration providers merge entries by key, so an override can set `KustomizationWatch:Namespaces:product-access-management:Enabled=false` to disable that namespace, or `KustomizationWatch:Namespaces:product-access-management:Kustomizations:deploy:Enabled=false` to disable only that object. A namespace with no enabled objects opens no watch; an empty or fully disabled configuration is valid and leaves the daemon idle. Configuration is read at startup; restart after changing it. Environment variables use double underscores in place of colons.

Run locally with a kubeconfig (the current context is used), or provide targets on the command line:

```bash
dotnet run --project src/apps/RepoCtl.Daemon/src/RepoCtl.Daemon -- \
  --KustomizationWatch:Namespaces:product-access-management:Kustomizations:deploy:Enabled=true
```

In a cluster, the Kubernetes client can use the pod's service account. Grant `get`, `list` and `watch` permissions for `kustomizations` in the `kustomize.toolkit.fluxcd.io` API group in each configured namespace. A RoleBinding in each namespace can grant a shared service account access without granting access to all namespaces.

Each configured namespace has one list/watch connection. The daemon receives Kustomizations in that namespace and filters configured names locally, so permissions must allow listing and watching all Kustomizations in each configured namespace. It logs readiness using the `Ready` condition, matching the Kubernetes READY column (`True`, `False`, or `Unknown` when unavailable), with the condition's reason and message for context. Logs also include the origin revision from the history entry whose `metadata.revision` matches `status.lastAttemptedRevision`. No matching entry or missing origin metadata leaves the origin revision unknown, including failures before Flux records history.

Only the last readiness and resolved origin revision are retained per object. A log is produced initially or when either changes. Changes to other fields, including reasons and messages, do not produce logs on their own. Absence/deletion is logged separately.

Each watch connection has a randomized timeout between five and ten minutes to spread reconnection load. Watches resume from their resource version when the connection closes normally. Errors, including an expired resource version, cause a relist after five seconds. An unchanged status is suppressed across reconnects; intermediate changes during a failed connection may be lost. Ctrl+C or SIGTERM cancels all watches and stops the host.

Deployment is configured only for AT22. `syncroot/at22` selects the `repo-ctl-daemon-manifests:at22` OCI artifact and applies `manifests/deploy/at22`. The remaining environment overlays (`at23`, `at24`, `tt02`, `yt01`, `prod`) intentionally contain no resources.

The daemon runs in `product-repo-ctl-daemon`, initially watching its own `deploy` Kustomization. The deployment bundle includes its service account and grants it `get`, `list` and `watch` access to Kustomizations through a Role and RoleBinding in that namespace.

AT22 configuration is stored in `manifests/deploy/at22/config/appsettings.Production.json`. Kustomize creates a ConfigMap containing that JSON file, which is mounted read-only at `/app/appsettings.Production.json`. The Generic Host loads it automatically in its default Production environment, over the image's base `appsettings.json`. The ConfigMap name includes a content hash, so configuration changes roll out a new pod.

Before publishing the syncroot, platform must provision/onboard `product-repo-ctl-daemon`. No GitHub credentials or reporting permissions are needed for this logging-only deployment. Publishing and cluster reconciliation are separate steps from these checked-in manifests.

Render the active overlays locally:

```bash
kustomize build src/apps/RepoCtl.Daemon/syncroot/at22
kustomize build src/apps/RepoCtl.Daemon/manifests/deploy/at22
```
