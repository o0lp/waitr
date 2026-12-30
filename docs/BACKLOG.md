# Backlog

Work on Waitr that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Timeouts that are finished bug reports (Diagnostics).** Built on 2026-12-30 for 1.2.0, the owner's request: copy the output of a failed test into a work item without editing. Acceptance criteria: a report has what was awaited, how long, how often it was checked and the last value; Softly.Automation 0.8.0 shows it for a failed test without code; both are released and on the website.
- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://waitr.o0lp.com> and the README links to the site (done on 2026-12-30); both are in the next release, because nuget.org cannot change a published version.

## Other languages

Asked for by the owner on 2026-12-30: the packages for the most used testing languages, kept in sync.

- [ ] **Waitr for Python (Python).** Built on 2026-12-30: all waits, for ordinary and asynchronous conditions. Acceptance criteria: it passes every case in `spec/` on Python 3.11 to 3.15; `pip install waitr` works from PyPI; the website has its guides.
- [ ] **Browser waits in Python (Python).** Playwright and Selenium wait well themselves there, so first find out which helper of the C# packages is still missed. Acceptance criteria: the table in `spec/README.md` says for each helper what Python has or why it doesn't need it.
- [ ] **Waitr for TypeScript and JavaScript (TypeScript).** On npm as `@o0lp/waitr`, the owner's choice on 2026-12-30. Built that day in `typescript/`. Acceptance criteria: it passes every case in `spec/` on Node.js 22 to 26 and on Windows; `npm install @o0lp/waitr` works; the website has its guides.
- [ ] **Waitr for Java (Java).** On Maven Central as `com.o0lp:waitr`. Built on 2026-12-30 in `java/`. Acceptance criteria: it passes every case in `spec/` on Java 17, 21 and 25 and on Windows; a project gets it from Maven Central; the website has its guides.

## Suggested order

1. **The website links,** together with the next release. That is 1.2.0, with the bug reports.
2. **Python, then TypeScript, then Java,** each together with Softly in that language.
