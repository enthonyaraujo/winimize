namespace Winimize;

internal static class Symbols
{
    // The glyphs used here are shared by the Windows 10 and 11 system icon fonts.
    public const string Search = "\uE721", Refresh = "\uE72C", Undo = "\uE7A7", Info = "\uE946",
        Shield = "\uEA18", Accept = "\uE73E", Close = "\uE711", List = "\uE8FD", History = "\uE81C",
        Settings = "\uE713", Monitor = "\uE7F4", Menu = "\uE700", Clock = "\uE823", Apps = "\uE71D",
        Globe = "\uE774", Details = "\uE8A5", Trash = "\uE74D", Power = "\uE7E8", Warning = "\uE7BA",
        Folder = "\uE8B7", Device = "\uE772", Chart = "\uE9D2", View = "\uE7B3", Brush = "\uE790";
    static readonly string Face = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    public static void Draw(Graphics g, string glyph, Color color, Rectangle rect)
    {
        using var font = new Font(Face, Math.Max(1, rect.Height - 2), FontStyle.Regular, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, glyph, font, rect, color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

internal sealed class SettingsRow : Panel
{
    internal required string Symbol;
    internal required string Title;
    internal required string Description;
    internal required Font TitleFont;
    internal required Color Surface;
    internal required Color Secondary;
    internal required Color Edge;
    public SettingsRow() { DoubleBuffered = true; ResizeRedraw = true; AccessibleRole = AccessibleRole.Grouping; }
    protected override void OnPaint(PaintEventArgs e)
    {
        int S(int n) => LogicalToDeviceUnits(n);
        var g = e.Graphics;
        Art.Box(g, ClientRectangle, S(6), Surface, Edge);
        Symbols.Draw(g, Symbol, ForeColor, new(S(17), (Height - S(21)) / 2, S(21), S(21)));
        int left = S(54), width = (Controls.Count > 0 ? Controls[0].Left : Width) - left - S(14);
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, Title, TitleFont, new Rectangle(left, Height / 2 - S(22), width, S(22)), ForeColor, flags);
        TextRenderer.DrawText(g, Description, Font, new Rectangle(left, Height / 2 + S(1), width, S(21)), Secondary, flags);
    }
}
