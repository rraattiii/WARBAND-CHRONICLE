using Avalonia.Controls;
using Avalonia.Input;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    Viewbox book = null!;
    AtlasView? atlas;
    Relief? terrain;
    bool preparing, closed;

    // Keep a single, branch-scoped map. A new journal also invalidates restored records.
    void ReleaseAtlas()
    {
        atlas?.Stop();
        atlas = null;
        terrain?.Dispose();
        terrain = null;
    }

    async Task OpenAtlas(string? code)
    {
        if (preparing || closed || journal is not { Entries.Length: > 0 } selected) return;
        preparing = true;
        frame.IsEnabled = false;
        try {
            if (atlas == null) {
                Cursor = new Cursor(StandardCursorType.Wait);
                int start = index;
                var result = await Task.Run(() => {
                    using var store = new HistoryStore(profile);
                    var sheets = Sheet.Read(store, selected.Entries.Select(e => e.Save));
                    var file = !example && !options.PlainMap && (options.Module ?? WarbandFolders.Discover().Module) is string module ? Path.Join(module, "map.txt") : null;
                    var relief = new Relief(file, sheets.FirstOrDefault(s => s.Locations.Any(Relief.Located)),example);
                    try {
                        relief.Draw(sheets[start]);
                        return (History: new Timeline(example, sheets), Map: relief);
                    } catch {
                        relief.Dispose();
                        throw;
                    }
                });
                if (closed || suspended || journal != selected) {
                    result.Map.Dispose();
                    return;
                }
                terrain = result.Map;
                atlas = new AtlasView(result.History, terrain, start, BackToBook) {OpenGuide=Help};
            }
            atlas.Resume(index, code);
            if(example) {
                atlas.PlayStarted=ObserveTour;
                exampleStage.Children.Remove(book);
                exampleStage.Place(atlas,row:1);
                if(tourStep>=0)TourPage(4);
            }else Content = atlas;
            atlas.Focus();
        } catch (Exception e) {
            ReleaseAtlas();
            if (!closed) await Dialogs.Message(this, "Atlas of Calradia", PlayerMessages.History(e));
        } finally {
            Cursor = null;
            frame.IsEnabled = true;
            preparing = false;
        }
    }

    void BackToBook(Settlement? place, bool holder)
    {
        if (atlas == null) return;
        if(example) {
            atlas.Stop();
            exampleStage.Children.Remove(atlas);
            exampleStage.Place(book,row:1);
        } else Content = book;
        tab = 4;
        Select(atlas.FrameIndex);
        if (place != null) realm!.FromAtlas(place, holder);
        sections[4].Focus();
    }
}
