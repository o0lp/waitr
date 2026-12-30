# Compatibility

## Scope and positioning

Waitr offers a small, dependency-minimal polling API across .NET Standard 2.0/2.1
and .NET 8-11. Selenium and Playwright dependencies remain isolated in optional
packages. All three packages share one version number.

The opportunity is predictable polling semantics and thin interoperability, not
reimplementing established browser waits or resilience frameworks:

| Existing capability | Waitr's boundary |
| --- | --- |
| [Polly retry/backoff](https://www.pollydocs.org/strategies/retry.html) | Poll a condition/value at a fixed interval; do not retry exceptions unless the caller opts in with `Waiter.IgnoreException`, add backoff policies, or repeat side effects automatically. |
| [Selenium explicit waits](https://www.selenium.dev/documentation/webdriver/waits/) | Return native `DefaultWait<IWebDriver>` and offer an explicit, disposable implicit-timeout scope. |
| [Playwright auto-waiting](https://playwright.dev/dotnet/docs/actionability) | Keep native actionability, URL and response waits; add only original-element snapshots and narrowly defined legacy page readiness. |

## Compatibility promise

Waitr follows semantic versioning. Within 1.x, public signatures, parameter names,
optional defaults, target frameworks and documented timeout and cancellation
behavior do not break.

Two gates enforce the API part. Package validation compares each package with the
last version published on NuGet.org, set by `PackageValidationBaselineVersion` in
`Directory.Build.props`. `eng/Test-Packages.ps1` also compiles and runs a consumer
against that version, replaces only its three Waitr DLLs with the new net8.0
assets, and reruns the already-compiled consumer. No suppression file waives API
differences.

## Changes in 1.2

1.2 only adds the `Waitr.Diagnostics` namespace. Existing methods keep their timing, exceptions and message
text. When a wait for a value times out, Waitr now calls `ToString` on the last value once, and ignores an
exception from it.

## Changes in 1.1

1.1 only adds the `Waiter` type. Existing methods keep their timing, exceptions and
message text. The new methods are not overloads on `Wait`, because an overload would
break source such as `var wait = Wait.UntilAsync;`.

## Changes in 1.0

1.0 kept every 0.1.0 signature and target framework.

Intentional behavioral corrections:

- Attachment-state snapshot timeouts now expire. Playwright's arbitrary argument
  serializer represented the former `float` timeout as `{}`, producing a `NaN`
  deadline and a potentially endless detached-state wait. The wire value is now
  a supported `double`; the public `TimeSpan` parameter is unchanged.
- Page readiness waits for **all** detected AngularJS injectors, rather than
  returning after the first idle root while another root has pending requests.
  Consumers with multiple bootstrapped roots may now wait longer or time out.
- Invalid `WaitForSelectorState` values throw even when the snapshot is empty.
  Valid empty snapshots still succeed immediately.

## Timing guarantees

Synchronous predicates have a
soft deadline and may return success after the timeout. Cancellation wins over
that success when observed. Async providers must cooperate with cancellation;
Waitr neither abandons them nor leaves a background polling worker running.
Snapshots remain sequential, with a separate timeout for each original element.
These are not hard wall-clock limits on arbitrary user code or browser transport.

## Evidence and limits

CI and tag-time validation retain the MSTest/Softly unit suites, finalized
per-test scopes, strict greater-than-91% total line coverage on each modern TFM,
format checks in CI, dependency vulnerability/deprecation audits, and package
validation. Package tests are intentionally outside the main solution so normal
source restore does not require unpublished packages.

`eng/Test-Packages.ps1` adds:

- Inspection of all three nupkg/snupkg pairs, their six DLL/XML asset pairs,
  lockstep versions, embedded README and exact 128x128 PNG (under 1 MiB).
- Installed-package smoke consumers on .NET 8, 9, 10 and 11, using an isolated
  package cache to prevent a stale same-version package from passing.
- Real Playwright Chromium and Selenium Chrome checks on .NET 8, repeated with
  both installed Standard assets. Framework attributes confirm which DLLs load.
  The AngularJS fixture is genuine 1.8.2, hash-pinned from its official distribution,
  with two independently bootstrapped roots and a controlled pending `$http`
  request. It is test-only; the test does not send application data to a service.
- A Windows-only net472-targeted installed-package smoke consumer.
  It runs on the .NET Framework version installed on the CI runner, not on an actual
  4.7.2 or 4.6.1 runtime. The legacy smoke uses mocked browser interfaces; real
  browser checks run on .NET 8.

CI runs all of this on Linux and Windows for every pull request.

.NET Standard compatibility is an asset contract, not a promise that every
historical host or dependency combination is supported. In particular, the
Playwright Standard assets use `System.Text.Json` 10.0.16, whose Framework support
starts at 4.6.2; do not interpret NuGet's net461 asset selection as supported
Framework 4.6.1 execution. Prefer Framework 4.7.2 or newer and validate on the
actual deployment runtime. Other operating systems and browser engines beyond
the CI matrix require consumer validation. AngularJS is end-of-life; the helper
is a compatibility bridge, not an endorsement for new applications.

The waiter-and-clock icon is derived from the user-requested generated artwork.
A white field keeps its black silhouette visible on light and dark NuGet/repo
surfaces. It is embedded in all three packages; no image-generation service is
needed at build time.

## Release boundary

Merging does not publish. Pushing a version tag starts the publish workflow, which
repeats the package, browser and coverage gates and then waits on the protected
`nuget` environment. See [Publishing](publishing.md).
