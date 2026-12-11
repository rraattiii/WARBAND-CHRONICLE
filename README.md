# Product 002 · Warband Chronicle
Local, read-only campaign companion feasibility study. Free with optional [Patreon support](https://www.patreon.com/cw/Strelok933). Proposed MIT license pending owner selection. No game assets included.

## Local Codex assignment 001
If starting fresh, clone the included Git bundle with git clone Chronicle.bundle WarbandChronicle and enter that directory. For an existing project, import only the source files and preserve existing history. Use the owner's authenticated GitHub remote. If none exists, confirm destination and visibility with the owner. Commit and push each meaningful change. Never commit saves, dumps, or personal paths.

1. With .NET 10 SDK run dotnet build and optionally python smoke.py (Python 3, synthetic fixtures only).
2. Resolve Windows Documents via [Environment]::GetFolderPath('MyDocuments'). Locate Mount&Blade Warband Savegames under it, then Native. Select a completed single-player slot with the game closed. Run dotnet run --no-build -- "FULL_PATH_TO_SLOT.sav" locally. Compare Get-FileHash before and after. Keep output private.
3. Compare name and level with the game. Record only pass/fail, version, signature and offsets. Compare two slots of the same campaign before and after a known time advance. Check raw date and calendar against the UI before deriving elapsed days. Inspect whether the log contains useful recent events. If parsing fails, identify the first divergent field locally. Do not guess offsets from text searches.
4. Stop after this check and report. Next gate is exact denars and party counts before and after one recruitment. No UI until this works. Keep actual saves out of tests and Git. No OCR, memory access, writing saves, network calls or analytics.

## Research and limitations
[WarBender](https://github.com/int19h/WarBender) is an editor. [WarBend](https://github.com/int19h/warbend) is a Python 2.7 read/write library with module-system dependencies. Use as references only. See its [record layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) and [binary serialization](https://github.com/int19h/warbend/blob/master/warbend/serialization/binary.py). This independent C# probe uses BCL only. Retain Avalonia as a candidate for desktop portability. No UI framework is needed for feasibility.

Candidate version range 1137–1199 is a provisional filter for the post-1136 layout. Little-endian and strict UTF-8 are assumptions to validate. Signature reported but unchecked. Module number does not establish Native identity. Success only means the prefix decoded. Corruption after the log goes undetected. Synthetic tests prove internal behavior only.

Troop gold, party stacks and faction relation arrays are plausible next data sources. Verify Native troop IDs, lord relation slots and settlement ownership slots against controlled observations. Defer mods. Store snapshots only after reliable campaign grouping. A balance delta is net change, not an itemized ledger. A changed owner between saves does not establish the siege time or intermediate owners. Handle restored older saves as separate branches.
