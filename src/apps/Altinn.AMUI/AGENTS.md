# AGENTS.md - Altinn.AMUI

Guide for AI agents working in this vertical. Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md). Humans: see [README.md](README.md).

## What this is

The Access Management UI for Altinn 3: a React frontend in `frontend/` and a .NET BFF (backend for frontend) in `src/`. Both are built into one container image by `Dockerfile`. Imported from altinn-access-management-frontend with its full history (#4059).

## Commands

```bash
# BFF
dotnet build src/apps/Altinn.AMUI/Altinn.AMUI.slnx
dotnet test src/apps/Altinn.AMUI/Altinn.AMUI.slnx

# Frontend, from src/apps/Altinn.AMUI/frontend (yarn 4 through corepack)
yarn              # install
yarn lint         # eslint, and prettier on the CSS files
yarn vitest run   # unit tests
yarn build

# Image, from the repository root
docker build -f src/apps/Altinn.AMUI/Dockerfile .
```

Running the BFF and the frontend locally needs a hosts entry and some setup, see [README.md](README.md).

## Critical workflow rules

- Run every `yarn` command from `frontend/`. It is its own yarn project; the repository root has no `package.json`.
- This vertical runs on Azure Container Apps, not Flux: `containerApp` in `conf.json` names its image and container, and it has no `manifests/`. The container app jobs and workflows deploy it, not the Flux ones, see [Container apps](../../../.github/actions/deploy-apps/README.md#container-apps).
- The Playwright tests run on self-hosted runners after the deploys to AT23 and TT02 and on weekday mornings, through `.github/workflows/amui-playwright.yml`, see [README.md](README.md#playwright-tests-in-the-pipelines). Never run that workflow from a `pull_request` trigger: the repository is public, and pull requests must not reach the self-hosted runners.

## Where things live

| Path | Contents |
| --- | --- |
| `frontend/` | React app (Vite), Storybook, MSW mocks in `.mock/` |
| `frontend/playwright/` | End-to-end tests, a yarn workspace with its own [AGENTS.md](frontend/playwright/AGENTS.md) |
| `src/Altinn.AMUI` | BFF host: controllers, `Program.cs`, appsettings per environment |
| `src/Altinn.AMUI.Core` | Services, models, client interfaces, feature flags |
| `src/Altinn.AMUI.Integration` | HTTP clients for the platform APIs |
| `src/Altinn.AMUI.Mocks` | Mock clients and their data in `Data/` |
| `test/Altinn.AMUI.Tests` | Tests of the BFF |

## Landmines

- **This vertical is a build island**: its own `Directory.Build.props` and `.targets`, `Directory.Packages.props` with central package management off (versions are in the csproj files), `stylecop.json`, and an `.editorconfig` with `root = true`. Do not merge it into the shared build files.
- **Some old names are deliberate.** The code was renamed from `Altinn.AccessManagement.UI` to `Altinn.AMUI`, but not these: feature flag names (`AccessManagementUI.*`), their App Configuration label `{environment}-access-management-ui`, the Application Insights role name `access-management-ui` and the `AccessManagement.UI //` log prefix. Renaming them breaks the flags and the queries and alerts that use them.
- **Mock clients must stay off in deployed environments.** The one exception is the Dialogporten mock in AT22, because AT22 has no Dialogporten (`ApiDialogportenEndpoint` is empty there). `MockSettings` switches each client to its mock. `appsettings.Test.json` turns all of them on for the tests. `Altinn.AMUI.Mocks/Utils/Util.cs` reads files from paths built from request data, which CodeQL flags; the alerts are dismissed as used in tests.

## Test gotchas

- The tests start the BFF with the environment `Test` (`CustomWebApplicationFactory`), so `appsettings.Test.json` and every mock client are used. A test that needs other mock data changes the JSON files in `src/Altinn.AMUI.Mocks/Data/`; expected results are in `test/Altinn.AMUI.Tests/Data/`.

## Known tech debt

- Package versions are in the csproj files, not in altinn-auth's central package management.
