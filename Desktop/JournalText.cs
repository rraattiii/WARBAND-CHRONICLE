using System.Globalization;

namespace WarbandChronicle;

static class JournalText
{
    static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public static string Date(string day)
    {
        // Keep the game's leap days, even when the Gregorian calendar would reject them.
        var parts = day.Split('-');
        string month = English.DateTimeFormat.GetMonthName(int.Parse(parts[1], English));
        return $"{int.Parse(parts[2], English)} {month}, {parts[0]}";
    }

    public static string Digits(long value) => value.ToString("N0", English);
    public static string Signed(long? value) => value?.ToString("+#,0;−#,0;0", English) ?? "—";
    public static string Decimal(double value, string format = "#,0.##") => value.ToString(format, English);
    public static string Count(long n, string singular, string? plural = null) =>
        $"{Digits(n)} {(n == 1 ? singular : plural ?? singular + "s")}";
    public static string Coins(long n) => Count(n, "denar");

    static readonly string[] Small = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight",
                                     "nine", "ten", "eleven", "twelve"];
    public static string Number(long n) => n >= 0 && n < Small.Length ? Small[n] : Digits(n);
    public static string Initial(string word) => char.ToUpperInvariant(word[0]) + word[1..];

    public static string PayEstimate(double? weeks)
    {
        if (weeks == null) return "The company draws no weekly wages.";
        if (weeks == 0) return "The treasury is empty.";
        if (weeks < 0.1) return "Estimated pay at current wages   ·   Less than a day";
        string amount = Decimal(weeks.Value, "#,0.#");
        return $"Estimated pay at current wages   ·   {amount} {(amount == "1" ? "week" : "weeks")}";
    }

    public static string? Standing(string name, long? change) => change switch {
        > 0 => $"{name} thinks more highly of us.",
        < 0 => $"Our standing with {name} has fallen.",
        _ => null
    };

    // Schema 4 stores the original sentence. Only recast recognised wording for
    // the matching kind. Keep names and unrecognised records intact.
    public static string Politics(RealmChange change)
    {
        string text = change.Text;
        string Ending(string old, string replacement) => text.EndsWith(old, StringComparison.Ordinal)
            ? text[..^old.Length] + replacement : text;

        if (change.Kind is "marshalChanged" or "leaderChanged") {
            string office = change.Kind == "marshalChanged" ? "Marshal" : "Ruler";
            string marker = $" · {office} changed from Vacant to ";
            int index = text.IndexOf(marker, StringComparison.Ordinal);
            if (index > 0 && text.EndsWith('.')) {
                string kingdom = text[..index];
                string name = text[(index + marker.Length)..^1];
                string article = kingdom.StartsWith("Kingdom of ", StringComparison.Ordinal) ? "the " : "";
                return $"{name} is now {office.ToLowerInvariant()} of {article}{kingdom}.";
            }
            string post = $" · {office} changed from ";
            int split = text.IndexOf(post, StringComparison.Ordinal);
            const string vacant = " to Vacant.";
            if (split > 0 && text.EndsWith(vacant, StringComparison.Ordinal)) {
                string former = text[(split + post.Length)..^vacant.Length];
                return $"{text[..split]} · {former} is no longer {office.ToLowerInvariant()} and the post is vacant.";
            }
            return text;
        }

        return change.Kind switch {
            "warBegan" when text.EndsWith(" went from truce to war.", StringComparison.Ordinal) =>
                Ending(" went from truce to war.", " are at war after a truce."),
            "warBegan" => Ending(" went from peace to war.", " are now at war."),
            "playerFactionChanged" when text.StartsWith("Player allegiance changed from ", StringComparison.Ordinal) =>
                "Our allegiance changed from " + text["Player allegiance changed from ".Length..],
            "truceExpired" => Ending(" are at peace with the recorded truce period elapsed.",
                " are at peace now that the truce period has passed."),
            "truceEnded" => Ending(" are at peace with no remaining truce recorded.",
                " are at peace with no truce listed."),
            "kingdomInactive" => Ending(" became inactive (inactive).", " became inactive."),
            "playerKingdomAppeared" when text.StartsWith("The player’s kingdom appeared as ", StringComparison.Ordinal) && text.EndsWith('.') =>
                text["The player’s kingdom appeared as ".Length..^1] + " is now our kingdom.",
            _ => text
        };
    }
}
