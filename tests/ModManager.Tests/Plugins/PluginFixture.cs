using System.Text;

namespace ModManager.Tests.Plugins;

/// <summary>Builds a minimal real plugin: a TES4 record with HEDR, CNAM and one MAST+DATA pair per master.
/// The same layout the 2026-12-08 probe launched Skyrim SE with. Plugins are built, never checked in.</summary>
internal static class PluginFixture
{
    public const uint Master = 0x1;
    public const uint Light = 0x200;

    public static byte[] Build(uint flags = 0, params string[] masters)
    {
        using var data = new MemoryStream();
        using (var w = new BinaryWriter(data, Encoding.ASCII, leaveOpen: true))
        {
            void Sub(string type, byte[] payload)
            {
                w.Write(Encoding.ASCII.GetBytes(type));
                w.Write((ushort)payload.Length);
                w.Write(payload);
            }
            var hedr = new byte[12];
            BitConverter.GetBytes(1.71f).CopyTo(hedr, 0);
            BitConverter.GetBytes(0x800u).CopyTo(hedr, 8);
            Sub("HEDR", hedr);
            Sub("CNAM", Encoding.ASCII.GetBytes("626 probe\0"));
            foreach (var m in masters)
            {
                Sub("MAST", Encoding.ASCII.GetBytes(m + "\0"));
                Sub("DATA", new byte[8]);
            }
        }
        var body = data.ToArray();
        using var rec = new MemoryStream();
        using (var r = new BinaryWriter(rec, Encoding.ASCII, leaveOpen: true))
        {
            r.Write(Encoding.ASCII.GetBytes("TES4"));
            r.Write((uint)body.Length);
            r.Write(flags);
            r.Write(0u);
            r.Write(0u);
            r.Write((ushort)44);
            r.Write((ushort)0);
            r.Write(body);
        }
        return rec.ToArray();
    }

    public static void Write(string path, uint flags = 0, params string[] masters)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Build(flags, masters));
    }
}
