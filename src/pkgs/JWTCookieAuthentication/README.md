# JWTCookieAuthentication

**TL;DR**

- Authenticates JWTs supplied in bearer headers or cookies.
- Publishes `JWTCookieAuthentication` for .NET 8 and .NET 9.
- Inherits the repository's shared package build and central package management.

Build guidance drafted with Codex (GPT-6). Human reader: not confirmed.

The library's assembly is `Altinn.Common.Authentication`. Its target frameworks
remain `net8.0;net9.0`, overriding the shared package default. The .NET 9 package
retains its existing dependency on `Altinn.Register.Contracts`.

From the repository root:

```bash
dotnet restore src/pkgs/JWTCookieAuthentication/JWTCookieAuthentication.slnx
dotnet build src/pkgs/JWTCookieAuthentication/JWTCookieAuthentication.slnx -c Release -warnaserror
dotnet pack src/pkgs/JWTCookieAuthentication/JWTCookieAuthentication.slnx -c Release
```

`Directory.Build.props`, `Directory.Build.targets` and `Directory.Packages.props`
import their shared counterparts under `src/pkgs`. Package versions specific to
this library stay in its own `Directory.Packages.props`; the package version comes
from `Version.props`. The shared artifact handling collects packages under the
repository's `artifacts` directory.

The existing nullable warnings `CS8600`, `CS8603`, `CS8618` and `CS8625` remain
visible without becoming build errors. Remove each exception when the affected
code has been aligned. There is currently no test project in this vertical.
