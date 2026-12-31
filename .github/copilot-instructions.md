# Copilot instructions

The full guidance for this repository is in [`AGENTS.md`](../AGENTS.md). Read it first. This page is a summary, not a second source.

- Branch per change, never commit to `main`. Branch name `type/<issue>_<slug>`.
- Commit messages and PR titles use optional, encouraged lowercase kebab-case scopes naming components or areas within a vertical, e.g. `fix(authorized-parties): correct delegation lookup`. Omit the scope only for changes without a particular component, e.g. `docs: document commit conventions`. Put issues in the body or trailers (`Refs: #4044`), never in the title. Prefer `Resolves: #4044` in the PR description to close completed issues. Follow [the full convention](../CONTRIBUTING.md#branches-commits-and-pull-requests) and preserve all commit trailers in the squash commit, including `Release-As: 2.5.0`.
- Build with `dotnet build Altinn.Authorization.slnx` and test with `dotnet test`. The unit lane is `--filter-trait "Category=Unit"` after `--`, run per vertical solution.
- CI runs `repoctl check`: `dotnet format --verify-no-changes`, and generated `.slnx` files that must be current.
- A green local test run is not proof: without a container runtime, integration tests that need a database fail. CI is the gate.
- Every test must be marked `[UnitTest]` or `[IntegrationTest]`, or the run fails. This applies to the xUnit v3 verticals. `src/apps/Altinn.ResourceRegistry` still uses xUnit v2: no categories, the trait filter does not exclude its tests, and they start a real database.
- `src/apps/Altinn.Register` is a placeholder; do not build on it. Imported build islands are temporary, with a unified build process as the intended end state. Resource Registry inherits shared build settings; preserve its documented local compatibility exceptions while migrating the remaining islands deliberately.
- Update affected documentation and agent guidance in the same PR. Require an ADR only for significant architectural decisions or lasting trade-offs; follow the [ADR threshold](../CONTRIBUTING.md#when-an-adr-is-required). Routine API/model extensions and bug fixes do not automatically require one.
- [`CONTRIBUTING.md`](../CONTRIBUTING.md) is the working agreement, including the rules for AI assistance.
