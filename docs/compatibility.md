# 1.0 compatibility and release readiness

## Scope and positioning

Waitr offers a small, dependency-minimal polling API across .NET Standard 2.0/2.1
and .NET 8-11. Selenium and Playwright dependencies remain isolated in optional
packages. All three packages advance together to 1.0.0.

The opportunity is predictable polling semantics and thin interoperability, not
reimplementing established browser waits or resilience frameworks:

| Existing capability | Waitr's boundary |
| --- | --- |
| [Polly retry/backoff](https://www.pollydocs.org/strategies/retry.html) | Poll a condition/value at a fixed interval; do not retry exceptions, add backoff policies, or repeat side effects automatically. |
| [Selenium explicit waits](https://www.selenium.dev/documentation/webdriver/waits/) | Return native `DefaultWait<IWebDriver>` and offer an explicit, disposable implicit-timeout scope. |
| [Playwright auto-waiting](https://playwright.dev/dotnet/docs/actionability) | Keep native actionability, URL and response waits; add only original-element snapshots and narrowly defined legacy page readiness. |

This is a plausible niche, not evidence of unmet demand or a proven market gap.
An async boolean provider already works with
`UntilValueAsync(token => IsReadyAsync(token), ready => ready, timeout, interval, token)`;
no competing overload or new public API is necessary.

## Compatibility with 0.1.0

All existing public signatures, parameter names, optional defaults and target
frameworks remain. Package validation compares each package against the actual
[v0.1.0 release artifacts](https://github.com/o0lp/waitr/releases/tag/v0.1.0),
not a rebuilt approximation. `eng/Test-Packages.ps1` verifies their SHA256 hashes
before packing. The public NuGet flat-container endpoint for Waitr returned
404 during this review; the GitHub release artifacts are the baseline source.

The script also compiles and runs a consumer against 0.1.0, replaces only its
three Waitr DLLs with the new net8.0 assets, and reruns the already-compiled
consumer. Its named-argument calls additionally exercise source compatibility
when built against 1.0.0. No suppression file is used to waive API differences.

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

No other timeout policy changed. In particular, synchronous predicates have a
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
source restore does not require the unpublished candidate packages.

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
  Local validation used installed **.NET Framework 4.8.1**, registry version
  `4.8.10008`, Release `534296`. It did not test an actual 4.7.2 or 4.6.1 runtime.
  The legacy smoke uses mocked browser interfaces; real browser checks run on .NET 8.

Local Windows verification passed 23 unit tests on each modern target with
105/105 covered lines, plus 24 tests for each Standard source asset. Installed
packages passed two smoke tests per modern target, eight smoke/browser tests
for net8.0 and each Standard asset, and two legacy-host smoke tests.
The already-compiled consumer passed its two tests both before and after the
DLL swap. Both browser regressions failed as expected against the genuine
0.1.0 binaries. Formatting and vulnerability/deprecation audits passed.
Linux execution is delegated to the checked-in CI matrix, not claimed as a
local result.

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

The version declares a 1.0.0 candidate; it is not a publication claim. Merge,
tag creation, NuGet trusted-publisher configuration and actual publication are
separate owner decisions. The publish workflow retains its version/tag match,
protected `nuget` environment, OIDC, provenance and SBOM steps, and now runs the
same package/browser and strict coverage gates before publishing. Neither the
validation scripts nor opening a PR triggers a release.
