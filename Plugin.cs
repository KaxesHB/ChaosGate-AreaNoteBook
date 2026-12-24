using System.Numerics;
using System.Text.Json;
using ChaosGate;

namespace ChaosGateAreaNotebook;

public sealed class Plugin : IChaosPlugin
{
    private const uint KeyDown           = 0x100;
    private const ulong SettingsKey      = 0x76; // F7
    private const long RepeatFlag        = 1L << 30; // set while a key is held down
    private const double SaveDelay       = 1.0;
    private const double NoSave          = -1;
    private const float SettingsX        = 60;
    private const float SettingsY        = 60;
    private const float TitleButtons     = 4; // room around the title, in button widths
    private const string SettingsTitle   = "Chaos Gate Area Notebook Settings";

    private readonly GateOverlay overlay = new();
    private PluginContext context        = null!;
    private GateReader gate              = null!;
    private SavedPanel saved             = null!;
    private AreaBook book                = new();
    private bool settingsOpen;
    private volatile bool toggleSettings;
    private double saveAt                = NoSave;

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        this.context = context;
        BackUpConfig();
        book = context.LoadConfig<AreaBook>() ?? new AreaBook();
        book.Clean();
        gate  = new GateReader(context);
        saved = new SavedPanel(book, MarkDirty);

        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
    }

    public void Dispose()
    {
        context.WindowMessage -= OnWindowMessage;
        context.Update -= OnUpdate;
        gate.Dispose();

        if (saveAt >= 0)
        {
            SaveNow();
        }
    }

    public void Draw()
    {
        if (settingsOpen)
        {
            // The window fits its contents, which are narrower than the title.
            float width = Ui.CalcTextSize(SettingsTitle).X + Ui.FrameHeight * TitleButtons;
            Ui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(float.MaxValue, float.MaxValue));
            Ui.SetNextWindowPos(new Vector2(SettingsX, SettingsY), Cond.FirstUseEver);

            if (Ui.Begin($"{SettingsTitle}###chaos-gate-area-notebook-settings", ref settingsOpen, WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse))
            {
                DrawSettings();
            }

            Ui.End();
        }

        GateView? view = gate.View;

        if (!book.Overlay || view == null)
        {
            return;
        }

        if (!overlay.Place(context.Game.Crt))
        {
            return;
        }

        overlay.DrawNote(Note(view));

        if (saved.Target != null)
        {
            overlay.DrawGuide(view, saved.Target);
        }

        if (overlay.BeginSide("###chaos-gate-area-notebook-saved"))
        {
            saved.Draw(view);
            overlay.EndSide();
        }
    }

    public void DrawSettings()
    {
        bool enabled = book.Overlay;

        if (Ui.Checkbox("Enable", ref enabled))
        {
            book.Overlay = enabled;
            MarkDirty();
        }

        if (book.Overlay && gate.Status != "Ready")
        {
            Ui.Separator();
            Ui.TextDisabled(gate.Status);
        }
    }

    private string Note(GateView view)
    {
        Area? area = saved.Find(view);

        if (area == null)
        {
            return "";
        }

        return area.NoteLine(Area.NoteLength);
    }

    private void OnWindowMessage(WindowMessage message)
    {
        if (message.Msg != KeyDown || message.WParam != SettingsKey)
        {
            return;
        }

        bool repeat = (message.LParam & RepeatFlag) != 0;

        if (repeat
            || context.Game.TextInputOpen
            || context.Game.OverlayMenuOpen)
        {
            return;
        }

        toggleSettings = true;
    }

    private void OnUpdate()
    {
        if (toggleSettings)
        {
            toggleSettings = false;
            settingsOpen   = !settingsOpen;
        }

        gate.Update();
        Area? shown = null;

        if (gate.View != null)
        {
            shown = saved.Find(gate.View);
        }

        saved.Follow(shown);

        if (saveAt >= 0 && context.Game.Time >= saveAt)
        {
            SaveNow();
        }
    }

    private void MarkDirty()
    {
        saveAt = context.Game.Time + SaveDelay;
    }

    private void SaveNow()
    {
        saveAt = NoSave;

        try
        {
            context.SaveConfig(book);
        }
        catch (Exception ex)
        {
            context.Log.Error(ex, "Could not save the areas");
            context.Notify("Chaos Gate Area Notebook", "Could not save your areas. See the ChaosGate log.", NotifyKind.Error);
        }
    }

    // LoadConfig returns an empty book for a damaged file, and the next save would overwrite it.
    private void BackUpConfig()
    {
        string path = Path.Combine(context.ConfigDirectory, "config.json");

        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            string name = "config.backup.json";

            try
            {
                JsonSerializer.Deserialize<AreaBook>(File.ReadAllText(path));
            }
            catch (JsonException)
            {
                name = $"config.damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json";
            }

            File.Copy(path, Path.Combine(context.ConfigDirectory, name), true);
        }
        catch (Exception ex)
        {
            context.Log.Error(ex, "Could not back up the areas");
        }
    }
}
