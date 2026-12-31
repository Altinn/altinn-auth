# AGENTS.md — Altinn.ResourceRegistry

The registry of resources and access lists that authorization decisions are made against: service owners register a resource, attach a policy, and maintain the access lists that go with it. Imported into this repository with its full history on 25 September 2026 ([#4196](https://github.com/Altinn/altinn-auth/pull/4196)) and now using the shared build configuration. Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md).

**Read the landmines before running anything here.** This vertical differs from the rest of the repository in ways that will mislead you otherwise.

## Commands

```bash
dotnet build src/apps/Altinn.ResourceRegistry/Altinn.ResourceRegistry.slnx
dotnet test src/apps/Altinn.ResourceRegistry/Altinn.ResourceRegistry.slnx
dotnet run --project src/apps/Altinn.ResourceRegistry/src/Altinn.ResourceRegistry   # http://localhost:5100, opens Swagger
```

Routes are under `resourceregistry/api/v1/`, except `ResourceV2Controller` at `resourceregistry/api/v2/resource`. Use this vertical's own solution rather than the repository-wide commands, for the reasons below.

## Where things live

Four source projects: `Altinn.ResourceRegistry` (the host and its controllers for resources, resource owners, access lists and access-list memberships, plus a v2 resource controller), `.Core`, `.Persistence` and `.Integration`. Tests are `Altinn.ResourceRegistry.Tests` and `Altinn.ResourceRegistry.Persistence.Tests`, with shared helpers in `Altinn.ResourceRegistry.TestUtils` and API tests under `test/Bruno`.

The Altinn XACML constants (`AltinnXacmlConstants`) and the policy helpers this vertical shares with Authorization and Access Management (`XacmlPolicyHelper`) come from `src/libs/Altinn.Authorization.Xacml`, which `.Core` references as a project. ABAC therefore comes from `src/pkgs` as a project, like in the other verticals, rather than as a NuGet package. Keep vertical-specific policy code, such as `EnsureValidPolicy`, in `Core/Helpers/PolicyHelper.cs`.

`ResourceAccessListMode` is defined once in `src/libs/Altinn.Authorization.Api.Contracts/.../ResourceRegistry/Enums/` and compiled into `.Core` as a linked file, because Access Management and Authorization use the same enum and Access Management stores it by name. Add values there, never rename them. It is linked rather than referenced because that library depends on older versions of packages this vertical uses.

The Maskinporten scope prefix check against Samarbeidsportalen (`AddSamarbeidsportalen`, `IScopePrefixValidator`) comes from `src/libs/Altinn.Authorization.Integration/src/Altinn.Authorization.Integration.Samarbeidsportalen`, which the host project references and Access Management also uses. That project has no project references of its own, so the island can take it. Do not reference `Altinn.Authorization.Integration.Platform` from here: it pulls in `Altinn.AccessManagement.Core` and packages that collide with this vertical's versions.

Decisions for this vertical are in [`docs/adr/`](docs/adr/README.md). Read [ADR-0001](docs/adr/0001-resource-timestamps.md), still *Proposed*, before changing how `createdAt` and `updatedAt` are stored or returned.

## Landmines

- **Build settings and test dependencies are inherited** from `src/Directory.Build.props`, `src/Directory.Build.targets` and `src/Directory.Packages.props`. Vertical-specific package versions stay in the local `Directory.Packages.props`. Core and the host retain nullable checking disabled; the other projects inherit it enabled. The imported EditorConfig and Debug-only source analyzer baseline remain local.
- **Tests still use xUnit v2.** The vertical explicitly selects `XUnitVersion=v2`. Tests have no category markers or category guard yet, so run this vertical through its own solution; a repository-wide unit filter also runs these integration tests.
- **Its integration tests start a real database rather than skipping.** `DbFixture` builds and starts a PostgreSQL container through Testcontainers, with no skip path when no runtime is available, so without one these tests fail when the container does not start.

- **xUnit package versions are shared** from `src/Directory.Packages.props`.

## Test gotchas

Run this vertical through its own solution. A repository-wide `dotnet test` with the unit-lane filter will pull these tests in and start a database, which is slow and looks like the unit lane misbehaving when it is really this vertical having no lanes at all.

## Known tech debt

The remaining test migration is xUnit v3 with the shared category markers.
