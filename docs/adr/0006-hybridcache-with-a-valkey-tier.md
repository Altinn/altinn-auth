# ADR-0006: Cache through HybridCache, with Valkey as an optional distributed tier

- **Status:** Accepted
- **Date:** 2026-10-27, revised 2026-12-15 to match the shared registration as built
- **Deciders:** Jon Kjetil (`@jonkjetiloye`, tech lead) on 2026-10-27 for the library and the Valkey tier; Aleksander Heintz (`@Alxandr`) for the registration's configuration in Altinn/altinn-authorization-utils#804; the altinn-auth maintainers through review of the PR that added this ADR

**TL;DR**

- Access Management and Authorization cache through Microsoft `HybridCache`, never through their own `IMemoryCache`.
- The registration is shared: `AddAltinnCache()` in `Altinn.Authorization.ServiceDefaults`. Until it is released, both apps run a temporary `AddHybridCache()` with the in-memory tier only.
- The distributed tier is a Valkey from the platform's `dis-cache-operator`, switched on per app by configuration, off everywhere until at22 has proven it.
- There is no backplane. An invalidation is certain only on the pod that runs it; for other pods the bound is the entry's own lifetime, and we accept that instead of building invalidation.
- Values the serializer cannot carry, or that are too large for it, stay in memory only, by reference.

This ADR was drafted with Claude (Fable 5.2). Human reader: @howieandersen.

## Context

Both apps cached in `IMemoryCache`, one cache per pod, about 25 call sites in Access Management and 14 in Authorization ([#155](https://github.com/Altinn/altinn-auth/issues/155)). Entries only expired. Nothing invalidated them when the same app wrote the data they were built from, so an app policy stored through `PolicyController.WritePolicy` could be served stale for ten minutes, and a resource sync left the authorized-parties filters stale for five. Concurrent misses on one key each called the backend. A pod restart lost everything.

The platform now offers a cache: a `Cache` resource from `dis-cache-operator` ([RFC 0014](https://github.com/Altinn/altinn-platform/blob/main/rfcs/0014-self-service-cache.md)) gives a Valkey in the app's namespace and a Secret with an ACL user and a password the operator rotates. It runs in-cluster behind the service mesh, which encrypts the traffic. The tech lead decided that this is acceptable even for keys and values that hold national identity numbers, which both apps cache.

`Altinn.Authorization.ServiceDefaults` already called `AddHybridCache()` for its own signing-key provider, so the library was in use before the decision.

## Decision

1. **We cache through Microsoft `HybridCache`.** No service takes `IMemoryCache` for data. The exceptions are the libraries that take it from dependency injection, the failed-lookup counter in `UserProfileLookupService`, and the SQL-hash tracing cache in `Altinn.AccessMgmt.PersistenceEF`; neither of the last two holds data.
2. **One registration, in ServiceDefaults.** `builder.AddAltinnCache()` (Altinn/altinn-authorization-utils#804) always registers the in-memory tier. It adds the Valkey tier when `Altinn:Cache:Valkey:Enabled` is true, with `Host`, `Username` and `Password` under the same section. `Enabled` and `Host` are read once at startup; a change needs a restart. Username and password come from reloadable configuration, so mounting the Secret as key-per-file lets a rotated password take effect without a restart. The client uses 200 ms timeouts and `BacklogPolicy.FailFast`, so an unreachable Valkey does not hold a read. Release builds leave key names out of Redis exceptions. Keys in Valkey carry `{service}:{KeyNamespaceVersion}:`, and the version is bumped when a cached type changes shape. Its README is the reference for the keys and limits.
3. **Configuration decides the tier.** The Valkey tier is off in every environment until at22 has shown it working ([#4747](https://github.com/Altinn/altinn-auth/issues/4747)).
4. **No backplane; the entry's lifetime is the bound.** What another pod sees after an invalidation depends on how it was done:
   - **A key removed** (`RemoveAsync`) is deleted from Valkey at once. Another pod serves its in-memory copy until that copy's local lifetime ends.
   - **A tag removed** (`RemoveByTagAsync`) is certain only on the pod that runs it. The library does not promise when another pod observes it ([dotnet/extensions#7411](https://github.com/dotnet/extensions/issues/7411)), so the bound is the entry's distributed lifetime.
   - **A memory-only entry** (decision 6) is cleared only on the pod that runs the removal. Other pods keep it for its full lifetime.

   The registration's defaults are five minutes in Valkey and thirty seconds in memory when the tier is on. They reach only calls without entry options: a call that sets `Expiration` alone gets the same lifetime in memory. The shared package offers no entry options of its own, so a call site that needs the shorter in-memory lifetime sets `LocalCacheExpiration` itself.
5. **Writers invalidate what they write.** Authorization's `PolicyAdministrationPoint` removes the policy key after storing an app policy. Access Management's `ResourceSyncService` removes the `resource` and `package` tags after a run that wrote rows. Both catch a failed removal and log it, and the entries then live to their expiration. Access Management's class named `PolicyAdministrationPoint` does not invalidate. Invalidation across services, where Authorization caches Access Management, Register, Profile and Resource Registry data, needs an event feed and is out of scope.
6. **What the serializer cannot carry stays in memory.** `HybridCache` serializes values with System.Text.Json even for the in-memory tier, so a hit returns a copy, a `SortedDictionary` loses its comparer, and `XacmlPolicy` throws on read. Values that do not round-trip, or whose size makes the copy a cost, are kept in a sealed `[ImmutableObject(true)]` wrapper with the distributed tier disabled and the local lifetime set to the full lifetime; the library then keeps the instance by reference. Today that is the resource registry lists (1.1 MB serialized in at22, 5 MB in prod, 10 MB in tt02), the package search lists, and the parsed resource policy in Authorization. `MaximumPayloadBytes` stays at 1 MB.
7. **Prefixes and tags.** Every key has a family prefix (`party:`, `roles:`, `resource:`, `package:`, `policy:`, `profile:`, `delegations:`, `translation:`, `consent:`, `provider:`, `access-list:`), and entries a writer can invalidate carry a tag for their family.
8. **Behaviour we keep from the old code.** A `null` from a client is not cached, so a party or resource created a moment ago is looked up again on the next call; the batch lookups fetch their misses in one client call. Sliding expirations became absolute, and `CacheItemPriority` has no equivalent.
9. **Every cached type has a round-trip test.** A type that does not survive the serializer fails on the second read, not the first, so each PR that caches a new type adds a case to that app's round-trip test.

### Alternatives considered

- **FusionCache.** Has a backplane and fail-safe modes the Microsoft library lacks. Rejected by the tech lead: one more dependency for every repository, and `HybridCache` was already in ServiceDefaults.
- **Pub/sub invalidation across pods.** Would replace the bounds in decision 4 with near-immediate invalidation. Deferred: no caller has asked for less than the entry lifetimes, which are the same staleness the old code had after every write.
- **Raising `MaximumPayloadBytes` so the large lists reach Valkey.** Rejected: the lists are up to 10 MB, every pod fetches them once per expiry anyway, and serializing them on every write and read is what the wrapper avoids.
- **Caching `null` results** as `GetOrCreateAsync` does by default. Rejected for lookups of parties and resources: a newly created party would be invisible for the entry's lifetime.
- **Keeping the resource policy as XML and parsing per hit.** Measured in [#4799](https://github.com/Altinn/altinn-auth/pull/4799): 28 to 51 µs and 35 to 66 KB per parse, read twice per decision, against about 0.1 µs for the wrapped instance. Rejected in favour of the memory-only wrapper.

## Consequences

- One miss per key per process where a call site uses `GetOrCreateAsync`. The lookups that must not cache `null` read and write in two steps and keep the old behaviour: concurrent misses each call the backend.
- A two-step fill that read its data before a writer's invalidation can store it afterwards, and the stale value then lives to its expiration. The window is one fill; closing it needs a generation check around every fill, which we have not built.
- Hits return copies. Code that mutated a cached object in place, or compared instances, had to change.
- Almost every call site sets `Expiration` alone, so with the tier on, each pod would keep its copy for the full lifetime. Each call site needs `LocalCacheExpiration` set before the tier is switched on.
- National identity numbers are part of some keys (`party:ssn:`, `party:fnr:`, the pid profile key) and so become Valkey keys when the tier is on. The tech lead accepted that for in-cluster traffic; the shared package's README advises against it.
- The batch lookups (parties by id and by UUID, main units, subject resources) read each key before one client call for the misses. With the tier on, each miss is one Valkey round trip before the batch; acceptable at today's batch sizes, to be measured in at22.
- Two helpers, a try-get and a non-null fetch, exist in both apps; they belong in the shared package once its API has settled.

### Open when this was written

- The at22 manifests from [#4798](https://github.com/Altinn/altinn-auth/pull/4798) set `Altinn__Cache__Host`, `Altinn__Cache__Username` and `Altinn__Cache__PasswordFile`. The registration reads none of them; they must move to the keys in decision 2 ([#4747](https://github.com/Altinn/altinn-auth/issues/4747)).
- The feature flags `AccessManagement.Cache.Distributed` and `Cache.Distributed` exist and nothing reads them. Wire them to the registration's startup callback, or remove them.
- Nothing has run against a `Cache` resource in at22.

## References

- Feature [#155](https://github.com/Altinn/altinn-auth/issues/155); sub-issues [#4741](https://github.com/Altinn/altinn-auth/issues/4741), [#4743](https://github.com/Altinn/altinn-auth/issues/4743), [#4744](https://github.com/Altinn/altinn-auth/issues/4744), [#4745](https://github.com/Altinn/altinn-auth/issues/4745), [#4746](https://github.com/Altinn/altinn-auth/issues/4746), [#4747](https://github.com/Altinn/altinn-auth/issues/4747), [#4749](https://github.com/Altinn/altinn-auth/issues/4749), [#4752](https://github.com/Altinn/altinn-auth/issues/4752).
- Shared registration: [Altinn/altinn-authorization-utils#802](https://github.com/Altinn/altinn-authorization-utils/issues/802), PR [#804](https://github.com/Altinn/altinn-authorization-utils/pull/804).
- Platform: [RFC 0014](https://github.com/Altinn/altinn-platform/blob/main/rfcs/0014-self-service-cache.md), `dis-cache-operator`, `dis-console` in at22 as the reference consumer.
- Library: [Microsoft.Extensions.Caching.Hybrid](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid) 10.11.0.
