using System.Buffers.Binary;

namespace ChaosGateAreaNotebook;

public sealed record GateRecord(int Part, uint Id);

// Found in client 0.1.825. The patterns include the offsets, so a changed layout fails to match.
public static class GateLayout
{
    public const string DrawPattern =
        "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC C8 05 00 00 48 8D AC 24 80 00 00 00 " +
        "44 0F 29 B5 30 05 00 00 44 0F 29 AD 20 05 00 00 44 0F 29 A5 10 05 00 00 44 0F 29 9D 00 05 00 00 " +
        "44 0F 29 95 F0 04 00 00 44 0F 29 8D E0 04 00 00 44 0F 29 85 D0 04 00 00 0F 29 BD C0 04 00 00 " +
        "0F 29 B5 B0 04 00 00 48 C7 85 A8 04 00 00 FE FF FF FF 4C 89 85 80 04 00 00 48 89 95 88 04 00 00 " +
        "48 8B 81 E8 49 00 00 48 85 C0 0F 84 ?? ?? ?? ?? F0 48 FF 00 0F 8E ?? ?? ?? ?? 48 8B 81 E8 49 00 00 " +
        "48 89 85 E8 03 00 00 0F B6 91 84 53 00 00 4C 8D 81 60 51 00 00 4C 8D 89 E4 4F 00 00 48 8D 81 64 51 00 00 " +
        "48 89 8D 90 04 00 00 48 81 C1 E8 4F 00 00 88 95 A7 04 00 00";

    public const string WordPattern =
        "4C 8B 85 90 04 00 00 41 0F B6 80 CC 37 00 00 48 83 F8 04 0F 94 C1 49 39 C5 0F 92 C2 08 CA " +
        "0F 84 ?? ?? ?? ?? 49 83 FD 03 0F 83 ?? ?? ?? ?? 47 8B B4 A8 64 37 00 00 48 8B 95 E8 03 00 00 " +
        "48 8B 82 28 06 00 00 48 89 F1 48 85 C0 74 96 48 8B 8A 20 06 00 00 48 C1 E0 04 4C 8D 04 80 " +
        "45 31 C9 48 8D 05 ?? ?? ?? ??";

    public const string ServerPattern           = "8B 12 4C 8D 0C 49 49 C1 E1 05 4C 8D 1D ?? ?? ?? ?? 4D 01 CB 48 C1 E0 04 4E 8B 14 18";

    public const int WordTableRelative          = 0x61;
    public const int WordTableAdjust            = -8;
    public const int ServerTableRelative        = 0x0D;

    // Bytes each value takes up in the game's memory.
    public const int OffsetSize                 = 4;
    public const int CursorSize                 = 8;
    public const int ScrollSize                 = 8;
    public const int WordIdSize                 = 4;

    // A table entry is an address, then how many items or letters are there.
    public const int EntrySize                  = 16;
    public const int EntryCount                 = 8;

    public const int KeywordData                = 0x49E8;
    public const int Cursors                    = 0x36C0;
    public const int Scrolls                    = 0x36D8;
    public const int SelectedWords              = 0x3764;
    public const int Step                       = 0x37CC;
    public const int Server                     = 0x51DA;
    public const int LearnedFlag                = 0x5210;
    public const int Learned                    = 0x5211;
    public const int LearnedStride              = 0x3C;

    public const int RecordList                 = 0x620;
    public const int RecordCount                = 0x628;
    public const int RecordSize                 = 0x50;
    public const int RecordPart                 = 0x18;
    public const int RecordId                   = 0x20;

    public const int Parts                      = 3;
    public const int Servers                    = 5;
    public const int MaxWords                   = 0x16A;
    public const int MaxId                      = 0x1E0;
    public const int AllChosen                  = 4;

    public const int MaxNameLength              = 64;
    public const int OmegaServer                = 6;
    public const int LearnedReady               = 1;
    public const int BitsPerByte                = 8;
    public const int None                       = -1;

    public static readonly string[] ServerNames = { "Delta", "Theta", "Lambda", "Sigma", "Omega" };

    public static int ServerIndex(int server)
    {
        if (server == OmegaServer)
        {
            return Servers - 1;
        }

        if (server < 1 || server > Servers)
        {
            return None;
        }

        return server - 1;
    }

    public static GateRecord Parse(ReadOnlySpan<byte> record)
    {
        // Which part the word belongs to, then its ID.
        ulong part = BinaryPrimitives.ReadUInt64LittleEndian(record[RecordPart..]);
        uint id    = BinaryPrimitives.ReadUInt32LittleEndian(record[RecordId..]);

        return new GateRecord(part < Parts ? (int)part : None, id);
    }

    public static bool IsLearned(ReadOnlySpan<byte> learned, int server, uint id)
    {
        if (id >= MaxId)
        {
            return false;
        }

        // Each word is one bit, so find its byte and then its place in that byte.
        byte bits = learned[server * LearnedStride + (int)(id / BitsPerByte)];
        int place = (int)(id % BitsPerByte);

        return (bits >> place & 1) != 0;
    }
}
