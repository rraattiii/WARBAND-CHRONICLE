# Atlas of Calradia

This standalone review harness exercises the shared controls in `Desktop/Atlas`. Players open **Realm → Atlas** in the desktop journal. The desktop’s fictional journal uses original geography. This harness can also generate a test timeline from local settlements. Keep its output in a separate folder because the two projects use the same assembly name for Chronicle’s shared resources and internal APIs. The existing .NET 10 and Avalonia projects provide all runtime dependencies.

## Launch

From the checkout root, supply a Chronicle history database with Native settlement records. In PowerShell, set `$db` to the profile file and `$terrain` to the installed Native module’s `map.txt`.

```powershell
dotnet run --project Prototypes/Atlas -c Release -- --history "$db" --terrain "$terrain"
```

Use `--campaign "name"` for multiple campaigns and `--tip ID` to choose a branch. Omitting the terrain file gives a schematic view. Without history the Atlas shows an empty page. The fictional example needs a populated starting register with at least four towns across two kingdoms.

## Explore

- **My campaign** starts at the first recorded save. Select a settlement, a kingdom in the table or **Find**. Type part of a displayed name. Use arrows or Page Up and Page Down to browse, Enter to select and Escape to close.
- Zoom at the pointer with the wheel and drag to pan. Plus, minus and **Reset view** also adjust the map. A blue double ring marks the selection. A solid red ring marks a change of kingdom. A broken red ring marks a change of holder alone.
- Drag or click the timeline to seek. The arrow keys step one record at a time. Home and End go to the first and last records. Space plays or pauses. The speed button cycles from 1× through 2×, 4× and 0.5×.
- **Changes only** skips saves without reported changes of rule or ownership during playback. Earlier and Later always step one save. The arrows beside the settlement name visit other changes on the same date.
- **Example campaign** demonstrates seven fictional records including a change of holder with no change of kingdom. The example contains no simulated garrison or prosperity figures.

## Evidence and limits

SQLite opens the source read-only. A disposable copy allows the existing history store to initialise safely. The example uses a second disposable profile seeded with the opening geography and distribution of holdings. Both use the existing schema, `CampaignHistory.Lineage`, `SettlementsAt`, realm and transfer queries. Both copies are removed after loading. History stays in memory during playback. No original save is needed.

The map assumes stable Native geography. Water and relief come from the local terrain mesh. The same reversible coordinate transform applies to distance samples and settlement sites. Each land pixel has one nearest site. Political colour follows that site’s current allegiance. The map never warps the displayed coordinates or coastline. Boundaries are estimates. At most six political images are cached. Missing registers interrupt comparisons. Unknown ownership remains distinct from a vacant holding.

## Local verification

Append `--verify "$privateOutput"` to the launch command to exercise the populated Native validation profile. Checks include marker placement, empty terrain, search, controls, filtered playback, synthetic timelines up to 5,000 records and offscreen rendering at five resolutions and three scales. The 5,000-record check exercises the viewer in memory. It does not benchmark importing 1,000 saves.

Use a different output directory and add `--capture-steps` to record timed application frames during automated example playback. Encoding takes place outside Chronicle. Keep all captures, histories and logs private.
