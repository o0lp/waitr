# Backlog

Work on Waitr that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://waitr.o0lp.com> and the README links to the site; both are in the next release, because nuget.org cannot change a published version.

## Suggested order

1. **The website links,** together with the next release. The version in `Directory.Build.props` is already 1.1.1, but nothing that ships has changed since 1.1.0, so there is no hurry.
