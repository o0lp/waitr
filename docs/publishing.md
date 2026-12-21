# Publishing

The [publish workflow](../.github/workflows/publish.yml) builds, tests, and
packs on a `vX.Y.Z` tag matching the version in `Directory.Build.props`. Its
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
before creating a release.
