# Copilot repository instructions

Follow [AGENTS.md](../AGENTS.md), which holds the rules for every coding agent in this
repository. The most important ones:

- Never break consumers of the published packages. Add API; do not change or remove it.
- Keep `src/Waitr` free of dependencies, and keep all six target frameworks building.
- Before creating or finalizing a pull request, audit the README, `docs/`,
  `changelog.md` and the agent instructions against the implementation. Update what is
  stale and summarize the audit in the pull request description.
- Never create tags or publish packages.
