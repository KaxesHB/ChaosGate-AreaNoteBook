using ChaosGate;

namespace ChaosGateAreaNotebook;

// The saved areas list and one area's notes, beside the Chaos Gate.
public sealed class SavedPanel
{
    private const int MaxNote     = 400;
    private const int NotesInList = 1;
    private const int TagColumns  = 2;
    private const int None        = -1;
    private const float FullWidth = -1;

    private readonly AreaBook book;
    private readonly Action changed;
    private Area? open;
    private Area? onScreen;
    private Area? deleted;
    private int editing           = None;
    private int filter;
    private string search         = "";
    private string newNote        = "";

    public Area? Target { get; private set; }

    public SavedPanel(AreaBook book, Action changed)
    {
        this.book    = book;
        this.changed = changed;
    }

    public Area? Find(GateView view)
    {
        if (!view.Complete)
        {
            return null;
        }

        var shown = new Area { Server = view.Server, Words = view.Words };

        return book.Areas.Find(a => a.SameWords(shown));
    }

    // Opens the area on screen once, so Back still works while it is there.
    public void Follow(Area? shown)
    {
        if (shown == onScreen)
        {
            return;
        }

        onScreen = shown;

        if (shown != null)
        {
            Open(shown);

            if (Target == shown)
            {
                Target = null;
            }
        }
    }

    public void Draw(GateView view)
    {
        if (open != null)
        {
            DrawArea(open);
        }
        else
        {
            DrawList(view);
        }
    }

    private void Open(Area? area)
    {
        open    = area;
        editing = None;
        newNote = "";
    }

    private void DrawList(GateView view)
    {
        Ui.Text($"SAVED AREAS ({book.Areas.Count})");
        Ui.Separator();

        if (view.Complete && onScreen == null)
        {
            if (Ui.Button("Save this area"))
            {
                var area = new Area { Server = view.Server, Words = (string[])view.Words.Clone() };

                if (book.Save(area))
                {
                    deleted = null;
                    changed();
                }
            }
        }

        if (deleted != null)
        {
            if (Ui.Button("Undo delete"))
            {
                book.Save(deleted);
                deleted = null;
                changed();
            }
        }

        if (book.Areas.Count == 0)
        {
            Ui.TextWrapped("Choose three words, then save them here.");
            return;
        }

        Ui.SetNextItemWidth(FullWidth);
        Ui.InputTextWithHint("##search", "Search words and notes", ref search);
        Ui.SetNextItemWidth(FullWidth);
        Ui.Combo("##filter", ref filter, AreaBook.Filters);

        List<Area> found = book.Search(search, filter);

        if (found.Count == 0)
        {
            Ui.TextDisabled("Nothing matches.");
        }

        if (Ui.BeginChild("areas"))
        {
            for (int i = 0; i < found.Count; i++)
            {
                DrawEntry(found[i], i);
            }
        }

        Ui.EndChild();
    }

    private void DrawEntry(Area area, int index)
    {
        float width = Ui.ContentRegionAvail.X;
        string name = area.Favourite ? $"* {area.Phrase}" : area.Phrase;

        if (Ui.Selectable($"{Fit(name, width)}##{index}", false))
        {
            Open(area);
            Target = area == onScreen ? null : area;
        }

        if (Ui.IsItemHovered())
        {
            Ui.SetTooltip(string.Join("\n", new[] { area.Phrase }.Concat(area.NoteList)));
        }

        var details = new List<string> { area.Server };
        details.AddRange(area.Tags);
        details.AddRange(area.NoteList.Take(NotesInList));
        Ui.TextDisabled(Fit(string.Join(" - ", details.Where(d => d.Length > 0)), width));
    }

    private void DrawArea(Area area)
    {
        if (Ui.Button("< All areas"))
        {
            Open(null);
            Target = null;

            return;
        }

        Ui.TextWrapped(area.Phrase);
        Ui.TextDisabled(area.Server);

        bool favourite = area.Favourite;

        if (Ui.Checkbox("Favourite", ref favourite))
        {
            area.Favourite = favourite;
            changed();
        }

        DrawTags(area);

        Ui.SeparatorText("Notes");
        DrawNotes(area);
        Ui.Separator();

        if (Ui.Button("Delete area"))
        {
            Delete(area);
        }
    }

    private void DrawTags(Area area)
    {
        for (int i = 0; i < AreaBook.TagNames.Length; i++)
        {
            string tag = AreaBook.TagNames[i];
            bool on    = area.Tags.Contains(tag);

            if (i % TagColumns != 0)
            {
                Ui.SameLine(Ui.WindowSize.X / TagColumns);
            }

            if (Ui.Checkbox(tag, ref on))
            {
                area.ToggleTag(tag);
                changed();
            }
        }
    }

    private void Delete(Area area)
    {
        book.Areas.Remove(area);
        deleted = area;

        if (onScreen == area)
        {
            onScreen = null;
        }

        if (Target == area)
        {
            Target = null;
        }

        Open(null);
        changed();
    }

    private void DrawNotes(Area area)
    {
        int remove = None;

        for (int i = 0; i < area.NoteList.Count; i++)
        {
            Ui.PushId($"note{i}");

            if (i != editing)
            {
                DrawNote(area, i);
            }
            else if (EditNote(area, i))
            {
                remove = i;
            }

            Ui.PopId();
        }

        if (remove >= 0)
        {
            area.NoteList.RemoveAt(remove);
            changed();
        }

        DrawNewNote(area);
    }

    private void DrawNote(Area area, int index)
    {
        Ui.TextWrapped($"- {area.NoteList[index]}");

        if (Ui.IsItemHovered())
        {
            Ui.SetTooltip("Click to edit");
        }

        if (Ui.IsItemClicked())
        {
            editing = index;
        }
    }

    // True when the note should be removed: it was deleted, or left empty.
    private bool EditNote(Area area, int index)
    {
        string note = area.NoteList[index];
        Ui.SetNextItemWidth(FullWidth);

        if (Ui.InputText("##edit", ref note, MaxNote))
        {
            area.NoteList[index] = note;
            changed();
        }

        bool done = Ui.SmallButton("Done");
        Ui.SameLine();
        bool delete = Ui.SmallButton("Delete note");

        if (done || delete)
        {
            editing = None;
        }

        return delete || (done && string.IsNullOrWhiteSpace(note));
    }

    private void DrawNewNote(Area area)
    {
        Ui.SetNextItemWidth(FullWidth);
        Ui.InputTextWithHint("##new", "Write a note", ref newNote, MaxNote);
        Ui.BeginDisabled(string.IsNullOrWhiteSpace(newNote));

        if (Ui.Button("Add note") && area.AddNote(newNote))
        {
            newNote = "";
            changed();
        }

        Ui.EndDisabled();
    }

    private static string Fit(string text, float width)
    {
        if (Ui.CalcTextSize(text).X <= width)
        {
            return text;
        }

        int length = text.Length;

        while (length > 1 && Ui.CalcTextSize(text[..length] + Area.Ellipsis).X > width)
        {
            length--;
        }

        return text[..length] + Area.Ellipsis;
    }
}
