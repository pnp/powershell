# GitHub Copilot instructions

Repository guidance for this project lives in **[AGENTS.md](../AGENTS.md)** — read it first. It is
the single source shared by Copilot, Claude Code, Codex and any other agent, so that guidance never
drifts between tools.

Task procedures live in [`.agents/skills/`](../.agents/README.md).

Add new repository guidance to `AGENTS.md` or a playbook, **never to this file** — anything written
here is invisible to the other tools.

## Read this before touching GitHub

Follow [Human in the loop](../AGENTS.md#human-in-the-loop) before publishing or connecting to a
tenant. Agents may open only draft PRs, after human review, an explicit request, and the required
validation evidence.

This is about acting unprompted. When the user asks you directly to connect to a tenant and run
something, that is the authorization — see
[Running against a tenant](../AGENTS.md#running-against-a-tenant).

This applies to the Copilot coding agent as well: an issue assignment alone does not authorize
publishing.

## Copilot specifics

**Denied actions** (`.github/hooks/`) — a hook blocks a few commands and paths outright, even when the user
asks, and asks the user before a few others. If one is denied, say so and give the user the command to run. Do not work around it.

**Custom agents** (`.github/agents/*.agent.md`) — pick from the agents dropdown, or let Copilot
delegate to one. Available in VS Code, Visual Studio 18.4+, JetBrains, Eclipse, Xcode, the Copilot
CLI (`/agents`) and the cloud agent on github.com:

| Agent | Does |
|---|---|
| `permissions-auditor` | Permission attributes vs the API called vs the docs |
| `docs-sync` | Cmdlet parameters vs `documentation/*.md` |
| `api-surface-diff` | Public surface of this branch vs `dev` |
| `issue-triage` | GitHub issue → owning cmdlet → hypothesis |
| `cmdlet-scaffolder` | New cmdlet from a sibling (produces a draft) |
| `release-prep` | Version files, changelog and contributors before a stable release |
| `whatif-audit` | `-WhatIf`, `-Confirm` and `-Force` that do not do what they promise |
| `code-review` | Review the current change |

VS Code also reads `.claude/agents/` in the Claude sub-agent format, so the same set is available
from there — the two use matching filenames so they deduplicate rather than appearing twice.

> Custom chat modes were renamed to custom agents. `.chatmode.md` files are no longer recognised;
> this repository's have been migrated to `.github/agents/*.agent.md`.

For cmdlet conventions there is no agent — read
[`.agents/skills/new-cmdlet/SKILL.md`](../.agents/skills/new-cmdlet/SKILL.md) directly.

**MCP servers** — `.vscode/mcp.json` configures GitHub and Microsoft Learn. See
[`.agents/README.md`](../.agents/README.md).
