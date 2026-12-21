# Waitr documentation

This guide expands the [README](../README.md) with package-specific usage,
API behavior, and release setup.

## Guides

- [Getting started](getting-started.md) — choose and install packages.
- [Polling and task operations](polling.md) — cancellation, timeouts, and asynchronous actions.
- [Browser waits](browser-waits.md) — Selenium and Playwright usage and limitations.
- [API reference map](api-reference.md) — public APIs and their source documentation.
- [1.0 compatibility and release readiness](compatibility.md) — positioning, preserved contracts, behavioral fixes and host limitations.
- [Publishing](publishing.md) — GitHub and NuGet trusted-publishing prerequisites.

The [migration table](../README.md#migration-from-upmcautomation) maps the
Upmc.Automation wrappers to Waitr or native browser APIs.

## Supported platforms

All three packages target .NET Standard 2.0 and 2.1 and .NET 8, 9, 10, and 11.
The framework-neutral package has no browser dependency; browser packages
depend on Selenium or Playwright respectively. Public APIs include XML
documentation in each package for IDE IntelliSense.

Documentation is maintained with the source. Consult the documentation for
the version you use.
