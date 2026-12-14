# Invoked by Build-Windows.ps1 inside an isolated export of a specific commit.
param(
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$Revision,
    [Parameter(Mandatory)][long]$Timestamp
)
$ErrorActionPreference = 'Stop'
$tools = Split-Path $PSScriptRoot
$root = Split-Path $tools
$desktop = Join-Path $root 'Desktop'
$project = Join-Path $desktop 'WarbandChronicle.csproj'
$publish = Join-Path $desktop 'bin\Windows\publish'
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+(?:-beta\.\d+)?$') { throw 'Unexpected version.' }
$archive = Join-Path $Destination "WarbandChronicle-$version-win-x64.zip"
if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath "$archive.sha256")) {
    throw 'Choose a fresh destination. The existing package will not be replaced.'
}
$required = (Get-Content -Raw -LiteralPath ./global.json | ConvertFrom-Json).sdk.version
if ((dotnet --version) -ne $required) { throw "This release requires SDK $required." }
$properties = @('-p:NuGetLockFilePath=packages.win-x64.lock.json', '-p:SelfContained=true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:PublishTrimmed=false', '-p:DebugType=None', '-p:DebugSymbols=false',
    '-p:ContinuousIntegrationBuild=true', '-p:Deterministic=true', "-p:SourceRevisionId=$Revision")
dotnet restore $project -r win-x64 --source https://api.nuget.org/v3/index.json --locked-mode @properties -warnaserror
if ($LASTEXITCODE) { throw 'Locked restore failed.' }
dotnet publish $project -c Release -r win-x64 --no-restore @properties -o $publish --nologo -warnaserror
if ($LASTEXITCODE) { throw 'Windows publish failed.' }
$info = (Get-Item -LiteralPath "$publish/WarbandChronicle.exe").VersionInfo
if ($info.ProductVersion -cne "$version+$Revision" -or $info.CompanyName -ne 'Strelok' -or
    $info.FileVersion -ne $version.Replace('-beta.','.')) { throw 'Unexpected executable metadata.' }

# Resolve the exact runtime and library notices from this restore.
$assets = Get-Content -Raw -LiteralPath (Join-Path $desktop 'obj\project.assets.json') | ConvertFrom-Json
function Get-RestoredPackagePath([string]$Name) {
    if ($Name -eq 'Microsoft.NETCore.App.Runtime.win-x64') {
        $runtime = $assets.project.frameworks.'net10.0'.downloadDependencies | Where-Object name -eq $Name
        $version = $runtime.version.TrimStart('[').Split(',')[0]
        $relative = "$Name/$version"
    } else {
        $package = $assets.libraries.PSObject.Properties | Where-Object Name -like "$Name/*"
        $relative = $package.Value.path
    }
    if ($relative) {
        foreach ($root in $assets.packageFolders.PSObject.Properties.Name) {
            $directory = Join-Path $root $relative
            if (Test-Path -LiteralPath $directory -PathType Container) { return $directory }
        }
    }
    throw "Missing restored package for $Name"
}

$runtimePath = Get-RestoredPackagePath 'Microsoft.NETCore.App.Runtime.win-x64'
$angle = Get-RestoredPackagePath 'Avalonia.Angle.Windows.Natives'
# Explicit allowlist keeps symbols, stale build products and local files out of the ZIP.
$files = [ordered]@{
    'README.txt' = Join-Path $tools 'Windows-README.txt'
    'LICENSE.txt' = Join-Path $root 'LICENSE'
    'NOTICE.txt' = Join-Path $root 'NOTICE'
    'SOURCE.md' = Join-Path $root 'docs\source.md'
    'CHANGELOG.txt' = Join-Path $tools 'Windows-CHANGELOG.txt'
    'THIRD-PARTY-NOTICES.txt' = Join-Path $tools 'Windows-Notices.txt'
    'Player Guide.md' = Join-Path $tools '..\docs\player-guide.md'
    'WarbandChronicle.exe' = Join-Path $publish 'WarbandChronicle.exe'
    'Assets/SOURCES.md' = Join-Path $publish 'Assets\SOURCES.md'
    'Assets/OFL.txt' = Join-Path $publish 'Assets\OFL.txt'
    'Licenses/Apache-2.0.txt' = Join-Path $tools 'Apache-2.0.txt'
    'Licenses/MIT.txt' = Join-Path $runtimePath 'LICENSE.TXT'
    'Licenses/DotNet-Third-Party.txt' = Join-Path $runtimePath 'THIRD-PARTY-NOTICES.TXT'
    'Licenses/ANGLE.txt' = Join-Path $angle 'LICENSE'
}
foreach ($lib in 'SkiaSharp','HarfBuzzSharp') {
    $path = Get-RestoredPackagePath "$lib.NativeAssets.Win32"
    $files["Licenses/$lib.txt"] = Join-Path $path 'LICENSE.txt'
    $files["Licenses/$lib-Third-Party.txt"] = Join-Path $path 'THIRD-PARTY-NOTICES.txt'
}

# Use explicit ordering and UTC timestamp. Never include source paths or filesystem attributes.
$null = [IO.Directory]::CreateDirectory($Destination)
$temp = Join-Path $root 'package.zip'
$zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($item in $files.GetEnumerator()) {
        $entry = $zip.CreateEntry($item.Key, [IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime = [DateTimeOffset]::FromUnixTimeSeconds($Timestamp)
        $entry.ExternalAttributes = 0
        $stream = $entry.Open()
        try {
            $inputFile = [IO.File]::OpenRead($item.Value)
            try { $inputFile.CopyTo($stream) } finally { $inputFile.Dispose() }
        } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
[IO.File]::Copy($temp,$archive,$false)
$digest = Get-FileHash -LiteralPath $archive -Algorithm SHA256
$line = "$($digest.Hash)  $([IO.Path]::GetFileName($archive))"
[IO.File]::WriteAllText("$archive.sha256", $line + [char]10, [Text.Encoding]::ASCII)
$digest
