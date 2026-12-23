using System.Diagnostics;
namespace Winimize;

internal sealed partial class MainForm : Form
{
    readonly bool adminView;
    readonly History history;
    readonly Planner planner;
    Setting[] settings;
    CancellationTokenSource? panelLoad, activeRead;
    readonly LoadingStrip loading = new();
    Label? appSummary;
    bool reviewing;
    void UpdateLoading()
    {
        if (IsDisposed || Disposing) return;
        bool apps = tab==3 && (waitingForApps || appRead is { IsCancellationRequested:false });
        bool hardware = tab==0 && panelLoad is { IsCancellationRequested:false };
        var caption = busy ? status : apps ? appSummary : null;
        bool show = (busy || hardware || apps) && Visible && !reviewing && WindowState!=FormWindowState.Minimized;
        loading.Display(show,caption,caption?.Text ?? "Lendo hardware",Line,Blue,Green);
    }
    bool loaded;
    int? nextPage;
    bool IsPanelActive => Visible && WindowState != FormWindowState.Minimized && tab == 0 && !busy && !IsDisposed;
    void InvalidateHardware()
    {
        loaded = false;
        panelLoad?.Cancel();
    }
    async Task LoadHardware()
    {
        if (loaded || panelLoad != null || !IsPanelActive) return;
        using var cancel = panelLoad = new();
        UpdateLoading();
        try
        {
            await Task.Delay(450, cancel.Token);
            var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            free = disk.AvailableFreeSpace / 1073741824d; total = disk.TotalSize / 1073741824d;
            adapters = await Task.Run(GraphicsInfo.Read, cancel.Token);
            var result = await Scripts.Query<Hardware>("Hardware", token: cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            hw = result;
            loaded = true;
        }
        catch (OperationCanceledException) { }
        catch
        {
            hw = new("Indisponível", "Indisponível", "Indisponível", "Indisponível", "Consulta de hardware indisponível.");
            loaded = true;
        }
        finally
        {
            panelLoad = null;
            UpdateLoading();
            if (!IsDisposed && IsPanelActive)
            {
                UpdateTiles();
                if (!loaded) _ = LoadHardware();
            }
        }
    }
    async Task ReadOnlyJob(string message, Func<CancellationToken,Task> action)
    {
        if (busy) return;
        using var source = activeRead = new();
        try
        {
            await Run(message, async () =>
            {
                rail.Enabled = true;
                status.Width = Math.Min(status.Width, S(460));
                var stop = Btn("Cancelar consulta", 714, 617, 208, source.Cancel, true);
                originalBounds[stop] = stop.Bounds;
                FitPage();
                stop.BringToFront();
                foreach (Control c in canvas.Controls)
                    if (c is Button && c != stop && c.Top == stop.Top) c.Visible = false;
                try { await action(source.Token); }
                catch (OperationCanceledException) when (source.IsCancellationRequested) { }
            });
        }
        finally
        {
            activeRead = null;
            if (nextPage is int page && !IsDisposed)
            {
                nextPage = null;
                Navigate(page);
            }
        }
    }
    readonly HashSet<string> custom = [];
    readonly SurfacePanel shell = new();
    readonly SurfacePanel rail = new();
    readonly SurfacePanel canvas = new() { AutoScroll = true };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };
    readonly Dictionary<(float, bool), Font> fonts = [];
    readonly string[] modes = Choice.Types;
    Meter meter = new();
    Hardware hw = new("Lendo modelo…", "Lendo módulos…", "Lendo vídeo…", "Lendo disco…", "Coletando informações…");
    Reading? reading;
    Adapter[] adapters = [];
    double? free, total;
    Label status = null!;
    int tab, mode;
    bool light, busy, monitoring, restart;
    bool black;
    Color Chrome => ColorTranslator.FromHtml(light ? "#F3F3F3" : black ? "#000000" : "#202020");
    Color Bg => ColorTranslator.FromHtml(light ? "#F9F9F9" : black ? "#000000" : "#272727");
    Color Surface => ColorTranslator.FromHtml(light ? "#FFFFFF" : black ? "#141414" : "#323232");
    Color Hover => ColorTranslator.FromHtml(light ? "#ECECEC" : black ? "#222222" : "#3B3B3B");
    Color Line => ColorTranslator.FromHtml(light ? "#E4E4E4" : black ? "#282828" : "#414141");
    Color Ink => ColorTranslator.FromHtml(light ? "#1B1B1B" : "#F5F5F5");
    Color Soft => ColorTranslator.FromHtml(light ? "#535353" : "#D2D2D2");
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
    static extern int SetWindowTheme(IntPtr window, string? appName, string? classList);
    void ThemeScrollBar(Control control)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
            SetWindowTheme(control.Handle, light ? null : "DarkMode_Explorer", null);
    }
    void ThemeWindow(Form window)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;
        int dark = light ? 0 : 1, caption = ColorTranslator.ToWin32(Chrome);
        DwmSetWindowAttribute(window.Handle, Environment.OSVersion.Version.Build >= 18985 ? 20 : 19, ref dark, sizeof(int));
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            DwmSetWindowAttribute(window.Handle, 35, ref caption, sizeof(int));
    }
    Color Blue => ColorTranslator.FromHtml(light ? "#005FA7" : "#60CDFF");
    Color Green => ColorTranslator.FromHtml(light ? "#00694C" : "#7ED9BF");
    Color Alert => ColorTranslator.FromHtml(light ? "#864400" : "#F6C477");
    int S(int x) => LogicalToDeviceUnits(x);
    Font Type(float size = 10, bool bold = false)
    {
        if (!fonts.TryGetValue((size, bold), out var f))
            fonts[(size, bold)] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size, FontStyle.Regular);
        return f;
    }
    public MainForm(string? selection = null, bool machine = false, bool tools = false, int? original = null)
    {
        legacyTools = tools;
        bool adminOnly = selection != null || machine;
        if (selection != null)
            chosen.UnionWith(Catalog.All.Where((item, index) => selection[index] == '1'));
        Text = "Winimize";
        adminView = adminOnly;
        tab = machine ? 8 : adminOnly ? 3 : 0;
        history = adminOnly ? new() : Backups.Read();
        planner = new(new UserRegistry(), history, Backups.Save);
        settings = adminOnly ? [] : [.. Profiles.Items, .. Profiles.BackgroundItems(history)];
        mode = Math.Max(0, Array.IndexOf(modes, history.TypeName));
        if (history.Custom != null) custom.UnionWith(history.Custom);
        else if (mode == 1) custom.UnionWith(history.Selected ?? history.Changes.Keys.ToArray());
        else custom.Add("edgeStart");
        restart = history.Selected?.Contains("restart") ?? history.Changes.ContainsKey("restart");
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        var area = Screen.PrimaryScreen!.WorkingArea;
        MinimumSize = new Size(Math.Min(S(690), area.Width - 20), Math.Min(S(510), area.Height - 20));
        ClientSize = new(Math.Min(S(adminOnly ? 1020 : 1280), area.Width - S(36)), Math.Min(S(707), area.Height - S(60)));
        try
        {
            SelectTheme(Local.Read<string>("aparencia.json"));
            loading.Motion = Local.Read<bool?>("animacoes.json") ?? true;
        }
        catch (Exception) { /* A corrupt visual preference must not block recovery. */ }
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        shell.Dock = DockStyle.Fill;
        Controls.Add(shell);
        shell.Controls.AddRange([rail, canvas, loading]);
        BackColor = shell.BackColor = rail.BackColor = Chrome;
        canvas.BackColor = Bg;
        shell.SizeChanged += (_, _) => Arrange();
        DpiChanged += (_, _) => BeginInvoke(() => { if (!IsDisposed && !busy) Render(); });
        timer.Tick += (_, _) => Tick();
        Resize += (_, _) => { MonitorPanel(); UpdateLoading(); };
        VisibleChanged += (_, _) => { MonitorPanel(); UpdateLoading(); };
        FormClosing += (_, e) => { if (busy && e.CloseReason == CloseReason.UserClosing) { activeRead?.Cancel(); e.Cancel = true; } };
        Shown += async (_, _) =>
        {
            Render();
            if (machine)
            {
                if (original is >= 0 and <= 2) { originalIndex = original.Value; LegacyFiles(); }
                return;
            }
            if (adminView) { await Run("Inventariando todas as contas…", ScanApps); return; }
            _ = LoadHardware();
        };
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { appRead?.Cancel(); panelLoad?.Cancel(); activeRead?.Cancel(); timer.Dispose(); counters.Dispose(); tips.Dispose(); foreach (var f in fonts.Values) f.Dispose(); }
        base.Dispose(disposing);
    }
    void MonitorPanel()
    {
        bool active = IsPanelActive;
        if (active == monitoring) return;
        monitoring = active;
        timer.Enabled = active;
        if (active) { meter = new(); Tick(); _ = LoadHardware(); }
        else { panelLoad?.Cancel(); counters.Stop(); }
    }
    void Tick()
    {
        try { reading = meter.Read(); } catch { reading = null; }
        counters.Sample();
        UpdateTiles();
    }
    T Add<T>(T c, int x, int y, int width, int height, Control? parent = null) where T : Control
    {
        c.SetBounds(S(x), S(y), S(width), S(height));
        (parent ?? canvas).Controls.Add(c);
        return c;
    }
    Label Txt(string text, int x, int y, int width, int height = 26, float size = 10, Color? color = null, bool bold = false, Control? parent = null)
        => Add(new Label { Text = text, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Font = Type(size, bold), ForeColor = color ?? Ink }, x, y, width, height, parent);
    Button Btn(string title, int x, int y, int w, Action click, bool primary = false, int h = 36, Control? parent = null, string? symbol = null)
    {
        var b = new FluentButton
        {
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Text = title,
            Symbol = symbol,
            Outline = primary ? null : light ? Color.FromArgb(210, 210, 210) : Color.FromArgb(28, 255, 255, 255),
            Font = Type(10),
            BackColor = primary ? Blue : Surface,
            ForeColor = primary ? Bg : Ink,
            UseMnemonic = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => { try { click(); } catch (Exception e) { Warn(e.Message); } };
        return Add(b, x, y, w, h, parent);
    }
    CheckBox Check(string name, int x, int y, int width, bool value, Action<bool> changed)
    {
        var b = Add(new FluentCheck(Blue, Bg, Soft) { Checked = value, Text = name, Font = Type(), ForeColor = Ink, UseMnemonic = false }, x, y, width, 30);
        b.CheckedChanged += (_, _) => changed(b.Checked);
        return b;
    }
    void Rule(int y) => Add(new Panel { BackColor = Line }, 26, y, 896, 1);
    void Warn(string text) => Review("Atenção", text);
    static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
    async Task Run(string message, Func<Task> action)
    {
        if (busy) return;
        busy = true; MonitorPanel(); status.Text = message; UseWaitCursor = true; rail.Enabled = false;
        status.ForeColor = Blue;
        UpdateLoading();
        foreach (Control c in canvas.Controls) if (c is Button or CheckBox or ListView or SettingsRow) c.Enabled = false;
        try { await action(); }
        catch (Exception ex) { Warn(ex.Message); }
        finally
        {
            busy = false;
            loading.SetProgress(null);
            UpdateLoading();
            if (!IsDisposed) { UseWaitCursor = false; rail.Enabled = true; Render(); }
        }
    }
    bool Review(string title, string body, string? confirm = null, bool removal = false)
    {
        using var dialog = BuildDialog(title, body, confirm, removal);
        reviewing = true;
        UpdateLoading();
        try { return dialog.ShowDialog(this) == DialogResult.OK; }
        finally { reviewing = false; UpdateLoading(); }
    }
    internal Form BuildDialog(string title, string body, string? confirm = null, bool removal = false)
    {
        var work = Screen.FromControl(this).WorkingArea;
        int width = Math.Min(690, (work.Width - S(40)) * 96 / DeviceDpi);
        int footer = removal ? 124 : 78;
        int measured = TextRenderer.MeasureText(body, Type(), new Size(S(width - 86), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        int height = Math.Min(Math.Min(552, (work.Height - S(62)) * 96 / DeviceDpi), Math.Max(footer + 160, footer + 108 + measured * 96 / DeviceDpi));
        var dialog = new Form
        {
            Text = Text,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            AutoScaleMode = AutoScaleMode.None,
            BackColor = Surface,
            ForeColor = Ink,
            ClientSize = new(S(width), S(height))
        };
        int bottom = height - footer;
        dialog.Paint += (_, e) => Symbols.Draw(e.Graphics, removal ? Symbols.Warning : Symbols.Info, removal ? Alert : Blue, new(S(24), S(24), S(24), S(24)));
        Txt(title, 58, 14, width - 80, 44, 15, Ink, true, dialog);
        var area = Add(new TextBox
        {
            AccessibleName = title,
            ReadOnly = true,
            Text = body.ReplaceLineEndings(),
            Multiline = true,
            ScrollBars = measured > S(bottom - 94) ? ScrollBars.Vertical : ScrollBars.None,
            BorderStyle = BorderStyle.None,
            Font = Type(),
            BackColor = Surface,
            ForeColor = Ink
        }, 24, 68, width - 48, bottom - 82, dialog);
        area.HandleCreated += (_, _) => ThemeScrollBar(area);
        area.Select(0, 0);
        var bar = Add(new SurfacePanel { BackColor = Bg }, 0, bottom, width, footer, dialog);
        Add(new Panel { BackColor = Line }, 0, 0, width, 1, bar);
        var back = Btn(confirm == null ? "Fechar" : "Voltar", width - (confirm == null ? 154 : 296), footer - 56, 130, () => dialog.DialogResult = DialogResult.Cancel, false, 36, bar);
        dialog.CancelButton = back;
        dialog.ActiveControl = back;
        if (confirm != null)
        {
            var ok = Btn(confirm, width - 154, footer - 56, 130, () => dialog.DialogResult = DialogResult.OK, true, 36, bar, removal ? Symbols.Trash : Symbols.Accept);
            if (removal)
            {
                Txt("Digite REMOVER para confirmar", 24, 16, width - 238, 36, 10, Alert, true, bar);
                var input = Add(new TextBox { AccessibleName = "Digite REMOVER para confirmar", Font = Type(11), ForeColor = Ink, BackColor = Surface, BorderStyle = BorderStyle.FixedSingle }, width - 210, 21, 186, 30, bar);
                ok.Enabled = false;
                input.TextChanged += (_, _) => ok.Enabled = input.Text == "REMOVER";
                dialog.ActiveControl = input;
            }
        }
        ThemeWindow(dialog);
        return dialog;
    }
    OptionList Grid(bool check, int y, int height, params (string, int)[] columns)
    {
        var grid = new OptionList
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            CheckBoxes = check,
            OwnerDraw = true,
            BackColor = Surface,
            ForeColor = Ink,
            Font = Type(9.5f),
            BorderStyle = BorderStyle.None,
            ShowItemToolTips = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        var spacing = new ImageList { ImageSize = new Size(1, S(tab == 6 ? 42 : 32)) };
        grid.SmallImageList = spacing;
        grid.Disposed += (_, _) => spacing.Dispose();
        grid.HandleCreated += (_, _) => ThemeScrollBar(grid);
        foreach (var (name, w) in columns) grid.Columns.Add(name, S(w));
        grid.DrawColumnHeader += (_, e) =>
        {
            using var fill = new SolidBrush(Line);
            e.Graphics.FillRectangle(fill, e.Bounds);
            var box = e.Bounds; box.Inflate(-S(6), 0);
            var alignment = !check && tab == 4 && e.ColumnIndex > 0 ? TextFormatFlags.Right : TextFormatFlags.Left;
            TextRenderer.DrawText(e.Graphics, e.Header?.Text, Type(9, true), box, Ink, alignment | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
        grid.DrawSubItem += (_, e) =>
        {
            if (e.Item == null || e.SubItem == null) return;
            var bounds = e.Bounds;
            bool first = e.ColumnIndex == 0;
            if (first) bounds.Width = grid.Columns[0].Width;
            using var bg = new SolidBrush(e.Item.Selected ? Hover : Surface);
            e.Graphics.FillRectangle(bg, bounds);
            if (e.SubItem.Tag is Bar bar && bar.Fraction > 0)
            {
                using var tint = new SolidBrush(Color.FromArgb(light ? 26 : 43, bar.Tint));
                e.Graphics.FillRectangle(tint, bounds.X, bounds.Y + S(2), Math.Max(1, (int)(bounds.Width * bar.Fraction)), bounds.Height - S(4));
            }
            if (first && e.Item.Selected) Art.Box(e.Graphics, new(bounds.X, bounds.Y + S(7), S(4), bounds.Height - S(14)), S(2), Blue);
            if (first && check)
            {
                if (!grid.ReadOnlyRows.Contains(e.Item))
                    FluentCheck.Mark(e.Graphics, new(bounds.X + S(3), bounds.Y + (bounds.Height - S(16)) / 2, S(16), S(16)), e.Item.Checked, Blue, Bg, Soft);
                bounds.X += S(19); bounds.Width -= S(19);
            }
            bounds.Inflate(-S(8), 0);
            if (tab == 1 && e.ColumnIndex == 5 && e.Item.Tag is Launch { Eligible: true })
            {
                var action = bounds;
                action.Inflate(0, -S(3));
                action.Width = Math.Min(S(104), action.Width);
                Art.Box(e.Graphics, action, S(5), Color.FromArgb(light ? 18 : 25, Blue), Color.FromArgb(80, Blue));
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Type(9.5f, true), action, Blue,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            var fg = e.Item.UseItemStyleForSubItems ? e.Item.ForeColor : e.SubItem.ForeColor;
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, grid.Font, bounds, fg.IsEmpty ? Ink : fg,
                (tab == 4 && !first ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (first && e.Item.Focused && grid.Focused) ControlPaint.DrawFocusRectangle(e.Graphics, bounds, Ink, Surface);
        };
        return Add(grid, 26, y, 896, height);
    }
    void Render()
    {
        if (systemTheme) light = WindowsLight();
        ThemeWindow(this);
        layingOut = true;
        ThemeScrollBar(canvas);
        shell.SuspendLayout(); rail.SuspendLayout(); canvas.SuspendLayout();
        canvas.AutoScrollPosition = Point.Empty;
        tiles.Clear(); originalBounds.Clear(); tips.RemoveAll();
        appSummary = null;
        while (canvas.Controls.Count > 0) canvas.Controls[0].Dispose();
        while (rail.Controls.Count > 0) rail.Controls[0].Dispose();
        BackColor = shell.BackColor = rail.BackColor = Chrome;
        canvas.BackColor = Bg;
        if (!adminView) Navigation();
        if (tab == 0) Overview();
        else
        {
            if (adminView) Txt("Administrador   /   Todas as contas", 26, 50, 750, 35, 11, Alert, true);
            status = Txt("Defender, firewall e atualizações preservados", 26, 617, 379, 36, 9.5f, Green, true);
            status.TextChanged += (_,_) => { if (busy) loading.AccessibleName = status.Text; };
            switch (tab)
            {
                case 1: StartupPage(); break;
                case 2: DriverPage(); break;
                case 3: AppsPage(); break;
                case 4: DiagnosticPage(); break;
                case 5: ReportPage(); break;
                case 6: OptimizationPage(); break;
                case 7: Appearance(); break;
                case 8: LegacyPage(); break;
            }
            Rule(602);
            foreach (Control c in canvas.Controls)
            {
                if (c is TextBox) ThemeScrollBar(c);
                originalBounds[c] = c.Bounds;
            }
        }
        canvas.ResumeLayout(false); rail.ResumeLayout(false); shell.ResumeLayout(true);
        layingOut = false;
        Arrange();
        MonitorPanel();
        UpdateLoading();
    }
}
