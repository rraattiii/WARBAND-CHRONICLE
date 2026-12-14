# A player’s guide to Warband Chronicle

Warband Chronicle keeps a local journal of your single-player campaign. It works with **Mount & Blade: Warband Native 1.174 on 64-bit Windows**. Mods and older builds are outside the supported version.

## Getting started

The Windows beta is awaiting review. When a download is approved, use the project’s [GitHub Releases page](https://github.com/rraattiii/WARBAND-CHRONICLE/releases). If you already have a test ZIP, right-click it, choose **Extract All** and open **WarbandChronicle.exe** inside the extracted folder. Keep the other files beside it. The ZIP includes .NET. Normal use requires no installer, administrator access, account or internet connection.

This build is unsigned. Check where the file came from and compare its SHA-256 with the checksum supplied with your copy. If Windows warns you and you cannot confirm the source, stop and check with the project.

**Explore a fictional campaign** opens a separate example. Try the Army pages and **Realm → Atlas**. Choose **Leave example** to return to your journal.

## Start a journal

1. Save your Native game and let Warband finish writing it.
2. Choose **Find my saves** or **Import Save**. The usual folder is `Documents\Mount&Blade Warband Savegames\Native`. A numbered file such as `sg00.sav` is an ordinary slot. The game’s `last_savegame_backup.sav` may be an earlier state. Check the date before adding it.
3. If asked, choose the game’s `Modules\Native` folder containing `module.ini`. Steam’s **Browse local files** command can help you locate the installation. **Menu → Settings** remembers manually selected folders.
4. Check the character and date. Choose **Add a new campaign**, give it a name and import.
5. Each later save adds a record, sometimes called a snapshot. To continue your journal, select the character name on the left, choose the campaign and import the next file. Choose the actual previous save. Reusing the same slot is fine.

Chronicle never edits the game or your saved games. It records only what was available in each save. You can import the same file again to restore missing details on older records. A repeated file in the same campaign adds no second entry.

### What if I reloaded?

If you returned to day 100 after reaching day 120, choose day 100 as the parent of the new save. The old day 120 remains on a separate timeline. If you cannot tell which save you loaded, start a separate timeline. Choose **Choose timeline** under the character name to revisit the other ending. Two files can show the same time and still be different.

Select an entry on the left or use **Earlier save** and **Later save**. **Menu → Manage campaigns** can rename a campaign, archive it or return it to the journal. Archiving hides the campaign and keeps its records.

## Read the book

- **Chronicle** records changes between saves. A change in wealth shows the balance difference. It cannot tell you how the money changed hands.
- **Character**, **Army** and **Treasury** show the character, soldiers, prisoners, wages and finances at the selected save.
- **Army → Morale** shows the company’s saved value on a rounded 0–100 scale. Food contributes to Native’s calculation. A falling score alone cannot explain why it fell. **Provisions** counts each usable kind once for variety and excludes rotten food. The estimate assumes the current company size, no future purchases or spoilage and ordinary meals every 14 campaign hours. A dash means information is missing.
- **Realm → Council** lists active vassals of the selected kingdom. Choose a kingdom, filter or sort the list, then compare lords. The land count measures holdings, without assigning them equal economic value. A personal fief belongs to you directly. A kingdom can control many more places. **Changes** compares the previous recorded register.
- **Realm → Atlas** opens the current timeline. Drag the map, zoom, search with Ctrl+F, or choose a settlement. Use the rail to jump to a save. Play, pause and replay step through recorded states. Change filters distinguish a different kingdom from a different holder. Borders are estimates. If terrain is missing, the schematic view still shows recorded positions. Escape closes search or returns to the book.
- **Quests** uses saved progress and available objectives. A missing quest is insufficient evidence of failure.
- **Menu → Campaign records** lists milestones and highs and lows through the selected save. Select a row to visit its record. The first observation can be much later than the original event. **Personal note** adds your own words to a saved moment.

## Optional automatic recording

Recording is off by default. Enable **Record numbered saves** in **Menu → Settings** and check both folders. Keep Chronicle running. Only that save folder is watched. The game’s automatic backup stays out of automatic recording.

Open **Menu → Recording and review** to check the status. Unfamiliar saves wait as private copies in **Needs review**. Open the correct campaign before choosing a copy. Choose a previous record, a separate timeline or a new campaign.

For a campaign with a single timeline, select its latest record and choose **Link a slot to this campaign**. Only link a slot if subsequent saves will continue that record. Later saves with matching identity evidence can then be recorded automatically. **Unlink before loading an earlier game or reusing the slot.** If a reload passes the previous latest date before you save, Chronicle may be unable to detect the fork. Earlier dates, changed identities and ambiguous timelines need review. Use **Reload campaign** to refresh a journal that was already open.

Rapid overwrites, unavailable folders and a closed or paused application can leave gaps. Recording cannot recover intermediate states it never read. Use different in-game slots for important saves.

### Closing Chronicle

The normal close button exits. If you explicitly enable closing to the notification area while recording, use the crest beside the Windows clock to reopen Chronicle, pause or resume. Use **Exit Warband Chronicle** there or **Menu → Exit Chronicle** to stop it fully. Pause lasts for the current session. Turn recording off in Settings to keep it off.

**Start with Windows** is optional in the default profile. It creates a visible per-user Startup shortcut only after confirmation. Use the same action to remove it before moving or uninstalling the app.

## Backups and recovery

The journal alone cannot restore a game. Turn on recovery copies separately in **Settings**. Select a local folder outside the game and save directories. Re-import an older original to make a backup of it. Each completed copy includes an ordinary `.sav` and a matching description file. Keep both. These copies need disk space.

The default is **Keep all backups**. You can explicitly allow removal of older verified copies after a new backup. Protected copies and the last verified copy for a timeline root are retained. Protect important saves on individual forks yourself. Deleting a recovery copy leaves the journal intact.

1. Open **Menu → Backups** and select a copy. Chronicle checks it before offering actions.
2. Choose **Export verified copy** and select an empty folder outside your live saves and backup archive. Existing files are never replaced.
3. Close Warband. Keep the exported file safe. Make another copy and give it an unused numbered slot name such as `sg08.sav` only if that slot is free.
4. Copy that file into the Native save folder. If every slot is occupied, stop and preserve the existing saves before continuing. Open Warband and check the character and date.

If you lose the journal, the standalone recovery files still contain the original save bytes. In Settings choose the original backup directory, one level above **Chronicle-Recovery**, then verify and export a copy. Files without the matching local management record can be verified but cannot be deleted by Chronicle.

## Export and privacy

Choose **Menu → Export**. The current save is the latest one you can include. Use **From** and **Until** to narrow the range on this timeline. Both dates count.

- **Campaign book** opens with **The Chronicle**, a short selection of changes. Choose **The Complete Record** for every selected entry and its enabled details. Switch between printable HTML and plain text. The preview shows the opening in a reading view. Open the saved HTML offline to see the whole book. Use your browser’s Print command for A4, US Letter or **Microsoft Print to PDF**. Turn off browser headers and footers to keep local file paths off the page.
- **Campaign portrait** makes a landscape PNG at 1920 × 1080 or a portrait at 1080 × 1350. The map shows the last selected save. The largest company and highest balance cover only the selected dates.
- **Map comparison** places two political maps side by side at the same scale. The count is the number of places with different controlling kingdoms at the two dates. A place that changed hands and returned to its old kingdom counts as unchanged. Both saves need political records and settlement positions. Borders are estimates. Without local terrain, the Atlas labels the map as schematic.

Leave the name off for an anonymous heading, choose the character name or enter a sharing alias. A custom title and subtitle are optional. **Privacy and details** lets you include gold, holdings, the campaign label or personal notes. All four start off. In a book, notes belong to journal entries. A portrait can show an excerpt from the last selected note. Comparisons always show political control and omit personal holdings and notes.

After changing a setting, choose **Preview**, then **Save** and a new local filename. Check your own text, names and map labels before sharing. Nothing is uploaded.

## Troubleshooting and removal

- For an unreadable save, wait until Warband finishes writing, check the Native version and try another intact slot. Keep the original file.
- If recording stops, check the selected folder, available disk space and review queue. A linked or unavailable location can prevent recovery copies. Choose a local directory.
- If a database cannot open, close other copies of Chronicle and preserve the data directory. Opening a previous database upgrades it. Keep a separate copy before upgrading.
- To report a problem, open **Menu → About and credits** for the project address. Describe the app version and steps. Leave out saves, private screenshots, paths and campaign names.
- To uninstall, disable startup, fully exit and remove the extracted program folder. Your journal, settings, local activity log, review queue and default backups remain under `%LOCALAPPDATA%\Warband Chronicle`. Custom backups and exports remain where you put them. Preserve those files if you want to return. Leave the original Warband saves alone.
