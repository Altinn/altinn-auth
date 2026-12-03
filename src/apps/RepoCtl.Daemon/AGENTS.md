# AGENTS.md — RepoCtl.Daemon

## What this is

TL;DR: This vertical watches configured Flux Kustomizations and logs their status changes. Follow the root [AGENTS.md](../../../AGENTS.md).

Drafted with AI assistance. Human reader: unconfirmed.

## Commands

```bash
dotnet build src/apps/RepoCtl.Daemon/RepoCtl.Daemon.slnx -c Release -warnaserror
dotnet run --project src/apps/RepoCtl.Daemon/src/RepoCtl.Daemon
```

## Critical workflow rules

Only AT22 is wired for deployment. Other environment overlays must stay empty until enabled explicitly. `manifests/deploy/at22` includes the service account and namespace-scoped watch permissions in `product-repo-ctl-daemon`, initially watching its own `deploy` Kustomization. Configuration comes from `config/appsettings.Production.json`, mounted at `/app/appsettings.Production.json` through a generated ConfigMap. There is no pre-deploy stage. Watching another namespace later also requires RBAC there.

## Where things live

The executable lives in `src/RepoCtl.Daemon`. It inherits the shared build and package settings. `KustomizationWatch:Namespaces` is a dictionary keyed by namespace, with nested `Kustomizations` dictionaries keyed by object name. Both levels default `Enabled` to true; merged configuration can disable an entry with `Enabled: false`. No watch is started for a disabled namespace or one with no enabled Kustomizations. See [README.md](README.md) for configuration and permissions. GitHub reporting is not implemented yet.

## Landmines

`KustomizationWatcher` uses one watch per namespace and filters configured names locally. It retains only readiness and the resolved origin revision per object, logging when either changes. Logs include the Ready condition's reason and message. Missing readiness is `Unknown`, and absence/deletion is tracked separately. Minimal models in `Kustomization.cs` reuse Kubernetes `V1Condition`. Resolve the origin revision only from history metadata whose `revision` matches `lastAttemptedRevision`; no match means unknown. It uses conditions rather than Kubernetes Events. Keep the list/watch resource-version handoff, reconnect handling and cancellation intact. Readiness mirrors the READY column; it does not check whether the condition refers to the latest generation.
