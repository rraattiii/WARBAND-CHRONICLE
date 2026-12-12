# Maintainer build. Players only need the extracted ZIP.
param([string]$Destination = (Join-Path $PSScriptRoot '..\Desktop\bin\Windows'))

$ErrorActionPreference = 'Stop'
$desktop = Join-Path $PSScriptRoot '..\Desktop'
$publish = Join-Path $desktop 'bin\Windows\publish'
dotnet publish (Join-Path $desktop 'WarbandChronicle.csproj') -c Release -r win-x64 --self-contained true $(
    '-p:PublishSingleFile=true'
    '-p:IncludeNativeLibrariesForSelfExtract=true'
    '-p:PublishTrimmed=false'
    '-p:DebugType=None'
    '-p:DebugSymbols=false'
) -o $publish --nologo
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }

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
    'Player Guide.md' = Join-Path $PSScriptRoot '..\docs\player-guide.md'
    'WarbandChronicle.exe' = Join-Path $publish 'WarbandChronicle.exe'
    'Assets/SOURCES.md' = Join-Path $publish 'Assets\SOURCES.md'
    'Assets/OFL.txt' = Join-Path $publish 'Assets\OFL.txt'
    'Licenses/Notices.txt' = Join-Path $PSScriptRoot 'Windows-Notices.txt'
    'Licenses/Apache-2.0.txt' = Join-Path $PSScriptRoot 'Apache-2.0.txt'
    'Licenses/MIT.txt' = Join-Path $runtimePath 'LICENSE.TXT'
    'Licenses/DotNet-Third-Party.txt' = Join-Path $runtimePath 'THIRD-PARTY-NOTICES.TXT'
    'Licenses/ANGLE.txt' = Join-Path $angle 'LICENSE'
}
foreach ($lib in 'SkiaSharp','HarfBuzzSharp') {
    $path = Get-RestoredPackagePath "$lib.NativeAssets.Win32"
    $files["Licenses/$lib.txt"] = Join-Path $path 'LICENSE.txt'
    $files["Licenses/$lib-Third-Party.txt"] = Join-Path $path 'THIRD-PARTY-NOTICES.txt'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$directory = (New-Item -ItemType Directory -Force -Path $Destination).FullName
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\Directory.Build.props'))).Project.PropertyGroup.Version
$archive = Join-Path $directory "WarbandChronicle-$version-win-x64.zip"
$temp = Join-Path $directory ([IO.Path]::GetRandomFileName())
try {
    $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in $files.GetEnumerator()) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.Value, $item.Key)
        }
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath $temp -Destination $archive -Force
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}
Get-FileHash -LiteralPath $archive -Algorithm SHA256
