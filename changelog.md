# Changelog

## 1.0.0 (unreleased)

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

## 0.1.0

- Initial framework-neutral, Selenium, and Playwright waiting packages.
