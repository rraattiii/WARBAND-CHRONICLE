# Beta architecture and validation

`Core` contains the reader, campaign queries, recording and backup services. The root project is the CLI. The Avalonia project in `Desktop` shares that library, including the import transaction and parent selection rules. `Prototypes/Atlas` hosts the map controls for standalone testing. `tools` holds the Windows packaging script and notices. See the [technical guide](technical-guide.md) for build commands, schema history and supported formats, and the [player guide](player-guide.md) for normal use.

## Food, morale and the Royal Council

The [save layout](https://mbmodwiki.github.io/Savegame) and installed Native tables guide inventory decoding. Read 96 item and flag pairs before the ten equipped items. Native 1.174’s compiled `consume_food` and `get_player_party_morale_values` use item indices 110 through 124, from smoked fish up to but excluding siege supplies. The high byte holds the [modifier](https://github.com/LiXiaYu/mb_warband_module_system_1166_python3/blob/master/Module_system%201.166/header_item_modifiers.py). Rotten food (41) is excluded. The inferred remaining quantity is item capacity less the low byte spent. This agrees with observed partial stacks but still needs direct inventory confirmation. Unexpected flags, quantities or item references can make totals unavailable.

The calculated food contribution counts each usable type once, multiplying its saved slot 1 by three and integer-dividing by two. The installed 14-hour trigger consumes one unit per three members, rounded down with a minimum of one. Members include heroes and exclude prisoners. Duration is a steady-rate estimate. The rounded morale scale multiplies a valid saved value between zero and one by 100. Cached script components may be stale. No exact in-game label or explanation for a change follows from the aggregate.

The Council joins a snapshot’s active non-ruler vassals to the same settlement and kingdom registers as the Atlas. It distinguishes political control from personal holdings. An unresolved holder remains unknown. Vassal comparisons use troop number and internal code. Relation and land totals cannot establish loyalty or income.

## Recording and recovery

The default data folder is `%LOCALAPPDATA%\Warband Chronicle`. A named profile uses a `Profile-NAME` subfolder and sibling `history-NAME.db`. Missing or damaged settings fall back to disabled recording. Local activity logs rotate at 64 KiB and record operation, UTC time, exception type and error code.

1. When enabled, one worker watches the selected local folder. It accepts only numbered `sgNN.sav` slots. The game backup is manual. [FileSystemWatcher](https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher) events can overlap or be lost. A one-place signal and a set of pending names debounce for 450 ms. Startup, resume and watcher errors trigger reconciliation. A metadata check runs after 90 seconds of inactivity, or 10 seconds when disconnected.
2. The worker waits for stable length and modification time, retrying transient failures up to five attempts. Desktop imports share the same read-only capture path. A private temporary copy is limited to 128 MiB, parsed through the end of the file and checked against the freshly reopened source by SHA-256 and metadata. A completed save can still be overwritten before the application sees it.
3. New and legacy settings default to confirmation. Old association files remain on disk. Confirm a new association in recording setup. Optional continuation requires the selected folder and slot, a matching name and signature (header seed and face data), an observed exact match to the single current tip, new content and a strictly later clock. Startup, resume or reconnection starts without observed continuity. The writer checks the tip, identity and date again inside its transaction. These checks cannot distinguish a hidden reload beyond the last recorded date.
4. Unresolved saves wait privately. A queue limit pauses recording after 100 copies or 512 MiB. A failed history write preserves a stable capture for review. A failed backup leaves the committed entry intact, records a local warning and permits retry. A historical verification says nothing about later damage. Export verifies the source again and checks the destination bytes.
5. The [Avalonia notification area](https://docs.avaloniaui.net/controls/navigation/trayicon) can keep a recording session open when the window closes. Full exit cancels the worker and releases the watcher. Windows startup is a separate opt-in per-user shortcut.

Recovery copies are ordinary saves beside versioned JSON containing slot, character, game time, campaign, snapshot, parent, root, UTC time, length and hash. Writes use unique staging files, verify the bytes and move without replacing a destination. Recovery works without the journal. A matching local receipt is required for management. Keep all is the default. An optional limit of 10, 25 or 50 per campaign runs after a new backup and skips protected copies and roots without a newer verified representative in that set. Sibling forks can share a root. Protect individual forks explicitly. Checksums detect accidental damage and cannot authenticate files supplied by someone else.

## Campaign records and exports

The export window uses an inclusive range on the selected parent chain. The first record establishes a baseline. The Chronicle selects significant changes and The Complete Record retains the selected journal, first observations and detailed events. Both respect the category filters. Changed quest objectives appear in the detailed journal when financial, army, kingdom and holdings details are enabled together. Free text can contain identifying details. Check the saved output before sharing.

The book embeds local illustrations and uses system print fonts. Print the HTML through the browser for PDF. Plain text omits the illustrations. Landscape, portrait and paired-map PNGs share the Atlas projection. Missing terrain uses recorded coordinates with a schematic label. Unknown geography omits the illustration. A comparison requires two political maps. The crest identifies the application.

## Verification procedure

Run `./tools/Test-Synthetic.ps1` from the repository root on Windows with PowerShell 7, Python 3.12 and the .NET 10 SDK. This builds the CLI, desktop app and Atlas harness, runs the Debug CLI smoke test and checks all eight synthetic suites. The three save-based suites below are local only. Keep personal data out of CI.

```powershell
dotnet run --file tests/Beta.cs -c Release
dotnet run --file tests/Exports.cs -c Release
dotnet run --file tests/Onboarding.cs -c Release
dotnet run --file tests/RecordingView.cs -c Release
dotnet run --file tests/AtlasRendering.cs -c Release
dotnet run --file tests/JournalText.cs -c Release
dotnet run --file tests/NobilitySearch.cs -c Release
dotnet run --file tests/WarbandFolders.cs -c Release
# Set these variables to local, authorized inputs outside the checkout.
dotnet run --file tests/Recovery.cs -c Release -- $native $oldest $middle
dotnet run --file tests/RecordingPolicy.cs -c Release -- $native $oldest $middle $latest
dotnet run --file tests/Capture.cs -c Release -- $native $oldest $middle $latest $unrelated
```

The capture suite simulates writes in a separate folder. Supply three successive states from one campaign and a fourth file from another. Compare source checksums before and after. Test migrations on copies and compare IDs, parent links, game times and hashes. Check SQLite integrity and foreign keys. For map timing, measure entry to first rendered content, then report initial and warmed draws separately. Include the sample count, median and 95th percentile, process working set and managed memory. Forced offscreen draws and simulated display scales cannot establish physical Windows responsiveness.

Use the project crest and fictional records with original schematic geography for public screenshots. Keep private title overrides, game modules, saves, runtime profiles, review captures and personal exports outside the repository and the package. Runtime and library notices ship under `Licenses`. See the [art credits](../Desktop/Assets/SOURCES.md).
