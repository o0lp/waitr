# Publishing

The [publish workflow](../.github/workflows/publish.yml) builds, tests, and
packs on a `vX.Y.Z` tag matching the version in `Directory.Build.props`.
Before any publishing job, Windows and Linux validate coverage above 91%,
both Standard source assets, API compatibility with the last published version,
installed-package consumers, and real browser fixtures. Dependency audits
reject vulnerable or deprecated shipped dependencies. Package upload includes
only `artifacts/packages`, not test fixtures or caches. Its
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
Run `pwsh -File eng/Test-Packages.ps1` before tagging. If package validation
reports a breaking change, fix the change; do not suppress the error or lower the
baseline.

## After a release

1. Set `PackageValidationBaselineVersion` in `Directory.Build.props` to the version
   just published, and raise `Version` for the next one.
2. Remove any `WaitrBaseline` exclusion in `tests/Waitr.PackageTests` for tests of
   APIs that the new baseline now contains.
3. Replace "unreleased" in `changelog.md` with the release date.
4. Update the website for the new version, as described in [Keep the sites in step](https://github.com/o0lp/o0lp-site/blob/main/docs/keeping-in-step.md).

## The Python package

It has its own version in `python/pyproject.toml`. The
[Python publish workflow](../.github/workflows/python-publish.yml) runs on a
`python-vX.Y.Z` tag that matches it, tests the built package, and publishes it
to PyPI through a trusted publisher and the `pypi` GitHub environment.

## The TypeScript package

It has its own version in `typescript/package.json`. The
[TypeScript publish workflow](../.github/workflows/typescript-publish.yml) runs on a
`typescript-vX.Y.Z` tag that matches it, tests the packed package, and publishes it
to npm as `@o0lp/waitr` through a trusted publisher and the `npm` GitHub environment.

## The Java package

It has its own version in `java/pom.xml`. The
[Java publish workflow](../.github/workflows/java-publish.yml) runs on a
`java-vX.Y.Z` tag that matches it, tests the finished package, signs it, and sends it
to Maven Central as `com.o0lp:waitr`. The `maven-central` GitHub environment has the
secrets. A person then checks the upload at
[central.sonatype.com](https://central.sonatype.com/publishing/deployments) and presses
**Publish**. A published version can never be changed or removed.
