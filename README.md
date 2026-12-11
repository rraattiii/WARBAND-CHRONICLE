# Product 002 · Warband Chronicle
Local, read-only campaign companion feasibility study. Free with optional [Patreon support](https://www.patreon.com/cw/Strelok933). Proposed MIT license pending owner selection. No game assets included.

## Local Codex assignment 001
If starting fresh, clone the included Git bundle with git clone Chronicle.bundle WarbandChronicle and enter that directory. For an existing project, import only the source files and preserve existing history. Use the owner's authenticated GitHub remote. If none exists, confirm destination and visibility with the owner. Commit and push each meaningful change. Never commit saves, dumps, or personal paths.

1. With .NET 10 SDK run dotnet build and optionally python smoke.py (Python 3, synthetic fixtures only).
2. Resolve Windows Documents via [Environment]::GetFolderPath('MyDocuments'). Locate Mount&Blade Warband Savegames under it, then Native. Select a completed single-player slot with the game closed. Run dotnet run --no-build -- "FULL_PATH_TO_SLOT.sav" locally. Compare Get-FileHash before and after. Keep output private.
3. Compare name and level with the game. Record only pass/fail, version, signature and offsets. Compare two slots of the same campaign before and after a known time advance. Check raw date and calendar against the UI before deriving elapsed days. Inspect whether the log contains useful recent events. If parsing fails, identify the first divergent field locally. Do not guess offsets from text searches.
4. Compare exact denars and party counts before and after one recruitment. Keep actual saves out of tests and Git. No OCR, memory access, writing saves, network calls or analytics.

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

The local JSON contains private campaign data. The `native` object reports campaign date and time, player gold, experience, troop level, health, party limit, morale, main-party stacks, member and prisoner totals, and quest records. Members include the player. Stack names come from the module definitions except for the player.

- `campaignTime` uses the game clock modulo one day and displays whole minutes. The raw hour counter can exceed 23.
- `health` is the hero's saved hit points. `maxHealth` uses the [Native health formula](https://steamsolo.com/guide/warband-native-1-174-character-creation-attributes-skills-and-progression-mount-blade-warband/) of 35 plus Strength plus twice Ironflesh. `healthPercent` uses both values. The stack's `rawWounded` count is separate.
- `partyLimit` follows Native's `game_get_party_companion_limit` script. It adds Charisma, five times Leadership and one place per 25 renown to the base of 30.
- `weeklyWages` calculates the current main-party payroll using Native's `game_get_troop_wage` and `game_get_total_wage`. Each stack includes `weeklyWagePerTroop` and `weeklyWages`. The rate uses saved troop level, mounted status, module troop ranges and player Leadership. The calculation truncates each integer division before multiplying by stack size. Wounded members count toward payroll. Prisoners and exempt troops cost zero. Actual payday deductions can vary with time spent resting in a center.
- `morale` is the main party's saved floating-point value. The thresholds for the game's text labels remain unverified.

Native mode checks the WRDR signature, version 1174, module number 0, nine table sizes, player and main-party identifiers, record bounds and exact end of file. It reads the player hero's unsigned gold field and walks variable-length party records. The date follows Native's `game_get_date_text` from March 23, 1257 with a leap year every four years. The raw calendar counters remain available for comparison.

### Quest records

`questStates` covers every entry in the installed quest table, including unmarked records. `activeQuests` selects entries with the active bit set and the finished bit clear. The raw `progression` word holds a low-byte progress value and independent [quest flags](https://mbcommands.fandom.com/wiki/Operations#Quests). The masks are active `0x100`, finished `0x200`, succeeded `0x400`, failed `0x800` and concluded `0x1000`.

Chronicle reports a successful or failed completion only when the finished bit and one outcome bit are set. Opposing outcome bits yield `conflicting`. An `unmarked` record can reflect a quest never started, a cancellation or a reset. A missing active entry alone cannot establish an outcome.

`notes` preserves nonempty journal text and its original indices. Native's `start_quest` writes the resolved `objective` to note 2. The game can clear these notes on completion or cancellation. Compare the earlier save for the original objective. The player troop's `experience` and gold fields show net changes between snapshots. Assigning a reward to a particular quest requires separate evidence.

## Research and limitations
[WarBender](https://github.com/int19h/WarBender) is an editor. [WarBend](https://github.com/int19h/warbend) is a Python 2.7 read/write library with module-system dependencies. Use as references only. See its [record layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) and [binary serialization](https://github.com/int19h/warbend/blob/master/warbend/serialization/binary.py). This independent C# probe uses BCL only. Retain Avalonia as a candidate for desktop portability. No UI framework is needed for feasibility.

The prefix reader accepts candidate versions 1137–1199 and checks WRDR. It decodes little-endian numbers and strict UTF-8 strings. Only the extended mode checks the layout beyond the log. Structural checks can miss corruption within skipped fields. A matching module number alone cannot identify Native.

Successive Native 1.174 saves passed structural and before/after SHA-256 checks. An observed recruitment matched the gold and roster changes, village volunteer records and displayed weekly wages. A separate matched pair verified a successful quest completion and activation of a new quest. Failed, conflicting and cleared states have synthetic coverage.

Full health matched the game. One earlier partial-health observation differed from the percentage calculated from the saved hit points. Recheck it with a paused, same-instant observation and save before changing the formula.

Verify Native troop IDs, lord relation slots and settlement ownership slots against controlled observations. Defer mods. Store snapshots only after reliable campaign grouping. Balance deltas measure net change. A changed owner between saves does not establish the siege time or intermediate owners. Handle restored older saves as separate branches.
