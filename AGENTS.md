# Agent instructions

Guidance for AI coding agents and Copilot working in this repository. People should
start with [CONTRIBUTING.md](CONTRIBUTING.md).

## What this repository ships

Three NuGet packages that share one version, set in `Directory.Build.props`:

- `src/Waitr`: polling. It has no dependencies and must stay that way.
- `src/Waitr.Selenium` and `src/Waitr.Playwright`: thin browser helpers. Prefer the
  native Selenium or Playwright API over wrapping it.

`src/Waitr.Tests` holds the unit tests. `tests/Waitr.PackageTests` tests the packed
packages and is deliberately outside `Waitr.slnx`.

## Rules

- **Never break a consumer.** Do not remove, rename or change a public signature,
  parameter name, default, target framework, exception type, message or timing.
  Add new API alongside the old. Adding a parameter to a public method is breaking,
  even an optional one. Adding an overload to an existing method can break source
  too, so prefer a new method or type.
- Do not suppress package validation errors or lower
  `PackageValidationBaselineVersion`.
- Every target must build: .NET Standard 2.0 and 2.1, and .NET 8 to 11.
- Warnings are errors, and public members need XML documentation.
- Put package tests of API newer than the baseline in their own file, and exclude it
  in `Waitr.PackageTests.csproj` with a `<Compile Remove>` conditioned on
  `'$(WaitrBaseline)' == 'true'`. The baseline consumer cannot compile it.
- A bug report is pasted without editing. Recording is opt-in, and a report never changes the exception or its message. See [docs/bug-reports.md](docs/bug-reports.md).
- Do not create tags or publish packages. A `v*` tag starts a release.

## Checks

Run the commands in [CONTRIBUTING.md](CONTRIBUTING.md#build-and-test) before opening
a pull request.

## Documentation

Documentation is part of every change. Before creating or finalizing a pull request:

- Compare the README, `docs/`, `changelog.md` and this file with the implementation.
- Update what the change affects, and fix stale statements you find. Report
  unrelated issues that are out of scope.
- The README is also the NuGet page for all three packages, so use absolute links
  in it.
- Summarize the documentation audit in the pull request description. If nothing
  needed updating, say why, and disclose anything you could not verify.

## Backlog

Planned work is in [docs/BACKLOG.md](docs/BACKLOG.md), in the format of the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

- When asked what to do next, use its suggested order. A direct request from the owner comes first.
- When asked for new work, look for it there first. If an item covers it, tell the owner which one. If not, add it with acceptance criteria before you build it.
- Update the item in the same pull request. Tick it only when its acceptance criteria were checked, not when the code is written. Add follow-up work that you find but don't do.

## Website

Waitr has a website and a tile on o0lp.com, both in [o0lp/o0lp-site](https://github.com/o0lp/o0lp-site).
They describe the latest release.

- When you prepare a release, also open a pull request there with the new version, guides and
  examples. Follow [its guide](https://github.com/o0lp/o0lp-site/blob/main/docs/keeping-in-step.md).
  Merge it when the packages are on nuget.org.
- When another change makes something on the site wrong, fix it there the same way.
- **Keep the languages in sync.** The step-by-step guides at https://waitr.o0lp.com/docs are written in
  [packages/guides/waitr](https://github.com/o0lp/o0lp-site/tree/main/packages/guides/waitr) there. They show
  each example in every programming language that the package can be installed in, and a dropdown switches
  between them. A new or changed feature is a change to the package, the guides and the examples of all
  those languages. If one can't have it, say so in the guide. Follow
  [its rules](https://github.com/o0lp/o0lp-site/blob/main/packages/README.md#keep-the-languages-in-sync).
- In every pull request here, review those guides for what you changed. Say which ones you reviewed, what the
  website needs, or that it needs nothing.
