# Warband Chronicle technical guide

[Back to the project page](../README.md) · [Beta architecture and validation](beta.md) · [Player guide](player-guide.md)

Run build and test commands from the repository root. The examples use PowerShell and the .NET 10 SDK.

## Build the Windows ZIP

Use a clean Git checkout, PowerShell 7 and the SDK pinned in [global.json](../tools/release/global.json). Run `./tools/Build-Windows.ps1` to create `Desktop/bin/Windows/WarbandChronicle-0.9.0-beta.4-win-x64.zip` and its SHA-256 file. The script packages committed sources and refuses to overwrite an existing version. Use `-Destination` for a new output folder. See the [release procedure](release.md) for reproducibility and attestation checks.

Run `dotnet run --file tests/Onboarding.cs -c Release` to verify the welcome page, menus, credits, tour and optional external link. The tests use a simulated browser. Apply the [optional creator support standard](creator-support.md) when reviewing a new distribution channel.

Extract the ZIP before starting the app. Keep `Assets` and `Licenses` beside the executable. On first run the .NET host unpacks native libraries under the user's temporary directory. The app stores campaign history separately in local application data. Rebuild the archive with an up-to-date SDK to include runtime fixes.

### Folder detection

Import Save looks for the Native save folder in the Windows Documents location, including redirected local Documents, then the standard user profile location. It checks the Warband Steam uninstall entry, the default standalone folder, Steam registry entries and local libraries from `steamapps\libraryfolders.vdf`. A suggested module must have `module.ini` and all the required parser tables. The normal parser still validates each import. The two pickers remain available for custom installations.

Run `dotnet run --file tests/WarbandFolders.cs -c Release` to check folder discovery against temporary directories.

## Framework-dependent desktop build

Build for Windows x64 with the .NET 10 SDK. Run the application from the output folder with the .NET 10 runtime installed. Keep the adjacent DLLs and `Assets` folder with the executable.

```powershell
dotnet build Desktop/WarbandChronicle.csproj -c Release
$app = '.\Desktop\bin\Release\net10.0\win-x64\WarbandChronicle.exe'
& $app
# To open a separate local profile instead
& $app --db trial
```

The desktop and CLI share the same local database, parser and history rules. The default profile opens `history.db`. The desktop can remember the last selection. A new profile with one timeline starts at its newest entry. When a choice is needed, select a campaign or timeline. Click **Native campaign ▾** or the character name on the left page to change campaigns. With multiple branches, **Choose timeline** shows the endpoints with dates, party sizes and balances. Use the bottom buttons to switch pages without changing saves.

- **Chronicle** compares each save with its recorded parent. Use the entries on the left, the earlier and later buttons or the left and right arrow keys to navigate.
- **Character** shows the character sheet, skills grouped by attribute, proficiencies and progression through the selected save. Changes compare adjacent entries with data for the same field.
- **Army** shows the selected party, wages and prisoners. Health is displayed in hit points.
- **Treasury** compares balances and weekly wages, plots one point per save and lists dated changes under **History**. Only the selected save and its ancestors count. The first balance is the baseline. Positive and negative totals sum signed differences between saves. They cannot identify transactions. Estimated weeks cover current wages alone and are unavailable at zero wages.
- **Realm → Kingdoms** lists rulers, active noble counts and current wars. Choose a kingdom for its marshal, enemies, truces, player ties and latest observed change. Open the linked register to see all associated nobles, including inactive claimants.
- **Realm → Diplomacy** lists conflicts and truces separately. Select a letter in **Matrix** to compare the two directions. **History** groups changes by save interval and can be filtered by kingdom. Major changes in control or ownership can take precedence over other political news in the Chronicle.
- **Realm → Settlements** shows the selected save. Search by displayed place name, choose a group and kingdom, then use the order menu to sort. Choose the same order again to reverse it. **New owners** compares holders with the preceding save. **Changed hands** also includes a change of kingdom. **My Fiefs** follows your holdings on this timeline. Open a place for the linked kingdom, owner, village affiliation, troop roll and history. Kingdom and noble details also list their holdings. Launch the desktop with `--settlements` after the optional profile to open this section directly.
- **Realm → Nobility** lists Native lords, claimants and companions serving as kingdom heroes. Search matches any part of a displayed name, ignoring case and surrounding spaces. Only searches starting with `trp_` match internal ID prefixes. Searching for `King` finds names containing that text. **Rulers** uses the current faction leaders regardless of title. Select a column to sort, combine a group with a saved faction, or open a row for its history. **Changed** compares with the preceding save. **Overview** counts the selected roster and shows the largest changes along its ancestry.
- **Quests** lists active and recorded outcomes. A previous objective is identified when recovered from an earlier save on this timeline.
- **Find my saves** on Welcome or **Import Save** in the journal opens save discovery. Choose a save and check the suggested Native folder. Choose a new label, explicitly select a parent in the current campaign, or start a separate timeline. A duplicate keeps the existing entry. A rejected save leaves the current selection intact.

The desktop uses [Avalonia](https://www.nuget.org/packages/Avalonia/12.2.1) with native Windows file pickers. See [asset credits](../Desktop/Assets/SOURCES.md) and the [font license](../Desktop/Assets/OFL.txt). The CLI remains a separate build without desktop dependencies.

### Optional local title image

The default header uses the project crest and a serif wordmark. For a private preview, place a transparent PNG at `%LOCALAPPDATA%\Warband Chronicle\title-logo.png` and restart the app. The desktop fits it into a 186 × 54 space next to the title. The file limit is 4 MiB and the maximum dimensions are 4096 × 2048. Rename or remove the local file to restore the default header.

The override applies to all local desktop profiles. Keep it, screenshots and private reference files outside the project. The distribution contains no game logo.

## Atlas of Calradia

Open **Realm → Atlas** or choose **View on Atlas** from a settlement. The desktop accepts `--atlas` after the optional `--db PROFILE` to start on the map when a timeline is selected. The map and book share a window. **Back to book** returns to the current record. **Settlement details** opens the settlement page. A linked holder opens the noble profile for that save.

| Control | Effect |
| --- | --- |
| Find or Ctrl+F | Search displayed names. Use the arrow keys, Page Up, Page Down and Enter. Escape closes Find, then returns to the book. |
| Wheel, +, −, drag, Reset view | Zoom for more castle and village names, pan or restore the overview. |
| Kingdom row | Highlight a kingdom’s holdings. Choose it again or select **Clear** to remove the highlight. |
| Left, Right, Home, End | Step by one save or go to the first or last record. Drag to seek. Hover for the date, time and position. |
| Space or Play | Play, pause or replay. The speed button cycles through 1×, 2×, 4× and 0.5×. |
| All changes, Kingdom, Holder, Hide changes | Show both categories, select a category or hide the indicators. A transfer in both categories qualifies for either filter. Hide retains the full navigation list. |
| Previous change, Next change, Changes only | Jump between matching records or skip unchanged saves during playback. Arrows beside a settlement browse changes within the same record. |

The map follows the journal’s selected ancestry. Frames are spaced by record number. Transfers are differences between adjacent saves. They cannot establish an exact event date, intermediate events or causes. Unknown ownership is distinct from an unassigned fief. A renamed faction keeps its identity. **My Fiefs** counts direct holdings separately from territory controlled by the player's kingdom.

Supported import requires **Warband Native 1.174** with module field 0. Other versions and mods are unsupported. The optional terrain mesh comes from a locally detected Native installation. Without a readable `map.txt` the Atlas uses a schematic background. No terrain files are bundled. Water is excluded from territorial shading when the mesh is present. Borders estimate influence from nearby settlements. Exact boundaries are unavailable.

The window loads the selected path’s settlement and kingdom registers on a worker thread. It reuses the journal’s stored observations without parsing saves again or loading garrison rolls. A missing register interrupts comparisons. The active timeline retains terrain, static relief and up to six political images. Journal replacement or shutdown releases the cache. See the [Atlas review harness](../Prototypes/Atlas/README.md) for isolated regression tests.

## Build and inspect a Native save

Run `dotnet build` with the .NET 10 SDK. The first restore obtains Microsoft.Data.Sqlite and its SQLite runtime. The CLI runs offline. Run `python smoke.py` for synthetic regression tests.

Run `dotnet run --file tests/JournalText.cs -c Release` for journal wording, settlement comparisons, search, filters and sorting.

Run `dotnet run --file tests/NobilitySearch.cs -c Release` from the repository root to test the desktop register filter with synthetic names and IDs. This uses the .NET 10 SDK and requires no game files, database or open window.

The one-argument command reads the prefix through the log. For the campaign fields, pass the installed `Modules\Native` directory as well. The following PowerShell example uses the default Steam location. Adjust the game path and slot as needed. Select a finished save and close the game before checking integrity.

```powershell
$slot = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount&Blade Warband Savegames\Native\sg00.sav'
$native = Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\MountBlade Warband\Modules\Native'
$before = (Get-FileHash -LiteralPath $slot -Algorithm SHA256).Hash
dotnet run --no-build -- $slot
dotnet run --no-build -- $slot --native $native
$after = (Get-FileHash -LiteralPath $slot -Algorithm SHA256).Hash
$before -eq $after
```

The local JSON contains private campaign data. The `native` object reports campaign date and time, player gold, experience, troop level, health, party limit, morale, main-party stacks, member and prisoner totals, and quest records. Members include the player. Stack names come from the module definitions except for the player.

## Local campaign history

Use the PowerShell variables above. Choose a campaign label yourself. This example imports a save, then imports the same slot again after you overwrite it in the game. Keep the first snapshot ID for the second command.

```powershell
$cli = '.\bin\Debug\net10.0\Chronicle.dll'
$first = dotnet $cli import $slot --native $native --campaign Journey | ConvertFrom-Json
dotnet $cli campaigns
dotnet $cli snapshots Journey

# Run after saving later progress in the same slot.
$next = dotnet $cli import $slot --native $native --campaign Journey --after $first.snapshotId | ConvertFrom-Json
dotnet $cli summary Journey
dotnet $cli summary Journey --tip $first.snapshotId
dotnet $cli realm Journey --tip $next.snapshotId
dotnet $cli settlements Journey --tip $next.snapshotId
dotnet $cli settlements Journey --tip $next.snapshotId --place p_town_1
$register = dotnet $cli nobility Journey --tip $first.snapshotId | ConvertFrom-Json
if ($register.rows.Count -gt 0) {
    dotnet $cli nobility Journey --tip $first.snapshotId --troop $register.rows[0].noble.troopId
}
dotnet $cli compare $first.snapshotId $next.snapshotId
dotnet $cli history Journey
dotnet $cli history Journey --tip $next.snapshotId
```

The inspected layout provides no verified persistent campaign ID. The header contains editable names and a module number. The game clock and random seed describe game state. Use a distinct, case-sensitive label for each campaign, even if character names match.

- The first import creates a campaign. A matching SHA-256 in that campaign returns the existing `snapshotId` and `imported: false` without changing its parent or timestamp.
- For each distinct later save, pass `--after ID` to select its actual parent. Any snapshot in the campaign can be a parent, so returning to an earlier snapshot creates a fork. Equal game clocks are allowed with explicit ancestry.
- A child cannot predate its parent. For an older save with no known parent, use `--root` to start an independent timeline under the same label. Existing snapshots stay in place. The snapshot list orders all branches by game time and then ID.
- `summary` and `history` follow parent links to a single branch tip. When there are multiple tips, both commands require `--tip ID`. Any snapshot can serve as the endpoint. The summary includes the roster and quests with flags, progress or journal notes. History includes the initial state and each change along that path.
- `settlements` returns the selected register and changes of holder or kingdom since the actual parent. An older save without a register has `recorded: false`. Add `--place CODE` using a returned code for the chronological observations of that settlement. Gaps have no `place` value. Only the selected save includes the full roster.
- `realm` uses the same timeline selection. It returns the selected snapshot's `current` records and the political `history` through that save. The `listed` flag selects directory kingdoms. Filter `pairs` by `active` for the matrix. Each unordered pair appears once. Forward means A to B and reverse means B to A. If a legacy entry lacks records, `current` is absent.
- `compare` accepts any two snapshot IDs in one campaign. Its `relation` identifies forward, reverse, identical or separate-branch comparisons. Only a forward comparison labels quest activation, success or failure. Raw progression words and available objectives remain visible on changed quests.

Numeric changes include both endpoints and the signed delta. `observed` covers saved fields, roster totals, changed stacks and quest states. `calculated` covers maximum health, party capacity and weekly wages. Members and prisoners are counted separately per troop type, including wounded counts. Elapsed time uses 100,000 game ticks per hour. The CLI reports net changes without inferring payments, rewards or intervening events.

## Storage and privacy

The default database is `%LOCALAPPDATA%\Warband Chronicle\history.db` on Windows. Place `--db trial` before any history command for a separate `history-trial.db` in the same folder. Use the same profile for every command in that session. Database files and CLI output contain personal data. Keep them private.

SQLite tracks the schema in `PRAGMA user_version`. Opening an older profile upgrades it to version 6 in one transaction. Version 2 added nullable `character_json`. Version 3 added a register readiness marker and a `nobles` table keyed by snapshot and troop number. Version 4 adds `kingdoms` and `diplomacy` keyed by snapshot and faction numbers. It reuses the noble register for membership and saves the player's affiliation and compact political changes alongside each entry. Version 5 adds a settlement register keyed by snapshot and Native party code, a compact transfer list and compressed troop rolls shared by SHA-256. Version 6 adds nullable provisions, a signature key and personal notes to snapshots, plus an archive flag on campaigns. Each save keeps its own figures. Restoring an exact match also refreshes comparisons with its parent and direct children. Old entries keep their original data and ancestry. Missing data stays unknown. Earlier releases cannot open a version 6 profile. Keep a separate backup before upgrading. Each import validates the full save before a [SQLite transaction](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions) stores the campaign and snapshot together. The database enforces a unique hash per campaign.

For older entries choose **Import Save** and **Restore missing details from the original save** in the existing campaign. The CLI equivalent is shown below. Both require the original bytes and refuse an unmatched hash. A normal duplicate import can also fill missing details. Neither path replaces known values, changes the timestamp or moves a snapshot. Without an original, missing details stay unknown. `summary` includes the available character record, XP progress and treasury. `history` and `compare` report character changes in `observed.character`.

```powershell
dotnet $cli reprocess $slot --native $native --campaign Journey
```

Scalar fields, SHA-256 and the UTC import time are stored alongside compact JSON arrays of stacks and quest records. The SQLite journal excludes the save bytes, source path and game log. Desktop recording is optional. Keep saves, databases, personal paths and private exports out of Git. The synthetic tests use a disposable database profile and temporary fixtures.

## Native field interpretation

- The player troop stores four attributes, three unspent point pools, seven floating-point proficiencies and packed four-bit skill levels. Native's `skills.txt` identifies 24 usable skills and their governing attributes. The seventh proficiency slot is unused in Native. The display rounds proficiencies to three decimals. Stored values retain the original precision.
- Renown comes from player troop slot 7. Honour and right to rule come from global indices named in `variables.txt`, cross-checked against Native's reputation scripts. Missing definitions leave the corresponding values unavailable. These fields have structural and synthetic checks. Nonzero standing and unspent points still need an in-game cross-check.
- Next-level XP is provisional. Chronicle uses cumulative thresholds shared by [Module Troops](https://earendil_ardamire.gitlab.io/modding-guide/Subpages/Documentation_Module_System/Module_Troops.html) and the [Warband XP table](https://raiderking.com/mount-and-blade-warband-what-is-the-max-level-answered/). The bar measures progress within the current level. Disputed level 33 and unsupported thresholds beyond 62 are omitted. Without a lower boundary the bar is hidden. Without an upper boundary no remaining XP is reported.

- `campaignTime` uses the game clock modulo one day and displays whole minutes. The raw hour counter can exceed 23.
- `health` is the hero's saved hit points. `maxHealth` uses the [Native health formula](https://steamsolo.com/guide/warband-native-1-174-character-creation-attributes-skills-and-progression-mount-blade-warband/) of 35 plus Strength plus twice Ironflesh. `healthPercent` uses both values. The stack's `rawWounded` count is separate.
- `partyLimit` follows Native's `game_get_party_companion_limit` script. It adds Charisma, five times Leadership and one place per 25 renown to the base of 30.
- `weeklyWages` calculates the current main-party payroll using Native's `game_get_troop_wage` and `game_get_total_wage`. Each stack includes `weeklyWagePerTroop` and `weeklyWages`. The rate uses saved troop level, mounted status, module troop ranges and player Leadership. The calculation truncates each integer division before multiplying by stack size. Wounded members count toward payroll. Prisoners and exempt troops cost zero. Actual payday deductions can vary with time spent resting in a center.
- `morale` is the main party's saved floating-point value. The thresholds for the game's text labels remain unverified.

Native mode checks the WRDR signature, version 1174, module number 0, nine table sizes, player and main-party identifiers, record bounds and exact end of file. It reads the player hero's unsigned gold field and walks variable-length party records. The date follows Native's `game_get_date_text` from March 23, 1257 with a leap year every four years. The raw calendar counters remain available for comparison.

### Settlements

The [WarBend party layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) separates the internal string identifier, runtime number, saved name, current faction and troop stacks. Chronicle checks the numbered Native town, castle or village identifier against party slot 0. It resolves village links by runtime number. Starting factions in `parties.txt` never supply control.

[Native constants](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_constants.py) and [scripts](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_scripts.py) identify the following fields. Missing slots and unresolved references remain unknown.

| Source | Interpretation |
| --- | --- |
| Party faction and slot 7 | Controlling kingdom and personal holder. Troop 0 is the player. −1 is unassigned, −2 reserved and −3 declined. Positive holders must resolve in the saved noble register. |
| Slots 26, 50 | Local player relation and prosperity. The five prosperity bands start at 0, 20, 40, 60 and 80. |
| Slots 35, 54, 120 | Village condition, besieging party for a walled centre, and the village’s bound town or castle. |
| Slots 47, 48, 137 | Accumulated rents, town tariffs and the item produced by a player enterprise. These counters cannot establish a payout or profit. |
| Slots 130–135 | Completed improvements. Villages use 130–134 and walled centres use 134–135. Native names the building in slot 131 Mill. |
| Party stacks | Prisoners are separate. Wounded troops are part of each stack. Village defenders may be local farmers. Visiting parties are excluded. |

Comparisons require adjacent observations on the chosen timeline. A change in control alone cannot establish a siege, conquest or precise date. Only changes of control or holder enter the Chronicle. Other changes stay in the settlement history.

### Kingdoms and diplomacy

Native faction indices follow the compiled `factions.txt` order. Chronicle checks both index and internal code across saves. Names and ARGB colours come from the save. The kingdom range includes numbered Native kingdoms and the player supporters faction. Its dormant slot stays out of the register. A player kingdom requires active status, player leadership and matching `players_kingdom` membership. The kingdom's relation with the player uses the supporters row and column. Personal standing with a particular noble is separate.

The [WarBend faction layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) places one 32-bit float per target faction after the source's slots. Native [constants](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_constants.py) and installed scripts identify slots 8, 11 and 21 as marshal, leader and state. A missing reference stays unknown. Active noble counts use occupation 2.

Native's [diplomatic status script](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_scripts.py) checks a negative engine relation before looking at truce and provocation counters. Chronicle requires both directions to support war. Tiny negative fractions above −0.01 remain uncertain because engine rounding is unverified. A known non-war pair with a positive truce counter in either direction shows a truce. Both zero means peace. Conflicting war evidence, missing required values or invalid ranges yield unknown. Truce and provocation days use slots 120 and 130 respectively plus the target's offset from the first kingdom. A provocation by itself does not establish war.

Changes compare a save only with its actual parent. Enriching a legacy record also refreshes the edges to its immediate children. The ledger skips gaps, sibling branches and routine counter changes. A cleared truce is marked elapsed only when the full previous countdown fits between the observations. No exact event date, initiator, war duration or strength is inferred. Only direct forward parent comparisons include political changes in `compare`.

### Nobility

The module troop index and internal ID identify each noble across snapshots. The save supplies any renamed title and the current hero faction. Leaders come from the active faction's saved leader slot. The player's base relation is troop slot 22. Chronicle applies Native's `troop_get_player_relation` personality and honour adjustments to display the effective value. Faction diplomacy is separate. See [Native slot definitions](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_constants.py) and [module scripts](https://github.com/CaueVaranda/Warband-Module-System/blob/main/module_scripts.py).

Activity uses occupation. A positive captivity identification also requires the matching prisoner stack. Party links use runtime party IDs. Inactive claimants may have a recorded centre. Exile is not inferred. First and last appearances refer to observed records, independent of whether the player met that noble. Missing values and gaps leave the change unknown, shown as a dash. The register follows the selected parent chain only.

### Quest records

`questStates` covers every entry in the installed quest table, including unmarked records. `activeQuests` selects entries with the active bit set and the finished bit clear. The raw `progression` word holds a low-byte progress value and independent [quest flags](https://mbcommands.fandom.com/wiki/Operations#Quests). The masks are active `0x100`, finished `0x200`, succeeded `0x400`, failed `0x800` and concluded `0x1000`.

Chronicle reports a successful or failed completion only when the finished bit and one outcome bit are set. Opposing outcome bits yield `conflicting`. An `unmarked` record can reflect a quest never started, a cancellation or a reset. A missing active entry alone cannot establish an outcome.

`notes` preserves nonempty journal text and its original indices. Native's `start_quest` writes the resolved `objective` to note 2. The game can clear these notes on completion or cancellation. Compare the earlier save for the original objective. The player troop's `experience` and gold fields show net changes between snapshots. Assigning a reward to a particular quest requires separate evidence.

## Research and limitations
[WarBender](https://github.com/int19h/WarBender) is an editor. [WarBend](https://github.com/int19h/warbend) is a Python 2.7 read/write library with module-system dependencies. Use as references only. See its [record layout](https://github.com/int19h/warbend/blob/master/warbend/game/mount_and_blade/__init__.py) and [binary serialization](https://github.com/int19h/warbend/blob/master/warbend/serialization/binary.py). The independent C# parser uses only the .NET base class library.

The prefix reader accepts candidate versions 1137–1199 and checks WRDR. It decodes little-endian numbers and strict UTF-8 strings. Only the extended mode checks the layout beyond the log. Structural checks can miss corruption within skipped fields. A matching module number alone cannot identify Native.

Successive Native 1.174 saves passed structural and before/after SHA-256 checks. An observed recruitment matched the gold and roster changes, village volunteer records and displayed weekly wages. A separate matched pair verified a successful quest completion and activation of a new quest. Failed, conflicting and cleared states have synthetic coverage.

Full health matched the game. One earlier partial-health observation differed from the percentage calculated from the saved hit points. Recheck it with a paused, same-instant observation and save before changing the formula.

Balance deltas measure net change. Unattended matching requires an explicit slot association. Mods remain outside the supported scope.
