using Microsoft.Win32;

namespace WarbandChronicle;

// Keep ambiguity visible. Only the user can select a save or assign it to a campaign.
sealed record WarbandFolders(string? Saves, string? Module)
{
    public static WarbandFolders Discover() => Search().Defaults;
    public static Installations Search()
    {
        string? Read(string key, string value)
        {
            if (!OperatingSystem.IsWindows()) return null;
            try { return Registry.GetValue(key, value, null) as string; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) {
                return null;
            }
        }

        const string software = @"HKEY_LOCAL_MACHINE\SOFTWARE\";
        const string uninstall = @"Microsoft\Windows\CurrentVersion\Uninstall\Steam App 48700";
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        return Locate(
            [Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
             Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents")],
            [Read(software + @"WOW6432Node\" + uninstall, "InstallLocation"),
             Read(software + uninstall, "InstallLocation"), Path.Join(programFiles, "Mount&Blade Warband")],
            [Read(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
             Read(software + @"WOW6432Node\Valve\Steam", "InstallPath"), Path.Join(programFiles, "Steam")]);
    }

    static bool Local(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return false;
        if (!OperatingSystem.IsWindows()) return true;
        if (!Path.IsPathRooted(path) || path[1] != ':') return false;
        try { return new DriveInfo(path[..1]).DriveType is DriveType.Fixed or DriveType.Removable; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    static IEnumerable<string> Libraries(string steam)
    {
        yield return steam;
        string[] lines;
        try { lines = File.ReadAllLines(Path.Join(steam, "steamapps", "libraryfolders.vdf")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { yield break; }
        foreach (var line in lines) {
            var parts = line.Split('"');
            if (parts.Length < 5 || (parts[1] != "path" && !int.TryParse(parts[1], out _))) continue;
            string root = parts[3].Replace(@"\\", @"\");
            if (Local(root)) yield return root;
        }
    }

    internal static WarbandFolders Find(IEnumerable<string?> documents, IEnumerable<string?> games,
                                         IEnumerable<string?> steamRoots)
        => Locate(documents,games,steamRoots).Defaults;

    internal static Installations Locate(IEnumerable<string?> documents, IEnumerable<string?> games,
                                         IEnumerable<string?> steamRoots)
    {
        static string Normal(string path)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var saves = documents.Where(Local)
            .Select(d => Path.Join(d, "Mount&Blade Warband Savegames", "Native")).Where(Directory.Exists).Select(Normal).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var steamGames = steamRoots.Where(Local).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(root => Libraries(root!))
            .Select(root => Path.Join(root, "steamapps", "common", "MountBlade Warband"));
        var modules = games.Where(Local).Concat(steamGames)
            .Select(game => Path.Join(game, "Modules", "Native")).Where(Directory.Exists).Select(Normal)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return new(saves,modules.Where(Supported).ToArray());
    }

    public static bool Supported(string dir)
    {
        string[] required = ["module.ini", "troops.txt", "factions.txt", "quests.txt", "triggers.txt",
                             "simple_triggers.txt", "info_pages.txt", "scenes.txt", "party_templates.txt", "item_kinds1.txt"];
        return required.All(file => File.Exists(Path.Join(dir,file)));
    }
}

sealed record Installations(string[] Saves,string[] Modules)
{
    public WarbandFolders Defaults => new(Saves.Length==1?Saves[0]:null,Modules.Length==1?Modules[0]:null);
}
