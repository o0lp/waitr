# Changelog

## Unreleased

- Fix TypeScript waits emitting Node timer warnings when a deadline is reached.

## 1.2.0 (2026-12-30)

No breaking changes: every 1.1.0 API, default, message and target framework is unchanged.

- Add `Waitr.Diagnostics.WaitReport`: each timeout carries what was awaited, how long, how often it was
  checked, and the last value or error. `ToBugReport()` writes it so that it can be pasted into a bug
  tracker without editing.
- Add `Waitr.Diagnostics.WaitRecorder`, which gives a test a report of each of its waits. Nothing is
  recorded unless a test asks for it.
- Link the packages to their website, <https://waitr.o0lp.com>.

## 1.1.0 (2026-12-26)

No breaking changes: every 1.0.0 API, default, message and target framework is
unchanged.

- Add `Waiter`, a reusable wait with `TryUntilAsync`, `UntilAsync`, `WhileAsync` and
  `UntilValueAsync`. It accepts asynchronous conditions, names what was being
  waited for in the timeout message, reports the number of attempts, and can
  ignore chosen exceptions while polling.
- Mark the Waitr package as trimming and Native AOT compatible on .NET 8 and later.
- Improve the NuGet descriptions and tags, and add install instructions, package
  badges and a quick example to the README.
- Validate compatibility against the published 1.0.0 packages instead of 0.1.0. A
  plain `dotnet pack` now works on a fresh checkout.
- Add contributing, security and agent guidance, a code of conduct, and issue and
  pull request templates.

## 1.0.0 (2026-12-21)

- Keep all 0.1.0 public APIs and the six supported target frameworks; advance
  Waitr, Waitr.Selenium and Waitr.Playwright together.
- Fix potentially unbounded Playwright attachment-state waits by passing a
  supported numeric timeout through its arbitrary-argument serializer.
- Require every detected AngularJS injector to be idle for page readiness;
  validate selector states even for empty snapshots.
- Specify and regression-test soft synchronous deadlines, sequential async
  providers, cancellation precedence and original-element snapshot behavior.
- Validate the actual released 0.1.0 package baseline, installed packages,
  already-compiled consumers, real Chromium/Chrome behavior, both Standard
  assets and a net472 consumer on the installed Windows Framework host.
- Keep strict Softly coverage and dependency gates in CI and before publication.
- Replace the package icon with a black and white waiter carrying a clock on a
  platter, on a white field for contrast.

## 0.1.0 (2026-12-21)

- Initial framework-neutral, Selenium, and Playwright waiting packages.
