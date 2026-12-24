using System.Text;
using ChaosGate;

namespace ChaosGateAreaNotebook;

public sealed class GateView
{
    public string Server    { get; init; } = "";
    public string[] Words   { get; init; } = { "", "", "" };
    public bool Complete    { get; init; }
    public int Choosing     { get; init; } = GateLayout.None;
    public string[] Choices { get; init; } = Array.Empty<string>();
    public int Scroll       { get; init; }
}

// The values that decide what the screen shows.
public sealed class GateState
{
    public byte Step;
    public ushort Server;
    public ulong Scroll;
    public ulong[] Cursors = new ulong[GateLayout.Parts];
    public uint[] Words    = new uint[GateLayout.Parts];

    public bool Same(GateState other)
    {
        if (Step != other.Step
            || Server != other.Server
            || Scroll != other.Scroll
            || !Cursors.SequenceEqual(other.Cursors))
        {
            return false;
        }

        return Words.SequenceEqual(other.Words);
    }
}

// Reads the Chaos Gate screen. Never writes to the game.
public sealed class GateReader : IDisposable
{
    private const double ClosedAfter           = 0.25;
    private const double RetryDelay            = 1.0;
    private const int MaxTries                 = 10;
    private const int LastSlot                 = 3;

    private readonly PluginContext context;
    private readonly List<GateRecord> records  = new();
    private readonly string[] names            = new string[GateLayout.MaxWords];
    private readonly List<uint>?[] serverWords = new List<uint>?[GateLayout.Servers * GateLayout.Parts];
    private RootWatch? watch;
    private nint draw;
    private nint wordTable;
    private nint serverTable;
    private nint state;
    private ulong lastHits;
    private double seenAt                      = double.MinValue;
    private double retryAt;
    private int tries;
    private bool stopped;
    private GateState? last;

    public string Status  { get; private set; } = "Starting";
    public GateView? View { get; private set; }

    public GateReader(PluginContext context)
    {
        this.context = context;
    }

    public void Dispose()
    {
        watch?.Dispose();
        watch = null;
    }

    public void Update()
    {
        double now = context.Game.Time;

        if (watch == null)
        {
            View = null;

            if (!stopped && now >= retryAt)
            {
                retryAt = now + RetryDelay;
                Start();
            }

            return;
        }

        if (!watch.Latest(out RootArgs args, out ulong hits))
        {
            watch.Dispose();
            watch = null;
            View  = null;

            return;
        }

        if (hits != lastHits)
        {
            lastHits = hits;
            seenAt   = now;
            // The first argument of the draw function is the address of the screen's data.
            state    = (nint)args.Arg1;
        }

        if (now - seenAt > ClosedAfter)
        {
            View = null;
            return;
        }

        if (View == null && !LoadRecords())
        {
            return;
        }

        Refresh();
    }

    private void Start()
    {
        GameMemory memory = context.Memory;

        if (!memory.Available || memory.RootCapture == RootCaptureMode.Pending)
        {
            return;
        }

        if (memory.RootCapture != RootCaptureMode.Breakpoints)
        {
            Stop("Not supported on this system");
            return;
        }

        if (!Locate(memory))
        {
            if (++tries >= MaxTries)
            {
                Stop("This game version is not recognised");
            }

            return;
        }

        for (int slot = LastSlot; slot >= 0; slot--)
        {
            watch = memory.ArmRoot(slot, draw, out RootArmFailure why);

            if (watch != null)
            {
                lastHits = 0;
                Status   = "Ready";
                context.Log.Info($"watching the Chaos Gate screen, slot {slot}");

                return;
            }

            if (why.IsPermanent())
            {
                Stop($"Could not watch the Chaos Gate ({why})");
                return;
            }
        }

        Status = "Waiting for another plugin to free a slot";
    }

    private void Stop(string reason)
    {
        stopped = true;
        Status  = reason;
        context.Log.Error($"Chaos Gate overlay off: {reason}");
    }

    private bool Locate(GameMemory memory)
    {
        // Find the game code that uses each thing we need, by its byte pattern.
        nint words   = memory.Resolve("gate-words", GateLayout.WordPattern);
        nint servers = memory.Resolve("gate-servers", GateLayout.ServerPattern);
        draw         = memory.Resolve("gate-draw", GateLayout.DrawPattern);

        if (draw == 0
            || words == 0
            || servers == 0)
        {
            return false;
        }

        // Read the offsets inside that code that lead to the word names and each server's word lists.
        if (!memory.Read(words + GateLayout.WordTableRelative, out int wordOffset)
            || !memory.Read(servers + GateLayout.ServerTableRelative, out int serverOffset))
        {
            return false;
        }

        // An offset counts from the end of its own 4 bytes.
        wordTable   = words + GateLayout.WordTableRelative + GateLayout.OffsetSize + wordOffset + GateLayout.WordTableAdjust;
        serverTable = servers + GateLayout.ServerTableRelative + GateLayout.OffsetSize + serverOffset;

        return true;
    }

    private void Refresh()
    {
        GateState? current = ReadState();

        if (current == null)
        {
            View = null;
            return;
        }

        if (View != null
            && last != null
            && current.Same(last))
        {
            return;
        }

        last = current;
        View = BuildView(current);
    }

    private GateState? ReadState()
    {
        GameMemory memory = context.Memory;
        var current       = new GateState();

        // How far the player is (0 to 2 = choosing Part A, B or C, 4 = all chosen), and which server they are on.
        if (!memory.Read(state + GateLayout.Step, out current.Step)
            || !memory.Read(state + GateLayout.Server, out current.Server))
        {
            return null;
        }

        for (int part = 0; part < GateLayout.Parts; part++)
        {
            // For each part: the highlighted row in the list, and the ID of the chosen word.
            if (!memory.Read(state + GateLayout.Cursors + part * GateLayout.CursorSize, out current.Cursors[part])
                || !memory.Read(state + GateLayout.SelectedWords + part * GateLayout.WordIdSize, out current.Words[part]))
            {
                return null;
            }
        }

        if (current.Step >= GateLayout.Parts)
        {
            return current;
        }

        // How far the current list is scrolled. There is no list once all three parts are chosen.
        if (!memory.Read(state + GateLayout.Scrolls + current.Step * GateLayout.ScrollSize, out current.Scroll))
        {
            return null;
        }

        return current;
    }

    private GateView BuildView(GateState current)
    {
        int server        = GateLayout.ServerIndex(current.Server);
        string serverName = "";

        if (server >= 0)
        {
            serverName = GateLayout.ServerNames[server];
        }

        int choosing  = GateLayout.None;
        int[] choices = Array.Empty<int>();

        if (current.Step < GateLayout.Parts)
        {
            choosing = current.Step;
            choices  = Choices(choosing, server);
        }

        var words = new[] { "", "", "" };

        for (int part = 0; part < GateLayout.Parts; part++)
        {
            int index = ChosenIndex(current, part, choices);

            if (index >= 0)
            {
                words[part] = Name(index);
            }
        }

        bool allChosen = current.Step == GateLayout.AllChosen;

        return new GateView
        {
            Server   = serverName,
            Words    = words,
            Complete = allChosen && words.All(w => w.Length > 0),
            Choosing = choosing,
            Choices  = choices.Select(Name).ToArray(),
            Scroll   = (int)Math.Min(current.Scroll, GateLayout.MaxWords)
        };
    }

    private int ChosenIndex(GateState current, int part, int[] choices)
    {
        if (current.Step == GateLayout.AllChosen || part < current.Step)
        {
            return Find(part, current.Words[part]);
        }

        if (part > current.Step)
        {
            return GateLayout.None;
        }

        ulong cursor = current.Cursors[part];

        if (cursor >= (ulong)choices.Length)
        {
            return GateLayout.None;
        }

        return choices[cursor];
    }

    private bool LoadRecords()
    {
        GameMemory memory = context.Memory;
        records.Clear();

        // The address of the game's word data.
        if (!memory.Read(state + GateLayout.KeywordData, out nint data))
        {
            return false;
        }

        if (data == 0)
        {
            return false;
        }

        // The address of the list of words inside it.
        if (!memory.Read(data + GateLayout.RecordList, out nint list))
        {
            return false;
        }

        if (list == 0)
        {
            return false;
        }

        // How many words are in that list.
        if (!memory.Read(data + GateLayout.RecordCount, out ulong count))
        {
            return false;
        }

        if (count == 0 || count > GateLayout.MaxWords)
        {
            return false;
        }

        var bytes = new byte[(int)count * GateLayout.RecordSize];

        // The whole list: each word's part and ID.
        if (memory.ReadBytes(list, bytes) != bytes.Length)
        {
            return false;
        }

        for (int i = 0; i < (int)count; i++)
        {
            records.Add(GateLayout.Parse(bytes.AsSpan(i * GateLayout.RecordSize, GateLayout.RecordSize)));
        }

        return true;
    }

    private byte[]? ReadLearned()
    {
        GameMemory memory = context.Memory;

        // Whether the game has filled in the learned words yet.
        if (!memory.Read(state + GateLayout.LearnedFlag, out byte flag))
        {
            return null;
        }

        if (flag != GateLayout.LearnedReady)
        {
            return null;
        }

        var learned = new byte[GateLayout.Servers * GateLayout.LearnedStride];

        // The words the player has learned: one bit per word ID, for each server.
        if (memory.ReadBytes(state + GateLayout.Learned, learned) != learned.Length)
        {
            return null;
        }

        return learned;
    }

    private bool IsAvailable(byte[] learned, int server, GateRecord record)
    {
        if (!GateLayout.IsLearned(learned, server, record.Id))
        {
            return false;
        }

        return ServerWords(server, record.Part).Contains(record.Id);
    }

    private List<uint> ServerWords(int server, int part)
    {
        int slot          = server * GateLayout.Parts + part;
        List<uint>? known = serverWords[slot];

        if (known != null)
        {
            return known;
        }

        var ids           = new List<uint>();
        serverWords[slot] = ids;

        GameMemory memory = context.Memory;
        nint entry        = serverTable + slot * GateLayout.EntrySize;

        // The word list for this server and part: its address, then how many IDs it has.
        if (!memory.Read(entry, out nint list)
            || !memory.Read(entry + GateLayout.EntryCount, out ulong count))
        {
            return ids;
        }

        if (count > GateLayout.MaxId)
        {
            return ids;
        }

        for (int i = 0; i < (int)count; i++)
        {
            // One word ID, 4 bytes each.
            if (memory.Read(list + i * GateLayout.WordIdSize, out uint id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    // Record indexes in the order the game lists them.
    private int[] Choices(int part, int server)
    {
        if (server < 0)
        {
            return Array.Empty<int>();
        }

        byte[]? learned = ReadLearned();

        if (learned == null)
        {
            return Array.Empty<int>();
        }

        return records
            .Where(r => r.Part == part && IsAvailable(learned, server, r))
            .Select(r => r.Id)
            .Distinct()
            .Order()
            .Select(id => Find(part, id))
            .ToArray();
    }

    private int Find(int part, uint id)
    {
        return records.FindIndex(r => r.Part == part && r.Id == id);
    }

    private string Name(int index)
    {
        if (names[index] != null)
        {
            return names[index];
        }

        GameMemory memory = context.Memory;
        nint entry        = wordTable + index * GateLayout.EntrySize;

        // The word's entry in the name table: the address of its text, then the length of that text.
        if (!memory.Read(entry, out nint text)
            || !memory.Read(entry + GateLayout.EntryCount, out ulong length))
        {
            return "";
        }

        // A real name is short, so any other length means this is not a name.
        if (length == 0 || length > GateLayout.MaxNameLength)
        {
            return "";
        }

        var bytes = new byte[(int)length];

        // The letters of the name itself, for example "Bursting".
        if (memory.ReadBytes(text, bytes) != bytes.Length)
        {
            return "";
        }

        names[index] = Encoding.UTF8.GetString(bytes);

        return names[index];
    }
}
