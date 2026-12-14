#Requires -Version 7.2
# Package committed files only. A local build never creates a tag, release or attestation.
param([string]$Destination = (Join-Path $PSScriptRoot '..\Desktop\bin\Windows'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$destinationPath = [IO.Path]::GetFullPath($Destination, (Get-Location).Path)
$revision = git -C $root rev-parse --verify HEAD
if ($LASTEXITCODE -or $revision -notmatch '^[0-9a-f]{40}$') { throw 'A Git checkout is required.' }
$changes = git -C $root status --porcelain --untracked-files=normal
if ($LASTEXITCODE -or $changes) { throw 'Build from a clean, committed checkout.' }
$timestamp = git -C $root show -s --format=%ct $revision
if ($LASTEXITCODE) { throw 'Cannot read the commit date.' }

# Isolate the build from untracked assets, private overrides and stale publish output.
$parent = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$job = Join-Path $parent ("ChronicleBuild-" + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $job
try {
    $source = Join-Path $job 'src'
    $archive = Join-Path $job 'source.zip'
    git -C $root -c core.autocrlf=false archive --format=zip "--output=$archive" $revision -- Core Desktop Directory.Build.props tools docs/player-guide.md LICENSE NOTICE docs/source.md
    if ($LASTEXITCODE) { throw 'Source export failed.' }
    [IO.Compression.ZipFile]::ExtractToDirectory($archive,$source)
    Push-Location (Join-Path $source 'tools/release')
    try {
        & ./Package.ps1 -Destination $destinationPath -Revision $revision -Timestamp $timestamp
    } finally { Pop-Location }
} finally {
    $staging = Get-Item -LiteralPath $job -Force
    if ($staging.FullName -eq [IO.Path]::GetFullPath($job) -and
        $staging.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator($parent) -and
        $staging.Name -match '^ChronicleBuild-[0-9a-f]{32}$' -and
        !($staging.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $staging.FullName -Recurse -Force
    }
}
