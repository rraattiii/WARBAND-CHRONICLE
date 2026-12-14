#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../Desktop/WarbandFolders.cs

using WarbandChronicle;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

var root = Directory.CreateTempSubdirectory("chronicle-folders-");
try {
    string documents = Path.Join(root.FullName, "My Documents");
    string saves = Path.Join(documents, "Mount&Blade Warband Savegames", "Native");
    string steam = Path.Join(root.FullName, "Steam");
    string library = Path.Join(root.FullName, "More games");
    string game = Path.Join(library, "steamapps", "common", "MountBlade Warband");
    string module = Path.Join(game, "Modules", "Native");
    WarbandFolders Find() => WarbandFolders.Find([null, "relative", documents], [null], [steam]);

    Check(Find() == new WarbandFolders(null, null), "Missing install must allow manual selection");
    Directory.CreateDirectory(saves);
    Directory.CreateDirectory(module);
    Directory.CreateDirectory(Path.Join(steam, "steamapps"));
    string index = Path.Join(steam, "steamapps", "libraryfolders.vdf");
    File.WriteAllText(index, "malformed\n\"path\" \"relative\"");
    Check(Find() == new WarbandFolders(saves, null), "Save discovery must be independent");
    File.AppendAllText(index, "\n\t\"path\"\t\t\"" + library.Replace(@"\", @"\\") + "\"\n");
    File.WriteAllText(Path.Join(module, "module.ini"), "");
    Check(Find().Module == null, "Incomplete module should not be suggested");

    foreach (var file in new[] { "troops", "factions", "quests", "triggers", "simple_triggers", "info_pages",
                                 "scenes", "party_templates", "item_kinds1" })
        File.WriteAllText(Path.Join(module, file + ".txt"), "");
    Check(Find() == new WarbandFolders(saves, module), "Alternate Steam library with spaces");
    Check(WarbandFolders.Find([], [game], []) == new WarbandFolders(null, module), "Direct install");
    Check(WarbandFolders.Find([], [], [library]).Module == module, "Default Steam library");
    var alias=Path.Join(game,".");
    Check(WarbandFolders.Locate([documents,Path.Join(documents,".")],[game,alias],[steam]).Modules.Length==1,
        "One install exposed by two paths must not require a choice");
    var other=Path.Join(root.FullName,"Other");var alternative=Path.Join(other,"Modules","Native");
    Directory.CreateDirectory(alternative);
    foreach(var file in Directory.GetFiles(module))File.Copy(file,Path.Join(alternative,Path.GetFileName(file)));
    var detected=WarbandFolders.Locate([documents],[other,game],[]);
    Check(detected.Modules.Length==2 && detected.Defaults.Module==null,"Never silently pick one of two installations");
    Check(!Directory.EnumerateFileSystemEntries(saves).Any(), "An empty save directory must stay empty");
    Console.WriteLine("Folder detection and manual fallback checks passed.");
} finally {
    root.Delete(recursive: true);
}
