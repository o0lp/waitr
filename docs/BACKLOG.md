# Backlog

Work on Waitr that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Timeouts that are finished bug reports (Diagnostics).** Built on 2026-12-30 for 1.2.0, the owner's request: copy the output of a failed test into a work item without editing. Acceptance criteria: a report has what was awaited, how long, how often it was checked and the last value; Softly.Automation 0.8.0 shows it for a failed test without code; both are released and on the website.
- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://waitr.o0lp.com> and the README links to the site (done on 2026-12-30); both are in the next release, because nuget.org cannot change a published version.

## Other languages

Asked for by the owner on 2026-12-30: the packages for the most used testing languages, kept in sync.

- [x] **Nonnegative TypeScript timer delays (TypeScript).** Fixed: zero-time waits still attempt once, timers never receive a negative delay, and regression tests cover zero time and a deadline reached between checks.
- [x] **Waitr for Python (Python).** Version 0.1.0 is on PyPI since 2026-12-30. Installed from there, all its tests pass. The shared cases pass on Python 3.11 to 3.15, and the website has its guides.
- [ ] **Browser waits in Python (Python).** Playwright and Selenium wait well themselves there, so first find out which helper of the C# packages is still missed. Acceptance criteria: the table in `spec/README.md` says for each helper what Python has or why it doesn't need it.
- [x] **Waitr for TypeScript and JavaScript (TypeScript).** Version 0.1.0 is on npm as `@o0lp/waitr` since 2026-12-30. Installed from there, the examples of the website pass. The shared cases pass on Node.js 22 to 26 and on Windows, and the website has its guides.
- [ ] **Waitr for Java (Java).** On Maven Central as `com.o0lp:waitr`. Built on 2026-12-30 in `java/`. Acceptance criteria: it passes every case in `spec/` on Java 17, 21 and 25 and on Windows; a project gets it from Maven Central; the website has its guides.
- [ ] **The last check of a wait (All).** When the interval is longer than the time that is left, Python, TypeScript and Java wait until the end and check one last time. C# waits too, but ends without that check, so it misses what happened in between and counts one attempt less. Acceptance criteria: the owner chose which of the two is right, since changing C# changes the timing of released waits; every language does it; a test in each shows it.

## Suggested order

1. **The website links,** together with the next release. That is 1.2.0, with the bug reports.
2. **Python, then TypeScript, then Java,** each together with Softly in that language.
