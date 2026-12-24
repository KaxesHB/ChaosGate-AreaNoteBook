using System.Numerics;
using ChaosGate;

namespace ChaosGateAreaNotebook;

// Draws over the game's Chaos Gate screen, in the game's own 512 x 448 layout.
public sealed class GateOverlay
{
    // Size of the game's layout. Everything below is in its units unless it says pixels.
    private const float Width               = 512;
    private const float Height              = 448;
    private const float AspectX             = 4;
    private const float AspectY             = 3;

    // Note under the chosen words
    private const float NoteX               = 72;
    private const float NoteY               = 102;
    private const float NoteWidth           = 393;
    private const float NoteHeight          = 13;

    // Box around the word to choose, in the game's WORD list
    private const int VisibleWords          = 8;
    private const float ListLeft            = 48;
    private const float ListRight           = 168;
    private const float ListFirstRow        = 160;
    private const float ListRowStep         = 20;
    private const float BoxAbove            = 1;
    private const float BoxBelow            = 18;
    private const float BoxMinPixels        = 2;

    // Message saying which word to choose
    private const float GuideX              = 205;
    private const float GuideY              = 361;
    private const float GuideWidth          = 260;
    private const float GuideHeight         = 12;

    // Saved areas window
    private const float SideX               = 476;
    private const float SideY               = 147;
    private const float SideWidth           = 114;
    private const float SideMinWidth        = 70;
    private const float SideHeight          = 203;
    private const float SideTextHeight      = 9;
    private const float SideTextMinPixels   = 13;
    private const float SideMarginPixels    = 8;
    private const int SideColors            = 6;

    // Without room at the side, a button above STATUS opens the window over the gems.
    private const float CoverX              = 354;
    private const float ButtonY             = 121;

    private const WindowFlags SideFlags     = WindowFlags.NoTitleBar | WindowFlags.NoResize | WindowFlags.NoMove | WindowFlags.NoCollapse
        | WindowFlags.NoSavedSettings | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav;

    private const float ShadowMinPixels     = 1;
    private const float ShadowDivisor       = 14;

    private static readonly Vector4 White   = new(1, 1, 1, 1);
    private static readonly Vector4 Shadow  = new(0, 0, 0, 0.9f);
    private static readonly Vector4 Gold    = new(1f, 0.82f, 0.3f, 1f);
    private static readonly Vector4 Panel   = new(0.03f, 0.17f, 0.27f, 1f);
    private static readonly Vector4 Stripe  = new(0.06f, 0.25f, 0.37f, 1f);
    private static readonly Vector4 Control = new(0.08f, 0.38f, 0.5f, 1f);
    private static readonly Vector4 Hover   = new(0.1f, 0.52f, 0.65f, 1f);

    private Vector2 origin;
    private Vector2 scale;
    private float right;
    private bool sideOpen;

    public bool Place(CrtFilter screen)
    {
        if (!screen.Available || screen.PictureSize.Y < 1)
        {
            return false;
        }

        float y = screen.PictureSize.Y / Height;
        float x = screen.PictureSize.Y * AspectX / AspectY / Width;
        scale   = new Vector2(x, y);
        origin  = new Vector2(screen.PicturePos.X + (screen.PictureSize.X - Width * x) / 2, screen.PicturePos.Y);
        right   = Ui.DisplaySize.X;

        return true;
    }

    public void DrawNote(string note)
    {
        if (note.Length > 0)
        {
            Text(NoteX, NoteY, note, NoteHeight, White, NoteWidth);
        }
    }

    public void DrawGuide(GateView view, Area target)
    {
        if (IsOtherServer(view, target))
        {
            Text(GuideX, GuideY, $"{target.Phrase} is on the {target.Server} server", GuideHeight, Gold, GuideWidth);
            return;
        }

        if (view.Choosing < 0)
        {
            return;
        }

        string word = target.Words[view.Choosing];
        int index   = Array.FindIndex(view.Choices, w => AreaBook.Same(w, word));
        int row     = index - view.Scroll;

        if (index < 0)
        {
            Text(GuideX, GuideY, $"{word} is not in this list", GuideHeight, Gold, GuideWidth);
        }
        else if (row >= 0 && row < VisibleWords)
        {
            float y = ListFirstRow + row * ListRowStep;
            Draw.Rect(At(ListLeft, y - BoxAbove), At(ListRight, y + BoxBelow), Gold, 0, MathF.Max(BoxMinPixels, scale.Y));
            Text(GuideX, GuideY, $"Choose {word}", GuideHeight, Gold, GuideWidth);
        }
        else
        {
            string direction = row < 0 ? "up" : "down";
            Text(GuideX, GuideY, $"Scroll {direction} to {word}", GuideHeight, Gold, GuideWidth);
        }
    }

    private static bool IsOtherServer(GateView view, Area target)
    {
        if (target.Server.Length == 0
            || view.Server.Length == 0)
        {
            return false;
        }

        return !AreaBook.Same(target.Server, view.Server);
    }

    // False while the saved areas are hidden, which only happens without room at the side.
    public bool BeginSide(string id)
    {
        Vector2 position = At(SideX, SideY);
        float width      = MathF.Min(SideWidth * scale.X, right - position.X - SideMarginPixels);

        if (width < SideMinWidth * scale.X)
        {
            DrawSideButton(id);

            if (!sideOpen)
            {
                return false;
            }

            position = At(CoverX, SideY);
            width    = SideWidth * scale.X;
        }

        Ui.SetNextWindowSize(new Vector2(width, SideHeight * scale.Y), Cond.Always);
        BeginWindow(id, position, SideFlags);

        return true;
    }

    public void EndSide()
    {
        Ui.PopFont();
        Ui.End();
        Ui.PopStyleColor(SideColors);
    }

    private void DrawSideButton(string id)
    {
        BeginWindow($"{id}-button", At(CoverX, ButtonY), SideFlags | WindowFlags.AlwaysAutoResize);

        if (Ui.Button(sideOpen ? "Hide areas" : "Saved areas"))
        {
            sideOpen = !sideOpen;
        }

        EndSide();
    }

    private void BeginWindow(string id, Vector2 position, WindowFlags flags)
    {
        Ui.SetNextWindowPos(position, Cond.Always);
        Ui.PushStyleColor(StyleColor.WindowBg, Panel);
        Ui.PushStyleColor(StyleColor.FrameBg, Stripe);
        Ui.PushStyleColor(StyleColor.Button, Control);
        Ui.PushStyleColor(StyleColor.ButtonHovered, Hover);
        Ui.PushStyleColor(StyleColor.Header, Control);
        Ui.PushStyleColor(StyleColor.HeaderHovered, Hover);
        Ui.Begin(id, flags);
        Ui.PushFont(Font.Body, MathF.Max(SideTextMinPixels, SideTextHeight * scale.Y));
    }

    private Vector2 At(float x, float y)
    {
        return new Vector2(origin.X + x * scale.X, origin.Y + y * scale.Y);
    }

    private void Text(float x, float y, string text, float height, Vector4 color, float maxWidth)
    {
        float size   = height * scale.Y;
        Vector2 area = Measure(text, size);
        float limit  = maxWidth * scale.X;

        if (area.X > limit)
        {
            size *= limit / area.X;
            area = Measure(text, size);
        }

        Vector2 position = At(x, y);
        position.Y -= area.Y / 2;
        float offset = MathF.Max(ShadowMinPixels, size / ShadowDivisor);
        Draw.Text(position + new Vector2(offset, offset), Shadow, text, Font.Body, size);
        Draw.Text(position, color, text, Font.Body, size);
    }

    private static Vector2 Measure(string text, float size)
    {
        Ui.PushFont(Font.Body, size);
        Vector2 area = Ui.CalcTextSize(text);
        Ui.PopFont();

        return area;
    }
}
