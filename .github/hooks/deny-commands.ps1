# Copilot preToolUse hook: denies, or asks about, the same actions as .claude/settings.json and .codex/rules/default.rules.
# See "Commands denied or confirmed in every session" in .agents/README.md. Keep the three in step.
# It matches text, so it catches mistakes. It is not a security boundary.
# The cloud agent treats 'ask' as a denial, because nobody is there to answer.
# Copilot denies the call if this script fails, and lets it through if the script times out.

$ErrorActionPreference = 'Stop'

# Returns the commands in a script without the text they only mention, so that `rg "gh pr merge"` is not
# mistaken for a merge. A quoted single word stays, because `git reset "--hard"` is still a reset.
function Get-CommandText([string]$Script, [bool]$IsPowerShell) {
    $escape = if ($IsPowerShell) { '`' } else { '\\' }
    $nested = [System.Collections.Generic.List[string]]::new()

    $result = $Script -replace "$escape\r?\n", ' '
    $result = $result -replace '(?s)@([''"])\r?\n.*?\r?\n\1@', ' _ '
    if (-not $IsPowerShell) {
        $result = $result -replace '(?ms)<<-?\s*([''"]?)(\w+)\1([^\r\n]*)\r?\n.*?^\s*\2\s*?$', ' $3'
    }

    $quoted = "(?<shell>\s-(?:c|lc|Command)\s+)?(?:'(?<text>[^']*)'|""(?<text>(?:[^""$escape]|$escape.)*)"")"
    $result = [regex]::Replace($result, $quoted, {
            param($match)
            $content = $match.Groups['text'].Value
            if ($content -match '^[^\s;&|(){}]+$') { return $match.Groups['shell'].Value + $content }
            # These run even though they are quoted: `bash -c "..."` and "$(...)".
            if ($match.Groups['shell'].Success) { $nested.Add($content) }
            elseif ($match.Value.EndsWith('"')) {
                foreach ($inner in [regex]::Matches($content, '\$\(([^)]*)\)')) { $nested.Add($inner.Groups[1].Value) }
            }
            return $match.Groups['shell'].Value + '_'
        }, [System.Text.RegularExpressions.RegexOptions]::Singleline)

    return (@($result) + $nested) -join "`n"
}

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
    $text = Get-CommandText $text ($tool -eq 'powershell')

    # Where a command can start: a new line, a separator or a subshell, then optional variables and wrappers.
    $start = '(?m)(?:^|[;&|({`])\s*(?:(?:\w+=\S*|then|do|else|(?:sudo|env|command|time|nohup|xargs)(?:\s+-\S+)*)\s+)*(?:[^\s;&|]*[\\/])?'
    # Options that may sit between the program and its subcommand, such as `git -C <dir>` or `gh -R <repo>`.
    $git = $start + 'git(?:\.exe)?(?:\s+(?:-[Cc]\s+\S+|-\S+))*\s+'
    $gh = $start + 'gh(?:\.exe)?(?:\s+(?:-R|--repo)\s+\S+)?\s+'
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
