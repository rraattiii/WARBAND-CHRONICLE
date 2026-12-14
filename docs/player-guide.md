# A player’s guide to Warband Chronicle

Warband Chronicle keeps a local journal of your single-player campaign. It works with **Mount & Blade: Warband Native 1.174 on 64-bit Windows**. Mods and older builds are outside the supported version.

## Getting started

The [project page](https://kotchuashvili.com/projects/warband-chronicle/) lists the current public Windows download and checksum. Right-click the ZIP, choose **Extract All** and open **WarbandChronicle.exe** inside the extracted folder. Keep the other files beside it. The ZIP includes .NET. Normal use requires no installer, administrator access, account or internet connection.

This build is unsigned. Check where the file came from and compare its SHA-256 with the checksum supplied with your copy. If Windows warns you and you cannot confirm the source, stop and check with the project.

Choose **How it works** or press **F1** to open the illustrated guide. **Take a quick tour** opens six steps in the fictional campaign. Skip or restart it whenever you like. Closing the guide takes you back to the page and save you were reading.

**Explore an example campaign** opens a separate fictional journal. Try the Army pages and **Realm → Atlas**. Choose **Leave example** to return to your journal.

If you’d like to support future projects, choose **Support my work** on the welcome page or **Menu → Support on Patreon** in a journal. The same link appears in the credits. Only choosing a link opens Patreon in your browser. Every feature stays free and works offline.

## Start a journal

1. Save your Native game and let Warband finish writing it.
2. Choose **Find my saves**. Select the character and date you recognize. Check the company size, gold and slot if several entries look alike.
3. Check the suggested campaign name, change it if you like and choose **Open this campaign**.

The highlighted regular slot is the file written most recently. It may have an earlier campaign date. If a slot is missing, open **Can’t find your save?** and try **Choose save folder** or **Choose a save**. The usual folder is `Documents\Mount&Blade Warband Savegames\Native`. A numbered file such as `sg00.sav` is an ordinary slot. Warband’s automatic backup may be an earlier state. If asked, select your installation’s `Modules\Native` folder. Steam’s **Browse local files** can help. To remember your folders, open **Menu → Settings → Advanced settings**.

For later saves, use **Import Save**. Choose **Continue an existing campaign** and confirm which entry you played from, or **Track as a separate campaign** for a different adventure. Reusing the same slot is fine. A matching character name alone cannot tell Chronicle which journal you meant.

Chronicle never edits the game or your saved games. It records only what was available in each save. For an older entry with gaps, select the same save and use **Advanced options** to restore missing details. A repeated file in the same campaign adds no second entry.

### What if I reloaded?

If you returned to day 100 after reaching day 120, use **Choose where this save belongs** to select the entry from day 100 if you have it. The old day 120 remains on a separate timeline. If you cannot tell which save you loaded, choose **Keep a separate timeline**. Choose **Choose timeline** under the character name to revisit the other ending. Two files can show the same time and still be different.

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

Recording is off by default. In **Settings**, check **Automatically record saves** and choose **Set up recording**. Check the folder, then choose **Start recording**. Leave Chronicle running. Only numbered slots in this folder are watched. Warband’s automatic backup stays available for manual import.

**Confirm every new save** is the default. Select the recording status or open **Menu → Recording and review**. Choose **Review save**, check the character and date, then choose the campaign and timeline. **Later** keeps the file here. Choose **View details** and open the waiting list. **Set aside** moves a waiting copy to another folder after checking its contents. Waiting files take space. A warning appears at 80% capacity. Recording pauses when a capture reaches 100 copies or 512 MiB. The last capture can take the queue over the size limit. Review or set aside copies before resuming.

To follow a slot, use **Choose a campaign and slot** in setup. The slot must match the latest save on a single timeline. **Continue this campaign automatically** assumes that later matching saves continue that timeline. A reload may be invisible if you play beyond the previous date before saving again. Keep confirmation on if you revisit old saves. To return to confirmation, open the recording status, choose **View details → Change campaign** and start with the default. Other slots always need review.

If you discover an incorrect link, keep the original history. Use **Track as a separate campaign** with the surviving saves or exported copies to rebuild the correct sequence. Existing notes stay with the originals. Chronicle cannot reconstruct overwritten files.

Rapid overwrites, unavailable folders and a closed or paused application can leave gaps. Recording cannot recover intermediate states it never read. Use different in-game slots for important saves.

### Closing Chronicle

When recording is on, closing the window can ask whether to keep recording. Choose **Keep recording** to hide the window in the notification area. Use the crest beside the Windows clock to reopen, pause or resume. **Run in the background** in Settings also enables this behavior. **Exit Chronicle** stops recording. You can exit from the welcome page, the journal menu or the notification area. Pause lasts for the current session. Turn recording off in Settings to keep it off.

**Start with Windows** is optional in the default profile. It creates a visible per-user Startup shortcut only after confirmation. Use the same action to remove it before moving or uninstalling the app.

## Backups and recovery

The journal alone cannot restore a game. Turn on **Back up my saves** separately in **Settings**. You can change the backup folder under **Advanced settings**. Keep it outside the game and save directories. A waiting save still needs review. Adding a save to history and making its backup are separate steps. If a backup fails, review the waiting copy or re-import the original. Check **Backups** before relying on a copy. Each completed copy includes an ordinary `.sav` and a matching description file. Keep both. These copies need disk space.

The default is **Keep all backups**. You can explicitly allow removal of older verified copies after a new backup. Copies marked **Keep during cleanup** and the last verified copy for a timeline root are retained. Use **Keep during cleanup** for important saves on each path. Deleting a recovery copy leaves the journal intact.

1. Open **Menu → Backups** and choose **Verify backup** for the copy you need.
2. Choose **Export a copy** and select an empty folder outside your live saves and backup archive. Existing files are never replaced.
3. Close Warband. Keep the exported file safe. Make another copy and give it an unused numbered slot name such as `sg08.sav` only if that slot is free.
4. Copy that file into the Native save folder. If every slot is occupied, stop and preserve the existing saves before continuing. Open Warband and check the character and date.

If you lose the journal, the standalone recovery files still contain the original save bytes. In Settings choose the original backup directory, one level above **Chronicle-Recovery**, then verify and export a copy. Keep the backup folder in its original location. Without a local receipt, Chronicle can check an intact copy against its metadata and export it, but cannot delete it. A conflicting receipt blocks recovery. Moving the folder can cause that warning. Return to the original location and check the files again.

## Export and privacy

Choose **Menu → Export**. The current save is the latest one you can include. Use **From** and **Until** to narrow the range on this timeline. Both dates count.

- **Campaign book** opens with **The Chronicle**, a short selection of changes. Choose **The Complete Record** for every selected entry and its enabled details. Switch between printable HTML and plain text. The preview shows the opening in a reading view. Open the saved HTML offline to see the whole book. Use your browser’s Print command for A4, US Letter or **Microsoft Print to PDF**. Turn off browser headers and footers to keep local file paths off the page.
- **Campaign portrait** makes a landscape PNG at 1920 × 1080 or a portrait at 1080 × 1350. The map shows the last selected save. The largest company and highest balance cover only the selected dates.
- **Map comparison** places two political maps side by side at the same scale. The count is the number of places with different controlling kingdoms at the two dates. A place that changed hands and returned to its old kingdom counts as unchanged. Both saves need political records and settlement positions. Borders are estimates. Without local terrain, the Atlas labels the map as schematic.

Leave the name off for an anonymous heading, choose the character name or enter a sharing alias. A custom title and subtitle are optional. **Privacy and details** lets you include gold, holdings, the campaign label or personal notes. All four start off. In a book, notes belong to journal entries. A portrait can show an excerpt from the last selected note. Comparisons always show political control and omit personal holdings and notes.

After changing a setting, choose **Preview**, then **Save** and a new local filename. Check your own text, names and map labels before sharing. Nothing is uploaded.

## Check the status of a save

Open **Recording and review** to see the first waiting save. If none are waiting, check which recorded entry is shown. Use **Check again** or **View details → Refresh** after a new save or a change to the backup folder. Choose **Choose save folder** if the folder has moved. Check the new location before starting recording again. A verified backup matches the exact contents of the displayed save. Another file from the same minute does not count. If a backup failed, check **Settings → Advanced settings → Backups**. For a waiting copy already in history, use **Try backup again**. For a manual import, select the same file again with backups enabled.

## Update the portable app

If you use **Start with Windows**, turn it off in the old copy before updating. Choose **Exit Chronicle** and make sure the old recorder has stopped. Keep a separate copy of the local data folder and any custom backup directory. Extract the newer ZIP to a different folder and open its executable. The app uses your existing local history. Check your entries, notes and backup location before removing the old program folder. If you want automatic startup, turn it back on from the new copy. Earlier builds may be unable to read an upgraded database.

## Troubleshooting and removal

- For an unreadable save, wait until Warband finishes writing, check the Native version and try another intact slot. Keep the original file.
- If recording stops, check the selected folder, available disk space and review queue. A linked or unavailable location can prevent recovery copies. Choose a local directory.
- If a database cannot open, close other copies of Chronicle and preserve the data directory. Opening a previous database upgrades it. Keep a separate copy before upgrading.
- To report a problem, open **Menu → About and credits** for the project address. Describe the app version and steps. Leave out saves, private screenshots, paths and campaign names.
- To uninstall, disable startup, fully exit and remove the extracted program folder. Your journal, settings, local activity log, review queue and default backups remain under `%LOCALAPPDATA%\Warband Chronicle`. Custom backups and exports remain where you put them. Preserve those files if you want to return. Leave the original Warband saves alone.
