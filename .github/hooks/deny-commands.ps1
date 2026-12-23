# Copilot preToolUse hook: denies, or asks about, the same actions as .claude/settings.json and .codex/rules/default.rules.
# See "Commands denied or confirmed in every session" in .agents/README.md. Keep the three in step.
# It matches text, so it catches mistakes. It is not a security boundary.
# The cloud agent treats 'ask' as a denial, because nobody is there to answer.
# Copilot denies the call if this script fails, and lets it through if the script times out.

$ErrorActionPreference = 'Stop'

$call = [Console]::In.ReadToEnd() | ConvertFrom-Json
$tool = [string]$call.toolName
$toolArgs = $call.toolArgs

# toolArgs is an object or a JSON string depending on the Copilot version. apply_patch sends plain text.
if ($toolArgs -is [string]) {
    try { $toolArgs = $toolArgs | ConvertFrom-Json } catch { }
}

$text = if ($toolArgs -is [string]) { $toolArgs }
elseif ($toolArgs.command -is [string]) { $toolArgs.command }
else { @($toolArgs.PSObject.Properties.Value | ForEach-Object { $_ }) -join ' ' }

$paths = @($toolArgs.path, $toolArgs.file_path, $toolArgs.filePath) -ne $null
$reason = $null
$decision = 'deny'

if ($tool -in 'bash', 'powershell', 'run_program') {
    # Options that may sit between the program and its subcommand, such as `git -C <dir>` or `gh -R <repo>`.
    $git = '\bgit(?:\.exe)?(?:\s+(?:-[Cc]\s+\S+|-\S+))*\s+'
    $gh = '\bgh(?:\.exe)?(?:\s+(?:-R|--repo)\s+\S+)?\s+'
    $rest = '[^;&|\r\n]*'

    $rules = @(
        @{ Pattern = "${git}\S+${rest}\s--hard\b"; Decision = 'ask'; Reason = 'Discards local work.' }
        @{ Pattern = "${git}clean\b"; Decision = 'ask'; Reason = 'Deletes untracked files.' }
        @{ Pattern = "${git}push\b${rest}\s(?:--force|-[a-zA-Z]*f)"; Decision = 'ask'; Reason = 'AGENTS.md: force-push only with approval from the user, never to dev, main or master.' }
        @{ Pattern = "${gh}pr\s+(?:merge|review)\b"; Decision = 'deny'; Reason = 'AGENTS.md: only a human merges, approves or reviews a PR.' }
        @{ Pattern = "${gh}issue\s+create\b"; Decision = 'deny'; Reason = 'AGENTS.md: never create an issue. Draft the text for the user.' }
    )
    # A denial wins when one command line matches several rules.
    $match = $rules | Where-Object { $text -cmatch $_.Pattern } | Sort-Object { $_.Decision -ne 'deny' } | Select-Object -First 1
    if ($match) { $reason = $match.Reason; $decision = $match.Decision }
}
elseif ($tool -eq 'view' -or ($tool -eq 'str_replace_editor' -and $toolArgs.command -eq 'view')) {
    if ($paths -match '\.pfx$') { $reason = 'Certificate files hold private keys and must not be read.' }
}
else {
    $patchFiles = [regex]::Matches($text, '(?m)^\*\*\* (?:(?:Add|Update|Delete) File|Move to): (.+?)\r?$') | ForEach-Object { $_.Groups[1].Value }
    if (@($paths) + @($patchFiles) -match '(^|[\\/])src[\\/]Tests[\\/]') { $reason = 'AGENTS.md: src/Tests is off limits to agents.' }
}

if ($reason) {
    @{ permissionDecision = $decision; permissionDecisionReason = $reason } | ConvertTo-Json -Compress
}
