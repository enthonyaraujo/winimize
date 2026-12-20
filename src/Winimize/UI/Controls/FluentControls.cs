using System.Drawing.Drawing2D;
namespace Winimize;

// All outline glyphs use the same 24-unit coordinate system and rounded stroke.
internal enum Glyph
{
    Menu, Home, Apps, Startup, Drivers, Speed, Pulse, Chart, System, Cpu, Gpu,
    Ram, Disk, Windows, Clock, Processes, Services, Storage, Network, Theme, Arrow
}
internal static class Art
{
    public static void Radio(Graphics g, int x, int y, int size, bool selected, Color accent, Color edge, Color fill)
    {
        int inset = Math.Max(1, size / 12);
        Box(g, new(x, y, size, size), size / 2, selected ? accent : edge);
        if (selected) inset = size / 4;
        Box(g, new(x + inset, y + inset, size - 2 * inset, size - 2 * inset), size / 2, fill);
    }
    public static void Box(Graphics g, Rectangle area, int radius, Color fill, Color? border = null)
    {
        if (area.Width < 3 || area.Height < 3) return;
        var prior = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        area.Width--; area.Height--;
        radius = Math.Clamp(radius, 1, Math.Min(area.Width, area.Height) / 2);
        path.AddRoundedRectangle(area, new Size(radius * 2, radius * 2));
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border.HasValue) { using var edge = new Pen(border.Value); g.DrawPath(edge, path); }
        g.SmoothingMode = prior;
    }
    public static void Icon(Graphics g, Glyph glyph, Color color, int x, int y, int size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 24f, size / 24f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var p = new Pen(color, 1.7f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var b = new SolidBrush(color);
        void L(float x1, float y1, float x2, float y2) => g.DrawLine(p, x1, y1, x2, y2);
        void R(int left, int top, int w, int h, int r = 1) => g.DrawRoundedRectangle(p, new Rectangle(left, top, w, h), new Size(r, r));
        void O(int cx, int cy, int r) => g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
        void Dot(int cx, int cy) => g.FillEllipse(b, cx - 1.3f, cy - 1.3f, 2.6f, 2.6f);
        void Path(params PointF[] points) => g.DrawLines(p, points);
        switch (glyph)
        {
            case Glyph.Menu: foreach (int n in new[] { 6, 12, 18 }) L(3, n, 21, n); break;
            case Glyph.Home: Path(new(3, 10), new(12, 2), new(21, 10), new(21, 21), new(15, 21), new(15, 14), new(9, 14), new(9, 21), new(3, 21), new(3, 10)); break;
            case Glyph.Apps: foreach (int n in new[] { 3, 10, 17 }) { R(3, n, 4, 4); L(11, n + 2, 21, n + 2); } break;
            case Glyph.Startup: g.DrawArc(p, 3, 3, 18, 18, -120, 300); Path(new(3, 7), new(3, 12), new(8, 12)); Path(new(10, 8), new(16, 12), new(10, 16), new(10, 8)); break;
            case Glyph.Drivers: R(3, 4, 18, 13, 2); L(8, 21, 16, 21); L(12, 17, 12, 21); Path(new(9, 10), new(11, 12), new(15, 8)); break;
            case Glyph.Speed: g.DrawArc(p, 2, 3, 20, 20, 143, 254); L(4, 19, 20, 19); L(12, 13, 17, 8); Dot(12, 13); L(12, 4, 12, 6); L(4, 12, 6, 12); L(18, 12, 20, 12); break;
            case Glyph.Pulse:
                g.DrawBezier(p, 3, 11, -1, 3, 8, 0, 12, 6);
                g.DrawBezier(p, 12, 6, 16, 0, 25, 3, 21, 11);
                Path(new(5, 15), new(12, 21), new(19, 15));
                Path(new(2, 12), new(8, 12), new(10, 9), new(13, 15), new(15, 12), new(22, 12)); break;
            case Glyph.Chart: Path(new(3, 3), new(3, 20), new(21, 20)); Path(new(6, 13), new(10, 8), new(14, 12), new(21, 5)); L(6, 16, 21, 16); break;
            case Glyph.System: R(2, 3, 10, 17); R(7, 7, 15, 11, 2); L(11, 21, 18, 21); L(15, 18, 15, 21); L(5, 6, 6, 6); break;
            case Glyph.Cpu: R(5, 5, 14, 14, 2); foreach (int i in new[] { 7, 10, 14, 17 }) { L(i, 2, i, 5); L(i, 19, i, 22); L(2, i, 5, i); L(19, i, 22, i); } break;
            case Glyph.Gpu: R(3, 5, 19, 13); L(1, 3, 3, 3); L(3, 3, 3, 21); O(9, 11, 4); O(17, 11, 3); Dot(9, 11); L(7, 21, 17, 21); L(8, 18, 8, 21); break;
            case Glyph.Ram: R(2, 6, 20, 12, 2); foreach (int i in new[] { 6, 10, 14, 18 }) { L(i, 4, i, 6); L(i, 18, i, 20); L(i, 10, i, 14); } break;
            case Glyph.Disk: R(2, 8, 20, 8, 2); Dot(17, 12); break;
            case Glyph.Windows: O(12, 12, 10); O(12, 12, 2); break;
            case Glyph.Clock: O(12, 14, 8); L(10, 2, 14, 2); L(12, 2, 12, 5); L(18, 7, 20, 5); L(12, 9, 12, 14); break;
            case Glyph.Processes: R(3, 3, 8, 8); R(13, 3, 8, 8); R(3, 13, 8, 8); break;
            case Glyph.Services:
                using (var gear = new GraphicsPath())
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * MathF.PI / 4;
                        PointF At(float delta, float r) => new(12 + MathF.Cos(a + delta) * r, 12 + MathF.Sin(a + delta) * r);
                        gear.AddLines([At(-.39f, 8), At(-.24f, 8), At(-.16f, 10.5f), At(.16f, 10.5f), At(.24f, 8), At(.39f, 8)]);
                    }
                    gear.CloseFigure(); g.DrawPath(p, gear);
                }
                O(12, 12, 3); break;
            case Glyph.Storage:
                Path(new(3, 13), new(9, 9), new(15, 15), new(11, 21), new(3, 13)); L(12, 12, 21, 3); L(5, 16, 8, 13); L(8, 19, 10, 16); break;
            case Glyph.Network: O(12, 12, 10); g.DrawEllipse(p, 8, 2, 8, 20); L(2, 12, 22, 12); break;
            case Glyph.Theme: O(12, 12, 9); g.FillPie(b, 6, 6, 12, 12, 90, 180); break;
            case Glyph.Arrow: Path(new(9, 5), new(16, 12), new(9, 19)); break;
        }
        g.Restore(state);
    }
}
internal sealed class SurfacePanel : Panel
{
    public SurfacePanel() { DoubleBuffered = true; ResizeRedraw = true; }
}
internal sealed class OptionList : ListView
{
    internal readonly HashSet<ListViewItem> ReadOnlyRows = [];
    public OptionList() { DoubleBuffered = true; }
}
internal sealed class FluentCheck(Color accent, Color background, Color edge) : CheckBox
{
    internal static void Mark(Graphics g, Rectangle box, bool selected, Color accent, Color background, Color edge)
    {
        Art.Box(g, box, Math.Max(2, box.Width / 5), selected ? accent : background, selected ? accent : edge);
        if (selected) Symbols.Draw(g, Symbols.Accept, background, box);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        int size = LogicalToDeviceUnits(18);
        e.Graphics.Clear(background);
        Mark(e.Graphics, new(1, (Height - size) / 2, size, size), Checked, accent, background, edge);
        int left = LogicalToDeviceUnits(28);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left, Height), Enabled ? ForeColor : edge,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle, ForeColor, BackColor);
    }
}
internal sealed class FluentButton : Button
{
    public Action<Graphics, FluentButton>? Draw;
    internal string? Symbol;
    internal bool? SelectedOption;
    internal Color? Outline;
    public bool Hovered { get; private set; }
    bool pressed;
    public FluentButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        UseMnemonic = false;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent is SettingsRow row ? row.Surface : Parent?.BackColor ?? BackColor);
        if (Draw != null) Draw(g, this);
        else
        {
            bool dark = (Parent?.BackColor ?? BackColor).GetBrightness() < .5;
            Color fg = Enabled ? ForeColor : dark ? Color.FromArgb(159, 159, 159) : Color.FromArgb(113, 113, 113);
            var fill = !Enabled ? dark ? Color.FromArgb(48, 48, 48) : Color.FromArgb(236, 236, 236) : BackColor;
            if (Enabled && (pressed || Hovered))
            {
                int d = pressed ? -10 : fill.GetBrightness() > .65 ? -7 : 9;
                int Shift(int n) => Math.Clamp(n + d, 0, 255);
                fill = Color.FromArgb(Shift(fill.R), Shift(fill.G), Shift(fill.B));
            }
            Art.Box(g, ClientRectangle, LogicalToDeviceUnits(5), fill, FlatAppearance.BorderSize > 0 ? FlatAppearance.BorderColor : Outline);
            int size = LogicalToDeviceUnits(18), gap = LogicalToDeviceUnits(8);
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int length = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), flags).Width;
            var area = ClientRectangle;
            if ((SelectedOption.HasValue || Symbol != null) && length + size + gap * 2 <= Width)
            {
                int x = (Width - length - size - gap) / 2, y = (Height - size) / 2;
                if (SelectedOption.HasValue) Art.Radio(g, x, y, size, SelectedOption.Value, fg, dark ? Color.Silver : Color.Gray, fill);
                else Symbols.Draw(g, Symbol!, fg, new Rectangle(x, y, size, size));
                area.X = x + size + gap;
                area.Width = Width - area.X;
            }
            TextRenderer.DrawText(g, Text, Font, area, fg, flags | (area.X > 0 ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3), ForeColor, BackColor);
    }
}
