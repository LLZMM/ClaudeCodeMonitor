$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'ClaudeCodeMonitor.exe'

if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
  [Console]::Error.WriteLine("ClaudeCodeMonitor.exe was not found at $exe")
  exit 1
}

$process = Start-Process -FilePath $exe -ArgumentList '--install-hook' -Wait -PassThru
if ($null -eq $process.ExitCode) {
  [Console]::Error.WriteLine('ClaudeCodeMonitor.exe did not report an exit code.')
  exit 1
}

exit $process.ExitCode
