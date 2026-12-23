# CLAUDE.md

@AGENTS.md

The import above is the repository guidance, shared by Claude Code, Codex, Copilot and any other agent.
Add new guidance to `AGENTS.md` or a playbook in [`.agents/skills/`](.agents/README.md), **never to
this file**: anything written here is invisible to the other tools.

## Claude Code specifics

- **Subagents**: `.claude/agents/` — `permissions-auditor`, `docs-sync`, `api-surface-diff`,
  `issue-triage`, `cmdlet-scaffolder`, `release-prep`, `whatif-audit`. Each one is a thin wrapper delegating to its playbook.
  The same set exists for Copilot (`.github/agents/*.agent.md`) and Codex (`.codex/agents/*.toml`),
  pointing at the same playbooks — keep the names in step when adding one.
- **Skills**: `.claude/skills/` — `code-review`, `new-cmdlet`. Same arrangement.
- **Permissions**: `.claude/settings.json` denies a few commands and paths outright, even when the user
  asks, and asks the user before a few others. If one is denied, say so and give the user the command to run. Do not work around it.
- **MCP**: `.mcp.json` configures the GitHub and Microsoft Learn servers. See
  [`.agents/README.md`](.agents/README.md).

`docs-sync`, `permissions-auditor`, `whatif-audit` and `api-surface-diff` are read-only and fan out well across the
800+ cmdlets. For a whole-repository or multi-folder sweep, run them in parallel over separate
folders under `src/Commands/`. For one folder or a changed-file set, use a single agent or do the
check inline — each subagent adds to the session's cost.

`docs-sync` and `api-surface-diff` pin `model: sonnet` in their frontmatter because their work is
mechanical extraction. The others inherit the session model.
