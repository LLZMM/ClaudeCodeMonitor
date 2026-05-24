$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root 'dist\ClaudeCodeMonitor'
$smokeDir = Join-Path ([System.IO.Path]::GetTempPath()) "ClaudeCodeMonitor smoke $([Guid]::NewGuid().ToString('N'))"

function Assert-NativeCommandSucceeded {
  param(
    [Parameter(Mandatory = $true)]
    [string] $CommandName
  )

  if ($LASTEXITCODE -ne 0) {
    throw "$CommandName failed with exit code $LASTEXITCODE."
  }
}

function Assert-RequiredPath {
  param(
    [Parameter(Mandatory = $true)]
    [string] $Path,
    [Parameter(Mandatory = $true)]
    [ValidateSet('Leaf', 'Container')]
    [string] $PathType
  )

  if (-not (Test-Path -LiteralPath $Path -PathType $PathType)) {
    throw "Required $PathType path is missing: $Path"
  }
}

function Invoke-HookSmokeTest {
  param(
    [Parameter(Mandatory = $true)]
    [string] $PayloadFile,
    [Parameter(Mandatory = $true)]
    [string] $ErrorFile
  )

  $exe = Join-Path $smokeDir 'ClaudeCodeMonitor.exe'
  $statusFile = Join-Path $smokeDir 'data\claude-status.json'
  $arguments = @('--hook')
  $process = Start-Process -FilePath $exe `
    -ArgumentList $arguments `
    -WorkingDirectory $smokeDir `
    -RedirectStandardInput $PayloadFile `
    -RedirectStandardError $ErrorFile `
    -Wait `
    -PassThru

  if ($null -eq $process.ExitCode) {
    throw 'Smoke hook process did not report an exit code.'
  }

  if ($process.ExitCode -ne 0) {
    $stderr = if (Test-Path -LiteralPath $ErrorFile -PathType Leaf) { Get-Content -LiteralPath $ErrorFile -Raw } else { '' }
    throw "Smoke hook process failed with exit code $($process.ExitCode). $stderr"
  }

  $statusFound = $false
  for ($i = 0; $i -lt 20; $i++) {
    if (Test-Path -LiteralPath $statusFile -PathType Leaf) {
      $statusFound = $true
      break
    }

    Start-Sleep -Milliseconds 100
  }

  if (-not $statusFound) {
    throw "Smoke hook did not create status file: $statusFile"
  }

  $status = Get-Content -LiteralPath $statusFile -Raw | ConvertFrom-Json
  if ($status.kind -ne 'waitingPermission') {
    throw "Smoke hook wrote unexpected status kind '$($status.kind)'."
  }
}

try {
  Remove-Item $publishDir -Recurse -Force -ErrorAction SilentlyContinue
  dotnet publish (Join-Path $root 'src\ClaudeCodeMonitor.App\ClaudeCodeMonitor.App.csproj') `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir
  Assert-NativeCommandSucceeded 'dotnet publish'

  New-Item -ItemType Directory -Force -Path (Join-Path $publishDir 'data') | Out-Null
  New-Item -ItemType Directory -Force -Path (Join-Path $publishDir 'logs') | Out-Null
  Copy-Item (Join-Path $root 'hooks') $publishDir -Recurse -Force
  Copy-Item (Join-Path $root 'README.txt') $publishDir -Force

  Get-ChildItem -LiteralPath $publishDir -Filter '*.pdb' -Recurse -File | Remove-Item -Force

  Assert-RequiredPath (Join-Path $publishDir 'ClaudeCodeMonitor.exe') Leaf
  Assert-RequiredPath (Join-Path $publishDir 'hooks\install-hook.ps1') Leaf
  Assert-RequiredPath (Join-Path $publishDir 'README.txt') Leaf
  Assert-RequiredPath (Join-Path $publishDir 'data') Container
  Assert-RequiredPath (Join-Path $publishDir 'logs') Container

  New-Item -ItemType Directory -Force -Path $smokeDir | Out-Null
  Copy-Item (Join-Path $publishDir '*') $smokeDir -Recurse -Force

  Assert-RequiredPath (Join-Path $smokeDir 'ClaudeCodeMonitor.exe') Leaf
  Assert-RequiredPath (Join-Path $smokeDir 'hooks\install-hook.ps1') Leaf
  Assert-RequiredPath (Join-Path $smokeDir 'README.txt') Leaf
  Assert-RequiredPath (Join-Path $smokeDir 'data') Container
  Assert-RequiredPath (Join-Path $smokeDir 'logs') Container

  $payload = @'
{
  "hook_event_name": "Notification",
  "session_id": "smoke-session",
  "cwd": "D:/Smoke Project",
  "message": "Allow permission for smoke copy validation?"
}
'@
  $payloadFile = Join-Path $smokeDir 'payload.json'
  $errorFile = Join-Path $smokeDir 'hook-stderr.txt'
  $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
  [System.IO.File]::WriteAllText($payloadFile, $payload, $utf8NoBom)
  Invoke-HookSmokeTest -PayloadFile $payloadFile -ErrorFile $errorFile
}
finally {
  Remove-Item $smokeDir -Recurse -Force -ErrorAction SilentlyContinue
}
