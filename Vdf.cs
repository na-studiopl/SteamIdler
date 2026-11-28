using System.Runtime.InteropServices;
using System.Text;

namespace SteamIdler;

sealed class VdfNode : Dictionary<string, object>
{
    public VdfNode() : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    public VdfNode? Node(params string[] path)
    {
        var node = this;
        foreach (var key in path)
        {
            if (!node.TryGetValue(key, out var value) || value is not VdfNode child)
            {
                return null;
            }

            node = child;
        }

        return node;
    }

    public string? Text(string key) => TryGetValue(key, out var value) ? value as string : null;
}

// Steam's text KeyValues format. Strings in the files read here are always quoted.
static class Vdf
{
    private readonly record struct Token(string Text, bool IsBrace);

    public static VdfNode Load(string path)
    {
        // Steam may be writing the file while we read it.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var position = 0;
        return ParseNode(reader.ReadToEnd(), ref position);
    }

    private static VdfNode ParseNode(string text, ref int position)
    {
        var node = new VdfNode();
        while (NextToken(text, ref position) is { } key && key != new Token("}", true))
        {
            if (NextToken(text, ref position) is not { } value)
            {
                break;
            }

            node[key.Text] = value.IsBrace ? ParseNode(text, ref position) : (object)value.Text;
        }

        return node;
    }

    private static Token? NextToken(string text, ref int i)
    {
        while (i < text.Length)
        {
            var c = text[i];
            if (c is '{' or '}')
            {
                i++;
                return new Token(c.ToString(), true);
            }

            if (c == '"')
            {
                return new Token(ReadQuoted(text, ref i), false);
            }

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                var newline = text.IndexOf('\n', i);
                i = newline < 0 ? text.Length : newline;
            }
            else
            {
                i++;
            }
        }

        return null;
    }

    private static string ReadQuoted(string text, ref int i)
    {
        var result = new StringBuilder();
        for (i++; i < text.Length && text[i] != '"'; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i++;
            }

            result.Append(text[i]);
        }

        i++;
        return result.ToString();
    }
}

// appcache\appinfo.vdf: Steam's binary cache of app names and types.
static class AppInfo
{
    private const uint SupportedMagic = 0x07564429;
    private const int EntryHeaderBytes = 60;

    public static IEnumerable<(uint AppId, string Name, string Type)> Read(string path, Func<uint, bool> include)
    {
        using var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        var stream = reader.BaseStream;

        var magic = reader.ReadUInt32();
        if (magic != SupportedMagic)
        {
            throw new SteamException(Loc.T("errAppInfoVersion", $"0x{magic:X8}"));
        }

        reader.ReadUInt32(); // universe
        var keyTableOffset = reader.ReadInt64();
        var firstEntry = stream.Position;

        stream.Position = keyTableOffset;
        var keys = new string[reader.ReadUInt32()];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = ReadString(reader);
        }

        stream.Position = firstEntry;
        for (var appId = reader.ReadUInt32(); appId != 0; appId = reader.ReadUInt32())
        {
            var size = reader.ReadUInt32();
            var nextEntry = stream.Position + size;
            if (include(appId))
            {
                stream.Position += EntryHeaderBytes;
                var common = ReadNode(reader, keys).Node("appinfo", "common");
                if (common?.Text("name") is { } name)
                {
                    yield return (appId, name, common.Text("type")?.ToLowerInvariant() ?? "");
                }
            }

            stream.Position = nextEntry;
        }
    }

    // Only maps and strings are kept; numbers are skipped because nothing here needs them.
    private static VdfNode ReadNode(BinaryReader reader, string[] keys)
    {
        var node = new VdfNode();
        for (var type = reader.ReadByte(); type != 0x08; type = reader.ReadByte())
        {
            var key = keys[reader.ReadInt32()];
            switch (type)
            {
                case 0x00:
                    node[key] = ReadNode(reader, keys);
                    break;
                case 0x01:
                    node[key] = ReadString(reader);
                    break;
                case 0x02 or 0x03 or 0x04 or 0x06:
                    reader.ReadInt32();
                    break;
                case 0x07 or 0x0A:
                    reader.ReadInt64();
                    break;
                default:
                    throw new SteamException(Loc.T("errAppInfoType", type));
            }
        }

        return node;
    }

    private static string ReadString(BinaryReader reader)
    {
        var bytes = new List<byte>();
        for (var b = reader.ReadByte(); b != 0; b = reader.ReadByte())
        {
            bytes.Add(b);
        }

        return Encoding.UTF8.GetString(CollectionsMarshal.AsSpan(bytes));
    }
}
