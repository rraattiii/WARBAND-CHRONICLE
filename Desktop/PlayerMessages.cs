namespace WarbandChronicle;

// Keep parser and command-line diagnostics out of the journal.
static class PlayerMessages
{
    public static bool Unsupported(Exception error) => error is InvalidDataException &&
        error.Message.Contains("version",StringComparison.OrdinalIgnoreCase) &&
        !error.Message.StartsWith("Unsupported history database version",StringComparison.Ordinal);

    public static string History(Exception error) => error switch {
        UnauthorizedAccessException => "Windows denied access to the campaign history. Check your folder permissions and try again.",
        IOException => "Couldn’t read the campaign history. Check that your local files are available.",
        InvalidDataException when error.Message.StartsWith("Unsupported history database version", StringComparison.Ordinal)
            => "This version of Chronicle can’t open that history. The records are unchanged. Try the version that created it or a newer one.",
        ArgumentException when error.Message.Contains("--db", StringComparison.Ordinal)
            => "Use a profile name of 1 to 64 letters, numbers, hyphens or underscores.",
        ArgumentException when error.Message.StartsWith("Unknown campaign", StringComparison.Ordinal)
            => "That campaign is missing. Choose another campaign.",
        _ => "Couldn’t open these records. Close any other copies of Chronicle and try again."
    };

    public static string Import(Exception error) => error switch {
        ArgumentException when error.Message.Contains("already exists", StringComparison.Ordinal)
            => "A campaign already has that name. Choose another name.",
        ArgumentException when error.Message.Contains("SHA-256", StringComparison.Ordinal)
            => "This file doesn’t match a save in this campaign. Choose the original file.",
        ArgumentException when error.Message.Contains("predates", StringComparison.Ordinal)
            => "This save is older. Choose an earlier save to continue from, or start a new timeline.",
        ArgumentException when error.Message.Contains("Parent snapshot", StringComparison.Ordinal)
            => "Choose a previous save from this campaign.",
        InvalidDataException when error.Message.Contains("128 MiB", StringComparison.Ordinal)
            => "This file is too large to open. Choose a Warband save up to 128 MiB.",
        InvalidDataException when error.Message.EndsWith("in the main party.", StringComparison.Ordinal)
            => "The party roster is incomplete or lists a hero more than once. Try another save.",
        EndOfStreamException => "This save is incomplete. Choose another save or a backup.",
        IOException when error.Message is "Save changed during capture." or "Save changed." or "Short read." =>
            "The save changed while Chronicle was reading it. Close this window and select it again.",
        IOException when (error.HResult & 0xffff) is 32 or 33 =>
            "This save is in use. Wait for Warband to finish saving and try again.",
        IOException when error.Message=="Linked save." => "Choose the original save file on this computer.",
        IOException when error.Message=="Local files only." => "Choose a save and Native folder on this computer.",
        InvalidDataException when error.Message=="Invalid save size." => "Choose a complete Warband save up to 128 MiB.",
        InvalidDataException when error.Message=="Waiting file has changed." =>
            "The waiting copy has changed. Check the original save or a verified backup. This copy won’t be added.",
        InvalidDataException when error.Message.Contains("signature") =>
            "This file doesn’t look like a Warband save. Choose a Native saved game.",
        InvalidDataException when error.Message.Contains("count mismatch") =>
            "This save and the game files don’t match. Choose a Native 1.174 save and its Native folder.",
        FileNotFoundException or DirectoryNotFoundException => "A file is missing. Check the save and the Native folder.",
        UnauthorizedAccessException => "Windows denied access. Check the save and folder permissions.",
        InvalidDataException when error.Message.StartsWith("Truncated record", StringComparison.Ordinal)
            => "This save is incomplete. Choose another save or a backup.",
        InvalidDataException when error.Message.StartsWith("Unsupported history database version", StringComparison.Ordinal)
            => History(error),
        InvalidDataException when Unsupported(error)
            => "This save isn’t supported yet. Choose a Warband Native 1.174 save.",
        InvalidDataException or OverflowException or System.Text.DecoderFallbackException
            => "Couldn’t read this save. Check that the save and game files are both from Native 1.174.",
        IOException => "Couldn’t read these files. Check that they’re on this computer and try again.",
        _ => "Couldn’t add this save. Check the campaign and try again."
    };
}
