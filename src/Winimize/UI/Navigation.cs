namespace Winimize;

internal sealed partial class MainForm
{
    readonly ToolTip tips = new() { InitialDelay = 480, ReshowDelay = 100, AutoPopDelay = 7500 };
    readonly Dictionary<Control, Rectangle> originalBounds = [];
    bool collapsed, compact, expandNarrow, layingOut;
    static readonly (int Page, string Title, Glyph Icon)[] Sections = [
        (0,"Início",Glyph.Home),(3,"Aplicativos",Glyph.Apps),(1,"Inicialização",Glyph.Startup),
        (2,"Drivers",Glyph.Drivers),(6,"Otimização",Glyph.Speed),(4,"Diagnóstico",Glyph.Pulse),
        (5,"Relatório",Glyph.Chart)];
    void Navigate(int page)
    {
        if (activeRead != null && busy)
        {
            nextPage = page;
            activeRead.Cancel();
            return;
        }
        if (busy || adminView) return;
        if (page == 6) settings = [.. Profiles.Items, .. Profiles.BackgroundItems(history)];
        if (page == 4) showSurvey = false;
        tab = page;
        Render();
        if (page == 3) EnterApps();
        if (page == 1 && !scanned) ScanStartup();
    }
    void Navigation()
    {
        void Link(int row, string name, Glyph glyph, Action action, bool active = false)
        {
            var b = new FluentButton { AccessibleName = name, BackColor = Chrome, ForeColor = Ink, Tag = row, Text = name, Font = Type() };
            b.Draw = (g, button) =>
            {
                if (active || button.Hovered)
                {
                    Color bg = button.Hovered ? Hover : light ? Color.FromArgb(230, 230, 230) : black ? Surface : Color.FromArgb(45, 45, 45);
                    Art.Box(g, button.ClientRectangle, S(5), bg);
                }
                if (active) Art.Box(g, new(S(1), S(10), S(4), S(17)), S(2), Blue);
                Art.Icon(g, glyph, Ink, S(11), S(8), S(20));
                if (!compact && row != 0)
                    TextRenderer.DrawText(g, name, Type(10), new Rectangle(S(43), 0, button.Width - S(45), button.Height), Ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            };
            b.Click += (_, _) => { if (!busy || activeRead != null && row != 0 && row != -2) action(); };
            rail.Controls.Add(b);
            tips.SetToolTip(b, name);
        }
        Link(0, "Recolher ou expandir menu", Glyph.Menu, () => { collapsed = !compact; expandNarrow = compact; Arrange(); });
        int index = 1;
        foreach (var (page, title, icon) in Sections) Link(index++, title, icon, () => Navigate(page), tab == page || tab == 8 && page == 6);
        Link(-2, "Hardware", Glyph.System, HardwareDetails);
        Link(-1, "Aparência", Glyph.Theme, () => Navigate(7), tab == 7);
    }
    void Arrange()
    {
        if (layingOut || IsDisposed || WindowState == FormWindowState.Minimized || shell.Width == 0) return;
        layingOut = true;
        try
        {
            var area = shell.ClientSize;
            bool narrow = area.Width < S(tab == 0 ? 930 : 1120);
            if (!narrow) expandNarrow = false;
            compact = collapsed || (narrow && !expandNarrow);
            int width = adminView ? 0 : S(compact ? 51 : 171);
            int gap = S(15);
            rail.Visible = !adminView;
            rail.SetBounds(0, gap, width, Math.Max(0, area.Height - gap));
            foreach (Control link in rail.Controls)
            {
                var row = (int)link.Tag!;
                var h = Math.Min(S(40), Math.Max(S(32), rail.Height / 11));
                int top = row < 0 ? rail.Height + row * h - S(2) : S(5) + row * h;
                link.SetBounds(S(5), top, width - S(10), h - S(4));
                link.Invalidate();
            }
            canvas.SetBounds(width, gap, Math.Max(1, area.Width - width), Math.Max(1, area.Height - gap));
            loading.SetBounds(width, gap-S(3), canvas.Width, S(3));
            if (tab == 0) LayoutOverview();
            else FitPage();
        }
        finally { layingOut = false; }
    }
    void FitPage()
    {
        canvas.SuspendLayout();
        int top = S(adminView ? 30 : 96);
        int minHeight = S(675) - top;
        bool flexible = tab == 8 || tab == 4 && showSurvey || tab == 1 && scanned && launches.Length > 0;
        int shrink = S(tab == 8 && adminView ? 176 : 110);
        int extraY = Math.Max(flexible ? -shrink : 0, canvas.Height - minHeight);
        int extraX = Math.Max(0, canvas.Width - S(948) - (canvas.Height < minHeight ? SystemInformation.VerticalScrollBarWidth : 0));
        if (flexible) extraX = Math.Max(-S(258), canvas.Width - S(948));
        canvas.AutoScrollMinSize = flexible ? new(S(690), minHeight - shrink) : new(S(948), minHeight);
        var scroll = canvas.AutoScrollPosition;
        foreach (var (control, rect) in originalBounds)
        {
            int x = rect.X, y = rect.Y - top, w = rect.Width, h = rect.Height;
            if (control is ListView or TextBox)
            {
                h += extraY;
                w += extraX;
            }
            else
            {
                if (rect.Y >= S(541)) y += extraY;
                if (tab == 7 && rect.Y == S(240))
                {
                    int i = (int)Math.Round((x - S(26)) / (double)S(226));
                    x += extraX * i / 4; w += extraX / 4;
                }
                else if (tab == 6 && rect.Y == S(174))
                {
                    int i = (int)Math.Round((x - S(26)) / (double)S(302));
                    x += extraX * i / 3; w += extraX / 3;
                }
                else if (x >= S(390) || (control is Button && rect.Y == S(617))) x += extraX;
                else if (w >= S(650) || control == status) w += extraX;
            }
            if (flexible && extraX < 0)
            {
                if (tab == 8)
                {
                    if (rect.Y == S(119)) w = S(211);
                    if (rect.Y == S(124))
                    {
                        int i = rect.X < S(400) ? 0 : rect.X < S(650) ? 1 : 2;
                        x = S(238 + 142*i) + extraX + S(258);
                        w = S(i == 2 ? 142 : 136);
                    }
                    if (control == status) w = Math.Max(S(80),w);
                    else if (!legacyTools && control is Button && rect.Y == S(617))
                    {
                        int i = rect.X < S(400) ? 0 : rect.X < S(500) ? 1 : rect.X < S(700) ? 2 : 3;
                        x = S(new[]{157,247,390,484}[i]) + extraX + S(258);
                        w = S(new[]{84,137,88,180}[i]);
                    }
                }
                else if (rect.Y == S(119)) w = S(305);
                if (tab == 4 && rect.Y == S(172) && rect.X >= S(390))
                {
                    x = S(393);
                    w = S(529) + extraX;
                }
                if (tab != 8 && (rect.Y == S(124) || rect.Y == S(126)) && rect.X >= S(390))
                {
                    x = S(rect.X < S(700) ? 613 : 771) + extraX;
                    w = S(rect.X < S(700) ? 148 : 151);
                }
                if (control == status) w = Math.Max(0, w);
            }
            control.SetBounds(x + scroll.X, y + scroll.Y, w, h);
            if (control is ListView list && list.Columns.Count > 0)
            {
                if (flexible)
                {
                    int[] widths = tab == 8 ? legacyTools ? [250,158] : [269,85,82,88,157] :
                        tab == 4 ? [200,68,86,106,106,120,78] : [236,129,145,100,102];
                    int[] compactWidths = tab == 8 ? legacyTools ? [200,144] : [203,69,64,68,116] :
                        tab == 4 ? [117,51,68,79,80,85,59] : [147,82,115,70,81];
                    double ratio = Math.Clamp(-extraX / (double)S(258), 0, 1);
                    for (int i = 0; i < widths.Length; i++)
                        list.Columns[i].Width = S((int)Math.Round(widths[i] + (compactWidths[i]-widths[i])*ratio)) + Math.Max(0,extraX) / (widths.Length + (tab == 8 ? 3 : 0));
                }
                int occupied = list.Columns.Cast<ColumnHeader>().SkipLast(1).Sum(c => c.Width);
                list.Columns[list.Columns.Count - 1].Width = Math.Max(S(flexible ? 60 : 108), list.ClientSize.Width - occupied);
                if (list.IsHandleCreated && list.Items.Count > 0 && list.TopItem?.Index == 0)
                {
                    int content = list.GetItemRect(list.Items.Count - 1).Bottom;
                    if (content > 0 && content < h) list.Height = content;
                }
            }
        }
        canvas.ResumeLayout(true);
    }
}
