namespace WarbandChronicle;

// Keep parser and command-line diagnostics out of the journal.
static class PlayerMessages
{
    public static string History(Exception error) => error switch {
        UnauthorizedAccessException => "Windows denied access to the campaign history.",
        IOException => "Couldn’t read the campaign history. Check that your local files are available.",
        InvalidDataException when error.Message.StartsWith("Unsupported history database version", StringComparison.Ordinal)
            => "This version of Chronicle can’t open that history. The records are unchanged.",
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
        EndOfStreamException => "This save is incomplete. Choose another file.",
        FileNotFoundException or DirectoryNotFoundException => "A file is missing. Check the save and the Native folder.",
        UnauthorizedAccessException => "Windows denied access. Check the save and folder permissions.",
        InvalidDataException when error.Message.StartsWith("Truncated record", StringComparison.Ordinal)
            => "This save is incomplete. Choose another file.",
        InvalidDataException when error.Message.StartsWith("Unsupported history database version", StringComparison.Ordinal)
            => History(error),
        InvalidDataException when error.Message.Contains("version", StringComparison.OrdinalIgnoreCase)
            => "Choose a save from Warband Native 1.174.",
        InvalidDataException or OverflowException or System.Text.DecoderFallbackException
            => "Couldn’t read this save. Check that the save and game files are both from Native 1.174.",
        IOException => "Couldn’t read the files. Wait for Warband to finish saving and try again.",
        _ => "Couldn’t add this save. Check the campaign and try again."
    };
}
