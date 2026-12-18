# AGENTS.md — Altinn.Authorization

The Policy Decision Point for Altinn 3. It answers authorization requests by evaluating XACML policies, and serves the access-list, party, policy and role endpoints that surround that decision. Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md); this file covers only what is specific to this vertical.

## Commands

```bash
dotnet build src/apps/Altinn.Authorization/Altinn.Authorization.slnx
dotnet test src/apps/Altinn.Authorization/Altinn.Authorization.slnx -- --filter-trait "Category=Unit"
dotnet test src/apps/Altinn.Authorization/Altinn.Authorization.slnx
dotnet run --project src/apps/Altinn.Authorization/src/Altinn.Authorization   # http://localhost:5050/authorization/api/v1
```

## Where things live

One source project and one test project, which makes this the simplest vertical in the repository.

The XACML roles map onto files, and knowing that mapping is most of what it takes to find your way:

| Role | Where |
| --- | --- |
| Decision point, the endpoint that answers | `Controllers/DecisionController.cs` |
| Policy retrieval | `Services/Implementation/PolicyRetrievalPoint.cs` |
| Policy information, the attributes a decision needs | `Services/Implementation/PolicyInformationPoint.cs`, with `ContextHandler` and `DelegationContextHandler` building the request context |
| Policy administration | `Services/Implementation/PolicyAdministrationPoint.cs` |
| Evaluation engine | `Altinn.Authorization.ABAC`, referenced from `src/pkgs` as a project |
| Enforcement, published to consumers as `Altinn.Common.PEP`, and also guarding this app's own endpoints (`ClaimAccessHandler`, `ScopeAccessHandler` in `Program.cs`) | `Altinn.Authorization.PEP`, referenced from `src/pkgs` as a project |

Outbound calls to other services go through wrappers in `Services/Implementation` (`AccessManagementWrapper`, `ProfileWrapper`, `OedRoleAssignmentWrapper`), not directly from controllers.

A lookup on the decision path is sent with `DependencyCall.SendAsync` (`Helpers/DependencyCall.cs`). It throws `DependencyFailedException` when the service fails, which the decision answers as Indeterminate with `processing-error`. 400 and 404 are answers, not failures, and are left to the wrapper. Never turn a failed lookup into an empty result: an empty result reads as "no access", and can end up in a cache ([#4951](https://github.com/Altinn/altinn-auth/issues/4951)).

Deployment overlays live in `manifests/deploy/<environment>` and must match the paths selected by `syncroot/<environment>`, including `tt02` and `prod`. Production's Maskinporten client ID and signing key must come from external configuration. Validate overlays with `bash .github/scripts/validate-manifests.sh`.

Decisions for this vertical are in [`docs/adr/`](docs/adr/README.md). Read [ADR-0001](docs/adr/0001-access-management-as-pip.md) before changing what the PDP fetches from Access Management, its cache, or what it trusts in the answer, and [ADR-0002](docs/adr/0002-audit-events-through-a-queue.md) before changing which decisions are audit-logged or how. [ADR-0003](docs/adr/0003-suppress-duplicate-audit-events.md) is proposed, not accepted: do not switch on `AuditLogDuplicateSuppression` in production until it is. Test environments may use it before.

## Landmines

- **`PolicyRetrievalPoint` and `ResourceRegistryWrapper` read and write `HybridCache` in two steps on purpose.** The factory of `GetOrCreateAsync` cannot decline to cache, and empty or unparseable policies and non-OK responses must not be cached. The read passes `DisableUnderlyingData`; on a `SetAsync` that flag silently writes nothing.
- **The resource policy stays in the local tier.** `XacmlPolicy` serializes but throws on deserialization, so it is wrapped in an immutable type with the distributed tier disabled. Every other cached value is copied through System.Text.Json on each hit.
- **`ContextHandler` goes through the factory of `GetOrCreateAsync` on purpose.** A profile lookup that answers `null` and an OED role lookup that answers an empty list are cached for `RoleCacheTimeout` minutes, as they were in `IMemoryCache`. `GetSSnForParty` has no cache of its own: `RegisterService` caches the party when Register returns one, and a missing party is looked up again on the next decision.

## Test gotchas

- **No test here needs a container runtime.** `AuthorizationApiFixture` boots the host with mock repositories and clients; [#4311](https://github.com/Altinn/altinn-auth/pull/4311) removed the PDP's database and the `AuthorizationDbFixture` that tested it. The fixture is documented in [`docs/testing/FIXTURES.md`](../../../docs/testing/FIXTURES.md).
- Tests are split into `Unit/` and `Integration/`, and every test needs `[UnitTest]` or `[IntegrationTest]` or the run fails.
- **A `HybridCache` hit is a copy**, so `Assert.Same` on a value read twice fails; compare fields.
- **The Bruno collection's `test/` folder runs in Azure DevOps after each release to AT22 and TT02**, and some of its tests need seed data that Access Management's `test/Bruno/AccessMgmt/shared/**/Prep_*` folders create by hand. The key-role tests in `Authorize/AccessPackageResource`, `Decision/AccessPackageResource` and `Authorize/AccessRestriction` fail with `NotApplicable` when that data is missing ([#4853](https://github.com/Altinn/altinn-auth/issues/4853)). See [the Bruno guide](../../../docs/testing/BRUNO_API_TESTS.md).
- **Each `WithWebHostBuilder` call builds a new host**, and most decision tests make one per test. Those hosts stay alive until the class fixture is disposed. `Fixtures/PollingFileWatcher.cs` sets `DOTNET_USE_POLLING_FILE_WATCHER` so the hosts don't watch their config files. Without it, Linux runs out of inotify instances: the default limit is 128 per user, as on `ubuntu-26.04` runners, and about 95 tests then fail in host setup ([#4927](https://github.com/Altinn/altinn-auth/issues/4927)). Keep that file, and prefer the fixture's own client in new tests.
