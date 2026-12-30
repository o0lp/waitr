# Backlog

Work on Waitr that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Timeouts that are finished bug reports (Diagnostics).** Built on 2026-12-30 for 1.2.0, the owner's request: copy the output of a failed test into a work item without editing. Acceptance criteria: a report has what was awaited, how long, how often it was checked and the last value; Softly.Automation 0.8.0 shows it for a failed test without code; both are released and on the website.
- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://waitr.o0lp.com> and the README links to the site (done on 2026-12-30); both are in the next release, because nuget.org cannot change a published version.

## Suggested order

1. **The website links,** together with the next release. That is 1.2.0, with the bug reports.
