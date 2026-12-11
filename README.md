# Product 002 · Warband Chronicle
Local, read-only campaign companion feasibility study. Free with optional [Patreon support](https://www.patreon.com/cw/Strelok933). Proposed MIT license pending owner selection. No game assets included.

## Local Codex assignment 001
If starting fresh, clone the included Git bundle with git clone Chronicle.bundle WarbandChronicle and enter that directory. For an existing project, import only the source files and preserve existing history. Use the owner's authenticated GitHub remote. If none exists, confirm destination and visibility with the owner. Commit and push each meaningful change. Never commit saves, dumps, or personal paths.

1. With .NET 10 SDK run dotnet build and optionally python smoke.py (Python 3, synthetic fixtures only).
2. Resolve Windows Documents via [Environment]::GetFolderPath('MyDocuments'). Locate Mount&Blade Warband Savegames under it, then Native. Select a completed single-player slot with the game closed. Run dotnet run --no-build -- "FULL_PATH_TO_SLOT.sav" locally. Compare Get-FileHash before and after. Keep output private.
3. Compare name and level with the game. Record only pass/fail, version, signature and offsets. Compare two slots of the same campaign before and after a known time advance. Check raw date and calendar against the UI before deriving elapsed days. Inspect whether the log contains useful recent events. If parsing fails, identify the first divergent field locally. Do not guess offsets from text searches.
4. Next gate is exact denars and party counts before and after one recruitment. No UI until this works. Keep actual saves out of tests and Git. No OCR, memory access, writing saves, network calls or analytics.

## Native 1.174 campaign check

The one-argument command reads the prefix through the log. For the campaign fields, pass the installed `Modules\Native` directory as well. The following PowerShell example uses the default Steam location. Adjust the game path and slot as needed.

```powershell
$slot = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount&Blade Warband Savegames\Native\sg00.sav'
$native = Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\MountBlade Warband\Modules\Native'
$before = (Get-FileHash -LiteralPath $slot -Algorithm SHA256).Hash
dotnet run --no-build -- $slot --native $native
$after = (Get-FileHash -LiteralPath $slot -Algorithm SHA256).Hash
$before -eq $after
```

The local JSON contains private campaign data. The `native` object reports the date, player gold, troop level, main-party stacks, member and prisoner totals, and active quests. Members include the player. Stack names come from the module definitions except for the player. Treat `rawWounded` as a stored count pending a comparison with the party screen.

Native mode checks the WRDR signature, version 1174, module number 0, nine table sizes, player and main-party identifiers, record bounds and exact end of file. It reads the player hero's unsigned gold field and walks variable-length party records. Quest progression uses [state flags](https://mbcommands.fandom.com/wiki/Operations#Quests) with bit 8 active and bit 9 finished. The date follows Native's `game_get_date_text` from March 23, 1257 with a leap year every four years. The raw calendar counters remain available for comparison.

## Research and limitations
[WarBender](https://github.com/int19h/WarBender) is an editor. [WarBend](https://github.com/int19h/warbend) is a Python 2.7 read/write library with module-system dependencies. Use as references only. See its [record layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) and [binary serialization](https://github.com/int19h/warbend/blob/master/warbend/serialization/binary.py). This independent C# probe uses BCL only. Retain Avalonia as a candidate for desktop portability. No UI framework is needed for feasibility.

The prefix reader accepts candidate versions 1137–1199 and checks WRDR. It decodes little-endian numbers and strict UTF-8 strings. Only the extended mode checks the layout beyond the log. Structural checks can miss corruption within skipped fields. A matching module number alone cannot identify Native.

One real Native 1.174 slot passed the structural checks and a before/after SHA-256 comparison. The campaign date agreed with a dated journal entry. A controlled second slot is still needed to check time advances, recruitment costs, troop changes and quest transitions. Synthetic tests cover parser behavior without game assets or saves.

Verify Native troop IDs, lord relation slots and settlement ownership slots against controlled observations. Defer mods. Store snapshots only after reliable campaign grouping. Balance deltas measure net change. A changed owner between saves does not establish the siege time or intermediate owners. Handle restored older saves as separate branches.
