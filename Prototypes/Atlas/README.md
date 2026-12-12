# Atlas of Calradia

This standalone Windows preview is for private visual review. It has no entry point in the released desktop app. Keep its output separate from the desktop release because both projects use the same assembly name for Chronicle's shared resources and internal APIs.

## Run locally

Use .NET 10 on Windows. From the checkout root, set `$db` to a Chronicle history database with the Assignment 011 settlement and realm records. Set `$terrain` to the installed Native module's `map.txt` or omit the terrain option for a schematic map.

```powershell
dotnet run --project Prototypes/Atlas -c Release -- --history "$db" --terrain "$terrain"
```

Select a campaign with `--campaign "name"` if the database contains several. Use `--tip ID` to choose the end of a branch. All snapshots on that path need settlement and kingdom data.

- **Synthetic demo** opens on the first change. Choose the first date and press **Play** to see all seven records. One interval changes the holder while the kingdom stays the same.
- **Campaign saves** shows the chosen lineage. Select a date, step with the arrow keys or use Space to play and pause. Home and End jump to the first and last records.
- Select a settlement to inspect its holder and kingdom. Select a kingdom to highlight its lands. Zoom with the wheel, drag to pan and press Escape to stop playback and reset the view.

## Evidence and limits

The source database opens read-only. SQLite copies it to a disposable profile before Chronicle opens the history store. A second disposable profile receives fictional records via `HistoryStore.Import`. The demo borrows the initial geography and distribution of holdings. Its dates and subsequent changes are fictional. Both profiles are discarded after loading.

Both timelines use the existing `CampaignHistory.Lineage`, `SettlementsAt`, realm and transfer queries. The preview has no save parser. The local terrain file supplies relief and water only. The map assumes fixed Native locations and short timelines. Shading assigns land to the nearest settlement as a visual estimate. Only the settlements have recorded control and ownership.

Append `--verify "$privateOutput"` to run the checks and render the preview offscreen. This tests coordinate projection, marker selection, empty terrain, timeline separation, transfers and timed playback. Keep all captures and data files private, including images of the synthetic timeline.
