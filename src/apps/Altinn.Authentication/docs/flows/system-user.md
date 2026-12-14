# Flow: System user (Systembruker)

**Concept docs:** [System User — Altinn](https://docs.altinn.studio/authentication/what-do-you-get/systemuser/) · [System user guide](https://docs.altinn.studio/en/authorization/guides/system-vendor/system-user/) · [System authentication for system providers](https://docs.altinn.studio/authentication/guides/systemauthentication-for-systemproviders/)

**Controllers:** `SystemRegisterController`, `RequestSystemUserController`, `ChangeRequestSystemUserController`, `SystemUserController`, `SystemUserClientDelegationController`
**Services:** `SystemRegisterService`, `RequestSystemUserService`, `ChangeRequestSystemUserService`, `SystemUserService`

## What it is

A **system user** (Norwegian *systembruker*) lets an **end-user system** — e.g. an accounting or payroll product built by a **system vendor** — act on behalf of a **customer organisation** towards Altinn and other public-sector APIs, with fine-grained authorization and **without exchanging certificates/passwords per customer**. It is the Altinn 3 replacement for the Altinn 2 *enterprise user* (`virksomhetsbruker`), which this service now rejects with `410 Gone` (see [ADR-0004](../adr/0004-sbl-bridge-altinn2-decommission.md)).

**Maskinporten is central** to the runtime: the end-user system authenticates to Maskinporten with a JWT grant identifying the customer and the system; Maskinporten verifies *with Altinn* that the customer has granted that system access, and issues a **system-user token**. This authentication component owns the **Altinn side** of that picture — the system catalogue, the request/approval lifecycle, and the delegations that Maskinporten checks against — and it exchanges the resulting Maskinporten token for an Altinn JWT (see [token-exchange.md](token-exchange.md), `maskinporten` path).

```mermaid
flowchart LR
    vendor[System vendor] -->|1. register system| sr[System Register]
    vendor -->|2. request system user for a customer| req[System User Request]
    customer[Customer org admin] -->|3. approve in portal| req
    req -->|creates| su[System User + delegated rights]
    eus[End-user system] -->|4. JWT grant| mp[Maskinporten]
    mp -->|verifies grant| su
    mp -->|system-user token| eus
    eus -->|5. exchange token| auth[Altinn Authentication]
    auth -->|Altinn JWT| eus
```

## This service's responsibilities

| Area | Controller (route under `authentication/api/v1`) | What it does |
| --- | --- | --- |
| **System register** | `systemregister` | The catalogue of *registered systems* a vendor offers — system id, the rights and access packages a system needs, change log. CRUD for vendors + read for everyone. |
| **System user request** | `systemuser/request` | A vendor requests that a specific customer org set up a (standard or **agent**) system user; the customer's authorised person approves/rejects it; on approval the system user + its delegated rights are created. |
| **Change request** | `systemuser/changerequest` | Request a change to the rights of an existing system user (same approve/reject lifecycle). |
| **System user management** | `systemuser`, `enduser/systemuser` | List / get / delete system users for a party; vendor lookups (by system, by query, by external id); an internal change stream; and agent-system-user **client delegation** management. |

## The request → approval lifecycle

The core flow is a vendor-initiated request that a customer must approve. Both **standard** and **agent** variants exist (`.../request/vendor` and `.../request/vendor/agent`).

```mermaid
sequenceDiagram
    participant V as System vendor
    participant Auth as Authentication
    participant Cust as Customer org admin (browser)
    participant AM as Access Management

    V->>Auth: POST systemuser/request/vendor (systemId, customer org, rights, externalRef)
    Auth-->>V: 201 request created (+ confirmation URL)
    V->>Cust: send the customer to the confirmation URL
    Cust->>Auth: open confirmation URL (authenticated)
    Cust->>Auth: POST .../{party}/{requestId}/approve
    Auth->>AM: create the delegation(s) for the system user
    Auth-->>Cust: redirect back (request Accepted)
    Note over V,Auth: vendor can poll GET .../request/vendor/{requestId} for status
```

- **Idempotency / dedup:** a request is keyed by `ExternalRequestId(OrgNo, ExternalRef, SystemId)` — re-posting the same triple returns the existing request rather than creating a duplicate.
- **Status:** a request moves from a pending state to `Accepted` / `Rejected` (see `RequestStatus`). The vendor reads status via the `vendor/...` GET endpoints; the customer approves/rejects via the `{party}/{requestId}/approve|reject` endpoints.
- **Confirmation URL:** built from the host + request id (with the `DONTCHOOSEREPORTEE` parameter for the portal), this is where the customer is sent to approve. The portal redirects through to the Access Management UI.

## Rights

A right names at most one resource. It has either no attribute, or one attribute with the id `urn:altinn:resource`. To give access to two resources, send two rights:

```json
"rights": [
  { "resource": [ { "id": "urn:altinn:resource", "value": "resource-a" } ] },
  { "resource": [ { "id": "urn:altinn:resource", "value": "resource-b" } ] }
]
```

A right with no attribute (`{ "resource": [] }`) names nothing. Systems that only use access packages send one. It is accepted, and delegation and revoke skip it. A system user request, or the required rights of a change request, may not hold one, even when the system has one. It is rejected with `Rights_NotFound_Or_NotDelegable`.

Any other right is rejected with `400`. That is a right with several attributes, or with another id than `urn:altinn:resource`. The error is `AUTH-00083` (`Rights_MustHaveOneResource`). In the system register it is the validation error `AUTH.VLD-00022` (`SystemRegister_Right_MustHaveOneResource`), and the rest of the rights are not checked. The error lists the positions of the bad rights, counted from 0.

Every path that takes in rights runs this check (`AuthenticationHelper.HasMalformedRight`), and approving a system user request runs it again.

Rights are also checked against the resource registry (`SystemUserService.ValidateRights`): the resource must exist, be of a supported type and be delegable. This runs when a request or change request is created, and again when either is approved, because a resource can change in between. A resource that is only non-delegable gives `AUTH-00082` (`Rights_ResourceNotDelegable`) with the resource ids in `NotDelegableResources`; anything else gives `Rights_NotFound_Or_NotDelegable`. A change request that fails this at approval stays `New`.

## Agent system users & client delegation

An **agent** system user acts on behalf of **multiple clients** — the classic case being an accountant/auditor firm whose system manages many customers. Beyond the standard flow:

- `systemuser/request/vendor/agent` creates an *agent* request.
- `enduser/systemuser` + the `systemuser/agent/...` endpoints manage **client delegations** — which clients (customers) a given agent system user may act for, plus the agent's own ("self") delegations and the customer list. See `SystemUserClientDelegationController` and the `agent/...` routes in `SystemUserController`.
- Adding a client (`POST enduser/systemuser/clients` and `POST systemuser/agent/{party}/{systemUserId}`) validates that one client through Access Management's `POST v2/enduser/clientdelegations/clients/lookup`, not the facilitator's whole client list, so the cost does not grow with the portfolio. The lookup sends no `match`, so it uses Access Management's default `Any`: a client holding only some of the packages is still returned, and gives `AgentSystemUser_ClientMissingAccessPackages` rather than `AgentSystemUser_ClientNotFound`. The customer list (`GET enduser/systemuser/clients/available`) still fetches the whole list.

## Where to look in code

- **Models:** `src/apps/Altinn.Authentication/src/Altinn.Platform.Authentication.Core/Models/SystemUsers/` (e.g. `CreateRequestSystemUser`, `CreateAgentRequestSystemUser`, `RequestStatus`, `ExternalRequestId`, `AgentDelegation*`, `ClientDto`) and `src/apps/Altinn.Authentication/src/Altinn.Platform.Authentication.Core/Models/SystemRegisters/`.
- **Services:** `SystemUserService` (large — a decomposition candidate, see [#2074](https://github.com/Altinn/altinn-authentication/issues/2074)), `SystemRegisterService`, `RequestSystemUserService`, `ChangeRequestSystemUserService`.
- **Persistence:** repositories + migrations under `src/apps/Altinn.Authentication/src/Altinn.Platform.Authentication.Persistance` (the `systemuserprofile` / system-register tables).

## Related

- The Maskinporten token that a system user ultimately presents is exchanged for an Altinn JWT in [token-exchange.md](token-exchange.md).
- Why enterprise users were removed in favour of system users: [ADR-0004](../adr/0004-sbl-bridge-altinn2-decommission.md).
- Authoritative concept + onboarding docs: [docs.altinn.studio — System User](https://docs.altinn.studio/authentication/what-do-you-get/systemuser/).
