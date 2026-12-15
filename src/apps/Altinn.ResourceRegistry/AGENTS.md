# AGENTS.md — Altinn.ResourceRegistry

The registry of resources and access lists that authorization decisions are made against: service owners register a resource, attach a policy, and maintain the access lists that go with it. Imported into this repository with its full history on 25 September 2026 ([#4196](https://github.com/Altinn/altinn-auth/pull/4196)) and deliberately kept as a build island. Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md).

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

- **This is an intentional build island.** It carries its own `.editorconfig`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props` and `stylecop.json`, rather than inheriting the repository's. That islanding is what made it possible to import the repository with its history intact. Do not merge these into the shared build files without a deliberate decision.
- **It is on xUnit v2 while the rest of the repository is on v3** (`xunit` 2.9.3, run through `xunit.runner.visualstudio` and VSTest rather than the Microsoft Testing Platform). Three consequences follow, and all three have already caused confusion:
  - Its tests carry no `[UnitTest]` or `[IntegrationTest]` marker, because this island does not import `src/Directory.Build.targets`, which is where the markers are linked in. Setting `XUnitVersion` to `v3` here does nothing; xUnit 2 comes from this folder's own `Directory.Build.targets`.
  - `TestCategoryGuard` is not compiled here, so nothing fails when a test has no category.
  - **The repository-wide unit lane does not exclude these tests.** `dotnet test -- --filter-trait "Category=Unit"` run from the root also runs this vertical's integration tests. That was verified: a PostgreSQL test here runs and passes under that filter.
- **Its integration tests start a real database rather than skipping.** `DbFixture` builds and starts a PostgreSQL container through Testcontainers, with no skip path when no runtime is available, so without one these tests fail when the container does not start.

## Test gotchas

Run this vertical through its own solution. A repository-wide `dotnet test` with the unit-lane filter will pull these tests in and start a database, which is slow and looks like the unit lane misbehaving when it is really this vertical having no lanes at all.

## Known tech debt

Whether to bring this vertical onto xUnit v3 and the shared category markers, and when to dissolve the build island now that the import is done, are both open. Until they are decided, everything above stays true.
