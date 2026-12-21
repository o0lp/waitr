# Publishing

The [publish workflow](../.github/workflows/publish.yml) builds, tests, and
packs on a `vX.Y.Z` tag matching the version in `Directory.Build.props`.
Before any publishing job, Windows and Linux validate coverage above 91%,
both Standard source assets, the hash-pinned released 0.1.0 API baseline,
installed-package consumers, and real browser fixtures. Dependency audits
reject vulnerable or deprecated shipped dependencies. Package upload includes
only `artifacts/packages`, not downloaded baselines, test fixtures or caches.
Its
separate `publish` job uses the `nuget` GitHub environment, attests packages,
generates CycloneDX SBOMs, signs in with `NuGet/login@v1` using OIDC, pushes
packages, and attaches artifacts to a GitHub release.

## Prerequisites

1. Set the GitHub Actions repository variable `NUGET_USER` to the NuGet.org
   account configured for trusted publishing. It is a username, not an API key.
2. Configure a NuGet.org trusted publisher for this repository and workflow,
   with access to each package being published. GitHub's OIDC permissions
   alone do not configure NuGet.org trust.
3. Configure the GitHub `nuget` environment, including required reviewers if
   a manual approval gate is desired.

If `NuGet/login@v1` reports `Input required and not supplied: user`, check the
repository or environment variable and its visibility to the `nuget` job.
After correcting prerequisites, rerunning a publish job may push packages and
create a GitHub release; do so only when publication is authorized. A tag
continues to reference the commit where it was created.

See the [README build and test instructions](../README.md#build-and-test)
and [compatibility guide](compatibility.md) before creating a release.
Run `pwsh -File eng/Test-Packages.ps1` instead of a bare `dotnet pack` on a
fresh checkout: the package baseline files must be downloaded and verified
first. A missing baseline or an unexpected download hash must fail validation;
do not disable the gate or replace the baseline with a source rebuild.
