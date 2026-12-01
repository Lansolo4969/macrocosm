# Claude Code hook: appends one raw line per event to Docs/worklog/raw/YYYY-MM-DD.log
# Usage (from settings.json): powershell -File worklog.ps1 <edit|prompt|stop>
# The record keeper reads these raw logs to write the daily worklog entries.
param([string]$Kind = "edit")

$ErrorActionPreference = "Stop"
[Console]::InputEncoding = [Text.Encoding]::UTF8

$raw = [Console]::In.ReadToEnd()
if (-not $raw) { exit 0 }
$data = $raw | ConvertFrom-Json

$root = $env:CLAUDE_PROJECT_DIR
if (-not $root) { $root = $data.cwd }
$root = $root -replace '\\', '/'

$session = "$($data.session_id)"
if ($session.Length -gt 8) { $session = $session.Substring(0, 8) }

function Get-RelPath([string]$p) {
    $p = $p -replace '\\', '/'
    if ($p.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) {
        $p = $p.Substring($root.Length).TrimStart('/')
    }
    return $p
}

switch ($Kind) {
    "edit" {
        $file = $data.tool_input.file_path
        if (-not $file) { $file = $data.tool_input.notebook_path }
        if (-not $file) { exit 0 }
        $rel = Get-RelPath $file
        if ($rel -like "Docs/worklog/raw/*") { exit 0 }   # don't log the log
        $detail = "$($data.tool_name)  $rel"
    }
    "prompt" {
        $text = "$($data.prompt)" -replace '\s+', ' '
        if ($text.Length -gt 200) { $text = $text.Substring(0, 200) + "..." }
        $detail = "PROMPT  $text"
    }
    "stop" {
        $changed = @(git -C $root status --porcelain 2>$null).Count
        $branch = git -C $root rev-parse --abbrev-ref HEAD 2>$null
        $detail = "TURN-END  branch=$branch  uncommitted=$changed"
    }
    default { exit 0 }
}

$dir = Join-Path $root "Docs/worklog/raw"
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
$log = Join-Path $dir ((Get-Date -Format "yyyy-MM-dd") + ".log")
$line = "{0}  [{1}]  {2}`n" -f (Get-Date -Format "HH:mm:ss"), $session, $detail
[IO.File]::AppendAllText($log, $line, (New-Object Text.UTF8Encoding($false)))
