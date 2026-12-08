using System.Text;

namespace ModManager.Core.Plugins;

/// <summary>
/// A <c>Plugins.txt</c> in the asterisk format Skyrim SE, Fallout 4 and Starfield use: a line is a plugin,
/// a leading <c>*</c> means it loads, <c>#</c> starts a comment. Every line keeps its own bytes and its own
/// line ending, so a file 626 didn't change serializes back identically, whatever other tools wrote in it.
///
/// <para>Latin-1 on both sides: one byte per char, so a byte that isn't valid UTF-8 (a Windows-1252 note
/// from another tool) round-trips exactly. 626 refuses to WRITE a name outside printable ASCII
/// (<see cref="IsSafeName"/>), so it never has to guess the encoding of a name it adds.</para>
/// </summary>
public sealed class PluginsTxt
{
    private sealed class Line
    {
        public required string Text;
        public required string End;
        public bool IsPlugin => Text.Length > 0 && !Text.TrimStart().StartsWith('#') && Text.Trim().Length > 0;
        public bool Active => IsPlugin && Text.StartsWith('*');
        public string Name => Text.TrimStart('*').Trim();
    }

    private readonly bool _bom;
    private readonly List<Line> _lines;
    private readonly string _newline;

    private PluginsTxt(bool bom, List<Line> lines, string newline) { _bom = bom; _lines = lines; _newline = newline; }

    public static PluginsTxt Parse(byte[] bytes)
    {
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var text = Encoding.Latin1.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        var lines = new List<Line>();
        var i = 0;
        while (i < text.Length)
        {
            var nl = text.IndexOf('\n', i);
            if (nl < 0) { lines.Add(new Line { Text = text[i..], End = "" }); break; }
            var crlf = nl > i && text[nl - 1] == '\r';
            lines.Add(new Line { Text = text[i..(crlf ? nl - 1 : nl)], End = crlf ? "\r\n" : "\n" });
            i = nl + 1;
        }
        var crlfCount = lines.Count(l => l.End == "\r\n");
        var lfCount = lines.Count(l => l.End == "\n");
        return new PluginsTxt(bom, lines, crlfCount > lfCount ? "\r\n" : "\n");
    }

    public byte[] Serialize()
    {
        var body = Encoding.Latin1.GetBytes(string.Concat(_lines.Select(l => l.Text + l.End)));
        return _bom ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(body).ToArray() : body;
    }

    public IReadOnlyList<string> ActiveInOrder => _lines.Where(l => l.Active).Select(l => l.Name).ToList();

    public bool IsListed(string name) => IndexOf(name) >= 0;

    public bool IsActive(string name) => IndexOf(name) is var i && i >= 0 && _lines[i].Active;

    /// <summary>The nearest plugin line above <paramref name="name"/>'s, active or not. Null when it is the
    /// first plugin or isn't listed.</summary>
    public string? AnchorFor(string name)
    {
        var i = IndexOf(name);
        for (var j = i - 1; j >= 0; j--) if (_lines[j].IsPlugin) return _lines[j].Name;
        return null;
    }

    /// <summary>Make <paramref name="name"/> load. With an anchor that is listed, the line ends up directly
    /// below it; an anchor that is gone, or none, keeps an existing line where it is and appends a new one.
    /// Never leaves two lines for one plugin.</summary>
    public void Activate(string name, string? below)
    {
        var existing = IndexOf(name);
        var anchor = below is null ? -1 : IndexOf(below);
        if (existing >= 0 && anchor < 0)
        {
            _lines[existing].Text = "*" + _lines[existing].Name;
            return;
        }
        if (existing >= 0)
        {
            _lines.RemoveAt(existing);
            if (existing < anchor) anchor--;
        }
        var line = new Line { Text = "*" + name, End = _newline };
        if (anchor >= 0)
        {
            if (_lines[anchor].End.Length == 0) _lines[anchor].End = _newline;
            _lines.Insert(anchor + 1, line);
        }
        else Append(line);
    }

    /// <summary>Remove <paramref name="name"/>'s line. The file is about to leave <c>Data</c>, and the game
    /// drops lines for missing files on its next launch anyway.</summary>
    public void Deactivate(string name)
    {
        var i = IndexOf(name);
        if (i >= 0) _lines.RemoveAt(i);
    }

    /// <summary>Put the active plugins in <paramref name="orderedActive"/>'s order. A listed plugin that is
    /// inactive or absent is activated first. Inactive lines, comments and active plugins not in the list
    /// stay exactly where they are: only the slots the listed plugins occupy are refilled.</summary>
    public void Reorder(IReadOnlyList<string> orderedActive)
    {
        string? previous = null;
        foreach (var name in orderedActive)
        {
            if (!IsActive(name)) Activate(name, previous);
            previous = name;
        }
        var wanted = new HashSet<string>(orderedActive, StringComparer.OrdinalIgnoreCase);
        // One slot per name: two active lines that differ only in case are the same plugin to the game, and the
        // second one stays where it is rather than claiming a slot the order has no name for.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var slots = _lines.Select((l, i) => (l, i)).Where(x => x.l.Active && wanted.Contains(x.l.Name) && seen.Add(x.l.Name)).Select(x => x.i).ToList();
        var names = orderedActive.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        for (var k = 0; k < slots.Count; k++) _lines[slots[k]].Text = "*" + names[k];
    }

    public static bool IsSafeName(string name)
        => name.Length > 0
           && name.All(ch => ch >= 0x20 && ch <= 0x7E)
           && name[0] is not '*' and not '#'
           && LoadOrderSupport.IsPluginFile(name);

    public static string UnsafeNameMessage(string name)
        => $"626 can't list \"{name}\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.";

    private int IndexOf(string name)
        => _lines.FindIndex(l => l.IsPlugin && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

    private void Append(Line line)
    {
        if (_lines.Count > 0 && _lines[^1].End.Length == 0) _lines[^1].End = _newline;
        _lines.Add(line);
    }
}
