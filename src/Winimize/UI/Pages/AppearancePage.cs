namespace Winimize;

internal sealed partial class MainForm
{
    void Appearance()
    {
        Txt("Aparência", 26, 119, 590, 45, 16, Ink, true);
        Txt("Tema do aplicativo", 26, 182, 610, 34, 12, Ink, true);
        string selected = systemTheme ? "Windows" : light ? "Claro" : black ? "Preto" : "Grafite";
        string[] choices = ["Windows", "Grafite", "Preto", "Claro"];
        for (int i = 0; i < choices.Length; i++) ThemeOption(choices[i], i, choices[i] == selected);
        OptionRow(413, Symbols.Brush, "Tema do Windows", "Escolha Windows para acompanhar o modo claro ou escuro dos aplicativos. Os demais temas são fixos.");
        OptionRow(484, Symbols.Menu, "Menu lateral", "Use o botão no topo para mostrar ou ocultar os nomes. Em janelas estreitas, o menu se recolhe automaticamente.");
        var animate = Check("Animar indicadores de carregamento no Winimize", 28, 556, 610, loading.Motion, enabled =>
        {
            try { Local.Save("animacoes.json", enabled); loading.Motion = enabled; }
            catch (Exception e) { Warn("Não foi possível salvar a preferência. " + e.Message); Render(); }
        });
        animate.AccessibleDescription = "Desmarque para manter os indicadores estáticos sem alterar o Windows.";
        tips.SetToolTip(animate, animate.AccessibleDescription);
        status.Text = "Tema atual · " + selected + (systemTheme ? (light ? " (claro)" : " (escuro)") : "");
    }

    bool systemTheme;
    static bool WindowsLight()
    {
        try { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is 1; }
        catch (Exception) { return false; }
    }
    internal void SelectTheme(string? name)
    {
        systemTheme = name == "Windows";
        light = name == "Claro" || systemTheme && WindowsLight();
        black = name == "Preto";
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int settingChange = 0x1A;
        if (m.Msg == settingChange && systemTheme && Visible && !busy && !layingOut && !IsDisposed && IsHandleCreated)
            BeginInvoke(() => { if (!IsDisposed && !busy && systemTheme && light != WindowsLight()) Render(); });
    }
    void OptionRow(int y, string icon, string title, string description, string? action = null, Action? click = null, int height = 65)
    {
        var row = Add(new SettingsRow
        {
            Title = title,
            Description = description,
            Symbol = icon,
            TitleFont = Type(10.5f, true),
            Font = Type(9.5f),
            AccessibleName = title,
            AccessibleDescription = description,
            Surface = Surface,
            Secondary = Soft,
            ForeColor = Ink,
            BackColor = Bg,
            Edge = light ? Line : Color.FromArgb(32, 0, 0, 0)
        }, 26, y, 896, height);
        if (action != null && click != null)
        {
            var btn = Btn(action, 680, (height - 34) / 2, 202, click, false, 34, row);
            btn.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            btn.BackColor = light ? Color.White : Hover;
            btn.AccessibleDescription = description;
        }
        tips.SetToolTip(row, description);
    }
    void ThemeOption(string name, int index, bool selected)
    {
        bool white = name == "Claro" || name == "Windows" && WindowsLight();
        var b = (FluentButton)Btn(name, 26 + index * 226, 240, 218, () => { Local.Save("aparencia.json", name); SelectTheme(name); Render(); }, false, 152);
        b.AccessibleName = name;
        b.AccessibleDescription = selected ? "Tema selecionado" : "Usar tema " + name;
        b.Draw = (g, c) =>
        {
            int w = c.Width, h = c.Height;
            Art.Box(g, c.ClientRectangle, S(7), c.Hovered ? Hover : Surface, selected ? Blue : Line);
            bool pure = name == "Preto";
            Color frame = white ? Color.FromArgb(232, 232, 232) : pure ? Color.Black : Color.FromArgb(32, 32, 32);
            Color panel = white ? Color.FromArgb(245, 245, 245) : pure ? Color.Black : Color.FromArgb(39, 39, 39);
            Color card = white ? Color.White : pure ? Color.FromArgb(22, 22, 22) : Color.FromArgb(55, 55, 55);
            Color accent = white ? Color.FromArgb(0, 95, 167) : Color.FromArgb(96, 205, 255);
            int p = S(12), bottom = h - S(44), side = S(60);
            Art.Box(g, new(p, p, w - 2 * p, bottom - p), S(5), frame, Line);
            Art.Box(g, new(side, p + S(13), w - side - p - S(2), bottom - p - S(15)), S(4), panel);
            for (int i = 0; i < 3; i++) Art.Box(g, new(p + S(9), p + S(21 + 13 * i), S(27), S(4)), S(2), i == 0 ? accent : card);
            for (int i = 0; i < 2; i++) Art.Box(g, new(side + S(6), p + S(19 + 23 * i), w - side - p - S(14), S(19)), S(3), card);
            Art.Box(g, new(side + S(6), p + S(65), S(44), S(13)), S(3), accent);
            Art.Radio(g, S(15), bottom + S(12), S(18), selected, Blue, Soft, Surface);
            TextRenderer.DrawText(g, name, c.Font, new Rectangle(S(40), bottom, w - S(43), S(42)), Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
    }
}
