using System.Text;

sealed class SaveReader(Stream stream) : BinaryReader(stream)
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public long Position => BaseStream.Position;
    private long Remaining => BaseStream.Length - Position;

    public void Skip(long bytes)
    {
        if (bytes < 0 || bytes > Remaining)
            throw new InvalidDataException($"Truncated record at byte {Position}");
        BaseStream.Position += bytes;
    }

    public int Count(string field, int minimumSize, int limit = 1_000_000)
    {
        int count = ReadInt32();
        if (count < 0 || count > limit || (long)count * minimumSize > Remaining)
            throw new InvalidDataException($"Invalid {field} count at byte {Position - 4}");
        return count;
    }

    public string Text(int limit = 1 << 20)
    {
        int length = Count("string byte", 1, limit);
        var bytes = new byte[length];
        BaseStream.ReadExactly(bytes);
        return Utf8.GetString(bytes).TrimEnd('\0');
    }

    public void SkipArray(string field, int itemSize) =>
        Skip((long)Count(field, itemSize) * itemSize);

    public bool ValidRecord()
    {
        return ReadInt32() switch {
            0 => false,
            1 => true,
            _ => throw new InvalidDataException($"Invalid record flag at byte {Position - 4}")
        };
    }
}
