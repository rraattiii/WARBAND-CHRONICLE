namespace WarbandChronicle;

// A status check describes one file. Never combine the latest history row with a
// different pending capture or a verification from a previous check.
sealed record RecordingReport(string[] Files, ReviewUsage Usage, string Identity = "", string Details = "",
    string Protection = "", SnapshotInfo? Recorded = null, bool Retry = false, string? Problem = null,
    string Following = "", string Policy = "", bool Failed = false);

enum RecordingStep { ChooseFolder, Resume, Settings, Review, RetryBackup, History, Refresh, Waiting, Backups }

sealed record RecordingCard(string Heading, string Explanation, RecordingStep Step, string Action, string Identity = "")
{
    internal static SnapshotInfo[] ContainingTips(List<SnapshotInfo> rows, long entry)
    {
        var tips = CampaignHistory.Tips(rows)
            .Where(t => CampaignHistory.Lineage(rows,t.Id).Contains(entry)).ToArray();
        return tips.Length > 0 ? tips : throw new InvalidDataException("Entry unavailable.");
    }

    internal static RecordingCard For(RecordingReport report, string state, CapturePhase? phase, bool failedBackup)
    {
        var row = report.Recorded;
        bool waiting = report.Files.Length > 0;
        string who = report.Identity;
        string following = report.Following;
        if (report.Usage.Full && state == "Automatic recording off")
            return new("Your waiting list is full", "Recording is off. Review the waiting copies to make room.",
                RecordingStep.Waiting, "Review saves");
        if (report.Usage.Full)
            return new("Recording paused", "Your waiting list is full. Review saves to make room, then resume recording.",
                RecordingStep.Waiting, "Review saves", following);
        if (state == "Save folder unavailable")
            return new("Recording has stopped", "Chronicle couldn’t find your Warband save folder.",
                RecordingStep.ChooseFolder, "Choose save folder", following);
        if (report.Problem != null)
            return new("Couldn’t check your saves", report.Problem, RecordingStep.Refresh, "Try again", who);
        if (state == "Recording paused")
            return new(state, "New saves won’t be recorded until you resume or restart Chronicle.",
                RecordingStep.Resume, "Resume recording", following);
        if (report.Retry)
            return new("Campaign recorded, backup failed", "Your history is up to date for this save. Chronicle kept a copy so you can try again.",
                RecordingStep.RetryBackup, "Try backup again", who);
        if (report.Failed && waiting && row != null)
            return new("Campaign recorded, backup failed", "Backups are off. Turn them on before you retry this waiting copy.",
                RecordingStep.Settings, "Open settings", who);
        if (state == "Recording error")
            return new("Recording needs attention", phase == CapturePhase.Unreadable ?
                "Chronicle couldn’t read a save. Check that it’s a complete Native save." :
                "Check the save folder and the Warband installation in Advanced settings.",
                RecordingStep.Settings, "Open settings", following);
        if (waiting) {
            if (row != null)
                return new("Already in your history", "Review this copy to clear it from the waiting list. The existing entry will be kept.",
                    RecordingStep.Review, "Review copy", who);
            return new("New save found", "Review this save before adding it to your history.",
                RecordingStep.Review, "Review save", who);
        }
        if (state == "Automatic recording off")
            return new("Automatic recording is off", "Add saves yourself or turn on recording in Settings.",
                RecordingStep.Settings, "Open settings");
        if (phase is CapturePhase.Writing or CapturePhase.Detected or CapturePhase.Captured or CapturePhase.BackingUp ||
            state == "Starting recording")
            return new("Checking your saves", "Give Chronicle a moment to finish checking the folder and its files.",
                RecordingStep.Refresh, "Check again", following);
        if (failedBackup)
            return new("A backup needs attention", "Check your backups. You may need to import the original save again.",
                RecordingStep.Backups, "View backups");
        if (row != null) {
            string when = DateTimeOffset.TryParse(row.ImportedUtc, out var time) ? $"Recorded {time.LocalDateTime:g}." : "Saved in your history.";
            return new(phase == CapturePhase.Imported ? "Your campaign was recorded" : "This save is in your history",
                when + " " + report.Protection, RecordingStep.History, "View campaign", who);
        }
        return new("Waiting for a save", "Chronicle is watching for numbered saves in your Warband folder.",
            RecordingStep.Refresh, "Check again", following);
    }
}
