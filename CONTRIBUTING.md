# Contributing to Waitr

Thanks for helping improve Waitr. For anything larger than a small fix, please open an
issue first so we can agree on the approach.

## Build and test

Install the .NET 11 SDK and the .NET 8, 9 and 10 runtimes, then run:

```shell
dotnet format Waitr.slnx --verify-no-changes
dotnet build Waitr.slnx -c Release
dotnet test Waitr.slnx -c Release
pwsh -File eng/Test-Coverage.ps1
```

Warnings are errors, and line coverage must stay above 91% on every target. If you
change packaging, dependencies or public API, also run
`pwsh -File eng/Test-Packages.ps1`. It needs network access and Chrome, and it installs
Playwright's Chromium.

## Compatibility

Waitr does not break its consumers within a major version. Add new API instead of
changing or removing existing signatures, defaults, exceptions or timing. Package
validation compares every build with the last published version and fails on a break.
See the [compatibility guide](docs/compatibility.md).

## Other languages

Waitr for Python is in [`python/`](python), for TypeScript in [`typescript/`](typescript), and for Java in [`java/`](java). The cases in [`spec/`](spec) keep the languages the same, and
`SharedSpecTests` runs them for C#. [spec/README.md](spec/README.md) explains how to change something.

## Pull requests

- Planned work is in the [backlog](docs/BACKLOG.md). Add new work there before you
  build it.
- Branch from `main` and keep each pull request focused.
- Add tests for new and changed behavior, including timeout, cancellation and
  exception paths.
- Update the README, `docs/` and `changelog.md` with the change.

Maintainers release by following [Publishing](docs/publishing.md). Participation is
governed by the [Code of Conduct](CODE_OF_CONDUCT.md).
