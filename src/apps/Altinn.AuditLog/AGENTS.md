# AGENTS.md - Altinn.AuditLog

Guide for AI agents working in this vertical. Humans: see [README.md](README.md).

## What this is

A .NET 10 service that stores Altinn 3's authentication and authorization events in PostgreSQL. It reads them from two Azure Storage Queues in batches. The producers are Authorization (the PDP) and Authentication. It runs on Azure Container Apps.

## Commands

```bash
dotnet build src/apps/Altinn.AuditLog/Altinn.AuditLog.slnx
dotnet test src/apps/Altinn.AuditLog/Altinn.AuditLog.slnx    # needs a container runtime

# Image, from the repository root
docker build -f src/apps/Altinn.AuditLog/Dockerfile .
```

## Critical workflow rules

- Build with `-warnaserror`. The vertical has no warnings and no list of exempted ones, so keep it that way.
- Run `repoctl solutions update` after adding or removing a project. The `.slnx` files are generated.

## Where things live

| Path | Contents |
| --- | --- |
| `src/Altinn.Auth.AuditLog` | Host, controllers, health checks, appsettings per environment |
| `src/Altinn.Auth.AuditLog/Queue` | The queue consumer: polling, retries, circuit breaker, poison queue, metrics |
| `src/Altinn.Auth.AuditLog/Services` | Background job that creates the monthly partitions |
| `src/Altinn.Auth.AuditLog.Core` | Models, services, message decoders |
| `src/Altinn.Auth.AuditLog.Persistence` | Repositories, and the SQL migrations in `Migration/` |
| `test/Altinn.Auth.AuditLog.Tests` | All tests |

## Landmines

- **Merging to `main` deploys to at22, at23, at24 and yt01** when the build includes this vertical. It runs on Azure Container Apps, not Flux: the `containerApp` section in `conf.json` controls it, see the [deploy-apps README](../../../.github/actions/deploy-apps/README.md#container-apps).
- **This vertical is a build island**: its own `Directory.Build.props` and `.targets`, `Directory.Packages.props` with central package management off (versions are in the csproj files), and an `.editorconfig` with `root = true`. Do not merge it into shared build files.
- **The queue messages are a contract with the producers.** The decoders in `src/Altinn.Auth.AuditLog.Core/Queue` handle both plain JSON and versioned, compressed messages. Messages already on a queue must still decode after a change.
- **Do not turn failures into poison messages.** Data errors go to the poison queue, and so does any message dequeued more than `MaxDequeueCount` times, whatever the cause. Otherwise transient and systemic failures leave the messages on the queue, because a poisoned message is an audit event that is missing from the database. See the retry design in [README.md](README.md).
- **Delivery is at least once**, so the same event can be stored twice.
- **The migrations run at startup** and are embedded in the Persistence assembly. Add a new `v0.xx` folder; do not edit one that has been deployed.
- **The folder is `Altinn.AuditLog`, the projects are `Altinn.Auth.AuditLog`.** The service name in telemetry is `auditlog`, and the meter is `Altinn.Auth.AuditLog`. Renaming them breaks queries and alerts.
- `Microsoft.Bcl.Cryptography` is referenced only to lift a vulnerable transitive version.

## Test gotchas

- The database tests start TimescaleDB with Testcontainers. Without a container runtime they fail in setup.
- The test hosts poll for file changes (`DOTNET_USE_POLLING_FILE_WATCHER` in `WebApplicationFixture`). Without it, Linux can run out of inotify instances. Build new hosts through that fixture.
