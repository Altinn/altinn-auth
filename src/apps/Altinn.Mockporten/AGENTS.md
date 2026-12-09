# AGENTS.md — Altinn.Mockporten

A synthetic-only OpenID Connect provider ("Test-IDP") that Altinn Authentication can use as an upstream identity provider in automated tests, also in production-like environments. It only ever issues tokens for synthetic (Tenor) fødselsnummer. Imported from altinn-authentication with its full history (#4058). Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md); the full description is in [README.md](README.md).

## Commands

```bash
cd src/apps/Altinn.Mockporten
dotnet build Altinn.Mockporten.slnx
dotnet test Altinn.Mockporten.slnx
dotnet test Altinn.Mockporten.slnx -- --filter-trait "Category=Unit"
dotnet run --project src/Mockporten   # appsettings.Development.json enables it locally
```

## Where things live

`src/Mockporten` is the service (`AuthorizeController`, token issuing, signing keys from Key Vault); `test/Mockporten.Tests` covers the synthetic-number gate and the shared-password validator.

## Landmines

- **The synthetic-only gate is load-bearing.** `NorwegianIdentityNumber.IsSyntheticTenorPid` must stay fail-closed: only month 81–92 with valid mod11 passes. Altinn Authentication enforces the same rule independently with `RequireSyntheticPid`. Read [SECURITY.md](SECURITY.md) before touching either.
- **The shared password is checked before the `pid`**, so the endpoint reveals nothing until the password is proven. Keep that order; it is what stops the service being used as an oracle.
- **`GeneralSettings:TestIdpEnabled` defaults to `false` in code** and is switched on per environment. Do not change the code default.
- **Build and test defaults are inherited** from `src/Directory.Build.props`, `src/Directory.Build.targets` and `src/Directory.Packages.props`. Keep test packages, usings and category guards there. Local overrides preserve Application Insights 3.2.0 and the existing StyleCop, service nullable and documentation settings until separate cleanup.
- **Tests use the shared xUnit v3 defaults.** Every test class has `[UnitTest]`; linked shared guards enforce categories and `HasIntegrationTests=false`. SDK and runner selection come from the root `global.json`.
