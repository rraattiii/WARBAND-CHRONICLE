# Windows regression checks that require no game, player profile or external save.
param([string]$Python = 'python')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $required = (Get-Content -Raw -LiteralPath ./tools/release/global.json | ConvertFrom-Json).sdk.version
    if ((dotnet --version) -ne $required) { throw "Select SDK $required for the release checks." }
    foreach ($project in 'Chronicle.csproj', 'Desktop/WarbandChronicle.csproj', 'Prototypes/Atlas/Atlas.csproj') {
        dotnet build $project -c Release --nologo -warnaserror
        if ($LASTEXITCODE) { throw "Release build failed for $project" }
    }
    dotnet build Chronicle.csproj -c Debug --nologo -warnaserror
    if ($LASTEXITCODE) { throw 'Debug CLI build failed.' }
    & $Python -X utf8 smoke.py
    if ($LASTEXITCODE) { throw 'Synthetic save and history tests failed.' }
    foreach ($name in 'Beta','JournalText','NobilitySearch','WarbandFolders','Exports','Onboarding','RecordingView','AtlasRendering') {
        dotnet run --file "tests/$name.cs" -c Release
        if ($LASTEXITCODE) { throw "Failed suite $name" }
    }
} finally {
    Pop-Location
}
