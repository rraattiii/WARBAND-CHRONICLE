# Source for Warband Chronicle 0.9.0-beta.4

The [Windows release and its source archives](https://github.com/rraattiii/WARBAND-CHRONICLE/releases/tag/v0.9.0-beta.4) are available free of charge. Download the [source ZIP](https://github.com/rraattiii/WARBAND-CHRONICLE/archive/refs/tags/v0.9.0-beta.4.zip) or browse the [tagged tree](https://github.com/rraattiii/WARBAND-CHRONICLE/tree/v0.9.0-beta.4). The executable's Product version ends in the Git commit. The source includes the application, build scripts, interface definitions, dependency locks and regression tests.

The original program source is under **GNU GPL version 3 only**. Read LICENSE and NOTICE in the checkout or LICENSE.txt and NOTICE.txt in the Windows ZIP. You may modify and redistribute the program under that license. It comes without warranty. The bundled components retain their individual licenses. Read THIRD-PARTY-NOTICES.txt, Licenses and Assets in the Windows ZIP.

## Rebuild on Windows x64

Use Git, PowerShell 7 and the official .NET 10 SDK version in `tools/release/global.json` (10.0.405). The packaging script restores the locked packages from NuGet. No game or player files are needed.

```powershell
git clone --branch v0.9.0-beta.4 https://github.com/rraattiii/WARBAND-CHRONICLE.git
Set-Location WARBAND-CHRONICLE
git rev-parse HEAD
./tools/Build-Windows.ps1 -Destination ../beta4-build
```

To build a modified version, commit your changes locally first. The script always packages a clean commit. For an extracted source archive without Git, change to `tools/release` in a fresh extraction. Run `./Package.ps1 -Destination <absolute-output-folder> -Revision <40-digit-commit-id> -Timestamp <commit-time-in-Unix-seconds>` with the revision and time given in the release notes. The executable can run from a freshly extracted folder. No installation key is required.

## Library sources

The links below identify the Windows components in this release. The repository's two `packages.win-x64.lock.json` files give exact package versions and hashes. To build native libraries, follow the upstream build instructions at the linked revisions, including their submodules and pinned external dependencies.

| Component | Corresponding source |
| --- | --- |
| .NET host, runtime and Microsoft.Data.Sqlite 10.0.16 | [Microsoft .NET source tree](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80), including runtime and EF Core |
| Avalonia 12.2.1, Windows, themes, rendering and protocol | [Avalonia](https://github.com/AvaloniaUI/Avalonia/tree/f82550b9cd828c89a362de308cf57e433b6f147f) |
| ANGLE Windows 2.1.27548.20260419 | [Avalonia ANGLE](https://github.com/AvaloniaUI/angle/tree/1c89805903c1482166356d3b950d474973180e61) |
| MicroCom.Runtime 0.11.7 | [MicroCom](https://github.com/kekekeks/MicroCom/tree/cd2fa3c89525fbe7b46bd13f9ec8c77bd829e815) |
| SkiaSharp 4.159.0 and Windows native library | [Bindings and Windows build](https://github.com/mono/SkiaSharp/tree/ba5e49b756852a9038d9cec881b4f02f90a954f9), [Skia and its DEPS](https://github.com/mono/skia/tree/b2cfee470d3dd16c94fdc84e68184795aead852e) |
| HarfBuzzSharp 8.3.1.3 and Windows native library | [Bindings and native build](https://github.com/mono/SkiaSharp/tree/2888c737ad016d584c74525e2d35db5097ea8576), [pinned dependencies](https://github.com/mono/skia/blob/927041a58f130e0dd0562ba86cb4170989ad39e9/DEPS) |
| SQLitePCLRaw 2.1.14 | [Core, bundle, native build and provider](https://github.com/ericsink/SQLitePCL.raw/tree/a89750630f7f00038489eb41952c6edd9d189f60) |
| SQLite engine | [SQLite check-in identified by the compiled source ID](https://sqlite.org/src/info/be8d059e9a49089ab2dce5ed26dd87aaf598fdc5fbe0b107c0dd758464bcd5e3) |

The [Windows graphics recipe](https://github.com/mono/SkiaSharp/blob/ba5e49b756852a9038d9cec881b4f02f90a954f9/native/windows/build.cake) uses the [shared configuration](https://github.com/mono/SkiaSharp/blob/ba5e49b756852a9038d9cec881b4f02f90a954f9/scripts/infra/native/shared/native-shared.cake) that disables the optional DNG SDK and piex. The upstream notices cover optional components too. The [text shaping library](https://github.com/mono/SkiaSharp/blob/2888c737ad016d584c74525e2d35db5097ea8576/native/windows/build.cake) builds separately.

The art and font sources and terms are in `Desktop/Assets/SOURCES.md` in the checkout and `Assets/SOURCES.md` in the Windows package. If a source link stops working, please [report the missing component](https://github.com/rraattiii/WARBAND-CHRONICLE/issues) with the version number.
