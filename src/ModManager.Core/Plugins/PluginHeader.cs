using System.Buffers.Binary;
using System.Text;

namespace ModManager.Core.Plugins;

/// <summary>What a plugin's TES4 header says: its master flag, its light flag and the masters it names.
/// Anything malformed reads as null, "unknown", and callers treat unknown as a regular plugin with no
/// masters to check. A turn-on is never blocked because a header couldn't be read.</summary>
public sealed record PluginHeader(bool IsMaster, bool IsLight, IReadOnlyList<string> Masters)
{
    private const int RecordHeader = 24;
    private const int MaxRead = 1 << 20;

    public static PluginHeader? Read(string path, uint lightFlag)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var head = new byte[RecordHeader];
            if (fs.ReadAtLeast(head, RecordHeader, throwOnEndOfStream: false) < RecordHeader) return null;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(4));
            if (size > MaxRead) return null;
            var all = new byte[RecordHeader + (int)size];
            head.CopyTo(all, 0);
            if (fs.ReadAtLeast(all.AsSpan(RecordHeader), (int)size, throwOnEndOfStream: false) < size) return null;
            return Parse(all, lightFlag);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static PluginHeader? Parse(ReadOnlySpan<byte> b, uint lightFlag)
    {
        if (b.Length < RecordHeader || !b[..4].SequenceEqual("TES4"u8)) return null;
        var size = BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(b[8..]);
        if (size > MaxRead || RecordHeader + (long)size > b.Length) return null;
        var data = b.Slice(RecordHeader, (int)size);
        var masters = new List<string>();
        var p = 0;
        while (p < data.Length)
        {
            if (p + 6 > data.Length) return null;
            var type = data.Slice(p, 4);
            var len = BinaryPrimitives.ReadUInt16LittleEndian(data[(p + 4)..]);
            p += 6;
            if (p + len > data.Length) return null;
            if (type.SequenceEqual("MAST"u8))
            {
                var s = data.Slice(p, len);
                var z = s.IndexOf((byte)0);
                masters.Add(Encoding.Latin1.GetString(z >= 0 ? s[..z] : s));
            }
            p += len;
        }
        return new PluginHeader((flags & 0x1) != 0, (flags & lightFlag) != 0, masters);
    }
}
