sealed partial class HistoryStore
{
    public bool Archived(string name)
    {
        using var cmd = Command("SELECT archived FROM campaigns WHERE label=$name");
        cmd.Parameters.AddWithValue("$name",name);
        return cmd.ExecuteScalar() is 1L;
    }

    public void Revise(CampaignInfo entry, string name, bool hide)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 180) throw new ArgumentException();
        using var cmd = Command("UPDATE campaigns SET label=$name, archived=$hide WHERE id=$id AND label=$old");
        cmd.Parameters.AddWithValue("$name",name.Trim());
        cmd.Parameters.AddWithValue("$hide",hide);
        cmd.Parameters.AddWithValue("$id",entry.Id);
        cmd.Parameters.AddWithValue("$old",entry.Campaign);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException();
    }

    public void Annotate(long id, string? text)
    {
        if (text?.Length > 8000) throw new ArgumentException();
        using var cmd = Command("UPDATE snapshots SET note=$note WHERE id=$id");
        cmd.Parameters.AddWithValue("$id",id);
        cmd.Parameters.AddWithValue("$note",string.IsNullOrWhiteSpace(text) ? DBNull.Value : text.Trim());
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException();
    }
}
