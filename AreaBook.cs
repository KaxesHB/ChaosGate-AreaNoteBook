using System.Text.Json.Serialization;

namespace ChaosGateAreaNotebook;

public sealed class Area
{
    // The longest note line that fits on the game screen.
    public const int NoteLength  = 56;
    public const string Ellipsis = "...";

    public string Server         { get; set; } = "";
    public string[] Words        { get; set; } = { "", "", "" };
    public bool Favourite        { get; set; }
    public List<string> Tags     { get; set; } = new();
    public List<string> NoteList { get; set; } = new();

    [JsonIgnore]
    public string Phrase => string.Join(" ", Words.Where(w => w.Length > 0));

    public bool SameWords(Area other)
    {
        if (!AreaBook.Same(Server, other.Server))
        {
            return false;
        }

        for (int i = 0; i < Words.Length; i++)
        {
            if (!AreaBook.Same(Words[i], other.Words[i]))
            {
                return false;
            }
        }

        return true;
    }

    public void ToggleTag(string tag)
    {
        if (!Tags.Remove(tag))
        {
            Tags.Add(tag);
        }
    }

    public bool AddNote(string note)
    {
        note = note.Trim();

        if (note.Length == 0)
        {
            return false;
        }

        NoteList.Add(note);

        return true;
    }

    // All the notes on one line, shortened to fit.
    public string NoteLine(int length)
    {
        if (NoteList.Count == 0)
        {
            return "";
        }

        string line = "Note: " + string.Join(" / ", NoteList);

        if (line.Length <= length)
        {
            return line;
        }

        return line.Substring(0, length - Ellipsis.Length) + Ellipsis;
    }
}

public sealed class AreaBook
{
    // Places in Filters. The tags come after these.
    private const int AllFilter              = 0;
    private const int FavouritesFilter       = 1;

    public static readonly string[] TagNames = { "Levelling", "Items", "Boss", "Quest" };
    public static readonly string[] Filters  = new[] { "All", "Favourites" }.Concat(TagNames).ToArray();

    public bool Overlay     { get; set; } = true;
    public List<Area> Areas { get; set; } = new();

    public static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    public bool Save(Area area)
    {
        if (area.Phrase.Length == 0)
        {
            return false;
        }

        if (Areas.Any(a => a.SameWords(area)))
        {
            return false;
        }

        Areas.Add(area);

        return true;
    }

    public List<Area> Search(string query, int filter)
    {
        string[] terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return Areas
            .Where(a => PassesFilter(a, filter) && HasTerms(a, terms))
            .OrderByDescending(a => a.Favourite)
            .ThenBy(a => a.Phrase, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.Server, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool PassesFilter(Area area, int filter)
    {
        if (filter <= AllFilter)
        {
            return true;
        }

        if (filter == FavouritesFilter)
        {
            return area.Favourite;
        }

        return area.Tags.Contains(Filters[filter]);
    }

    private static bool HasTerms(Area area, string[] terms)
    {
        string tags  = string.Join(" ", area.Tags);
        string notes = string.Join(" ", area.NoteList);
        string text  = $"{area.Phrase} {area.Server} {tags} {notes}";

        foreach (string term in terms)
        {
            if (!text.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public void Clean()
    {
        Areas ??= new List<Area>();
        Areas.RemoveAll(a => a == null);

        foreach (Area area in Areas)
        {
            CleanArea(area);
        }
    }

    private static void CleanArea(Area area)
    {
        area.Server ??= "";
        area.Words ??= Array.Empty<string>();
        area.Tags ??= new List<string>();
        area.NoteList ??= new List<string>();

        var words = new string[GateLayout.Parts];

        for (int i = 0; i < words.Length; i++)
        {
            words[i] = area.Words.ElementAtOrDefault(i) ?? "";
        }

        area.Words = words;
        area.Tags  = area.Tags.Where(t => TagNames.Contains(t)).Distinct().ToList();
        area.NoteList.RemoveAll(string.IsNullOrWhiteSpace);
    }
}
