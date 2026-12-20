namespace Winimize;

internal sealed partial class MainForm
{
    readonly DashboardCounters counters = new();
    readonly List<FluentButton> tiles = [];
    readonly string[] values = new string[16];
    void HardwareDetails()
    {
        var video = adapters.Length == 0 ? "Memória de vídeo indisponível" : string.Join("\r\n", adapters.Select(a => a.Details));
        if (Review("Hardware", hw.Model + "\r\n" + hw.Details + "\r\n\r\n" + video, "Atualizar")) { InvalidateHardware(); _ = LoadHardware(); }
    }
    void Overview()
    {
        void Tile(string caption, Glyph icon, string tip, Action onClick)
        {
            int i = tiles.Count;
            var tile = new FluentButton { BackColor = Surface, ForeColor = Ink, Text = caption, Font = Type(10), AccessibleDescription = tip };
            tile.Draw = (g, button) =>
            {
                int w = button.Width, h = button.Height;
                var rect = button.ClientRectangle;
                Art.Box(g, rect, S(7), button.Hovered ? Hover : Surface, light ? Line : Color.FromArgb(32, 0, 0, 0));
                string value = values[i] ?? "…";
                void Write(string text, Font font, int left, int top, int width, int height, Color color, bool right = false)
                {
                    TextRenderer.DrawText(g, text, font, new Rectangle(left, top, Math.Max(0, width), height), color,
                        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                        TextFormatFlags.NoPadding | (right ? TextFormatFlags.Right : TextFormatFlags.Left));
                }
                if (i < 8)
                {
                    Art.Icon(g, icon, Ink, S(12), (h - S(20)) / 2, S(20));
                    int start = S(46), end = S(13);
                    int column = S(i % 2 == 0 ? 145 : 148);
                    if (i == 7 && w > S(325))
                    {
                        var badge = new Rectangle(w - S(52), (h - S(32)) / 2, S(40), S(32));
                        Art.Box(g, badge, S(5), button.Hovered ? Line : light ? Hover : Color.FromArgb(63, 63, 63));
                        Art.Icon(g, Glyph.Arrow, Ink, badge.X + S(12), badge.Y + S(8), S(16));
                        end = S(63);
                    }
                    Write(caption, Type(10), start, 0, column - start - S(6), h, Ink);
                    Write(value, Type(10.5f), column, 0, w - column - end, h, Soft);
                }
                else
                {
                    Art.Icon(g, icon, Ink, S(12), S(12), S(20));
                    int bottom = h - S(39), margin = S(13);
                    var font = Type(13);
                    int length = TextRenderer.MeasureText(value, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                    bool stack = length + TextRenderer.MeasureText(caption, Type(10)).Width + S(30) > w;
                    if (stack)
                    {
                        Write(caption, Type(9.5f), margin, bottom - S(22), w - 2 * margin, S(25), Ink);
                        Write(value, font, margin, bottom, w - 2 * margin, S(29), Soft);
                    }
                    else
                    {
                        Write(caption, Type(10), margin, bottom, w - 2 * margin - length - S(4), S(29), Ink);
                        Write(value, font, margin, bottom, w - 2 * margin, S(29), Soft, true);
                    }
                }
            };
            tile.Click += (_, _) => { if (!busy) onClick(); };
            tiles.Add(tile);
            canvas.Controls.Add(tile);
        }
        Tile("Sistema", Glyph.System, "Ver o modelo e as especificações do computador", HardwareDetails);
        Tile("Processador", Glyph.Cpu, "Ver núcleos e processadores lógicos", HardwareDetails);
        Tile("Placa de vídeo", Glyph.Gpu, "Ver placas, memória de vídeo e drivers", HardwareDetails);
        Tile("Memória", Glyph.Ram, "Ver módulos e velocidade da memória", HardwareDetails);
        Tile("Disco local", Glyph.Disk, "Capacidade da unidade do Windows. Ver detalhes de armazenamento", HardwareDetails);
        Tile("Windows", Glyph.Windows, "Ver edição, arquitetura e compilação", HardwareDetails);
        Tile("Tempo ligado", Glyph.Clock, "Dias, horas, minutos e segundos desde a inicialização", () => Review("Tempo ligado", "Tempo desde a última inicialização completa do Windows\r\n\r\n" + values[6] + "\r\n\r\nDias, horas, minutos e segundos."));
        Tile("Otimização", Glyph.Speed, "Escolher o tipo de otimização e conferir os efeitos", () => Navigate(6));
        Tile("Aplicativos", Glyph.Apps, "Entradas distintas do menu Iniciar. Abrir a lista de aplicativos do Windows", () => Navigate(3));
        Tile("Processos", Glyph.Processes, "Processos em execução. Abrir Diagnóstico", () => Navigate(4));
        Tile("Serviços", Glyph.Services, "Serviços em execução ao carregar o painel. Abrir a auditoria em Diagnóstico", () => Navigate(4));
        Tile("Espaço livre", Glyph.Storage, "Espaço livre na unidade do Windows ao abrir a janela", HardwareDetails);
        Tile("Processador", Glyph.Cpu, "Uso total da CPU. Abrir Diagnóstico", () => Navigate(4));
        Tile("Placa de vídeo", Glyph.Gpu, "Uso do mecanismo mais ocupado entre as GPUs. Ver detalhes de vídeo", HardwareDetails);
        Tile("Memória", Glyph.Ram, "RAM física em uso. Ver detalhes da memória", HardwareDetails);
        Tile("Rede", Glyph.Network, "Soma das taxas de envio e recebimento dos adaptadores ativos", () => Review("Atividade de rede", values[15] + "\r\n\r\nTaxa combinada de envio e recebimento nos adaptadores ativos, incluindo tráfego local. Uma VPN pode contabilizar parte do tráfego duas vezes."));
        UpdateTiles();
    }
    static string Rate(double? value) => value switch
    {
        null => "—",
        >= 1048576 => $"{value / 1048576d:0.#} MB/s",
        >= 1024 => $"{value / 1024d:0.#} KB/s",
        _ => $"{value:0} B/s"
    };
    void UpdateTiles()
    {
        if (tiles.Count != 16 || tab != 0) return;
        var r = reading;
        void Set(int index, string? text)
        {
            string value = string.IsNullOrWhiteSpace(text) || text == "Indisponível" ? "—" : text;
            var button = tiles[index];
            if (values[index] == value && button.AccessibleName != null) return;
            values[index] = value;
            button.AccessibleName = button.Text + " · " + (value == "—" ? "Indisponível" : value);
            tips.SetToolTip(button, button.AccessibleName + "\r\n" + button.AccessibleDescription);
            button.Invalidate();
        }
        Set(0, hw.Model);
        Set(1, hw.Cpu.Trim());
        Set(2, adapters.OrderByDescending(a => a.Dedicated).FirstOrDefault()?.Name ?? hw.Gpu);
        Set(3, hw.Ram.Replace(" instalados", ""));
        Set(4, total.HasValue ? $"{total:0.##} GB" : null);
        Set(5, hw.Windows?.Replace("Microsoft ", ""));
        Set(6, TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"dd\:hh\:mm\:ss"));
        Set(7, history.Incomplete ? "Aplicação parcial" : history.TypeName ?? "Escolher tipo");
        Set(8, hw.Apps?.ToString());
        Set(9, r?.Processes.ToString());
        Set(10, hw.Services?.ToString());
        Set(11, free.HasValue ? $"{free:0.#} GB" : null);
        Set(12, r?.Cpu is double cpu ? $"{cpu:0}%" : null);
        Set(13, counters.Gpu is double gpu ? $"{gpu:0}%" : null);
        Set(14, r is { Total: > 0 } ? $"{100 * r.Used / r.Total:0}%" : null);
        Set(15, Rate(counters.Transfer));
    }
    void LayoutOverview()
    {
        if (tiles.Count != 16) return;
        int pad = S(24), gap = S(10);
        bool narrow = canvas.Width < S(875);
        int columns = narrow ? 2 : 4;
        int height = canvas.Height;
        int rowHeight = Math.Clamp((int)Math.Round(height * .09), S(53), S(75));
        int tileHeight = Math.Clamp((int)Math.Round(height * .207), S(99), S(188));
        int topRows = narrow ? 8 : 4, rows = 8 / columns;
        int bottom = pad + topRows * (rowHeight + gap);
        int minHeight = bottom + rows * (tileHeight + gap) - gap + pad;
        canvas.SuspendLayout();
        canvas.AutoScrollMinSize = new(0, minHeight);
        int width = canvas.Width - (minHeight > canvas.Height ? SystemInformation.VerticalScrollBarWidth : 0);
        int scroll = canvas.AutoScrollPosition.Y;
        for (int i = 0; i < tiles.Count; i++)
        {
            int count = i < 8 ? columns / 2 : columns;
            int n = i % 8;
            int k = n % count;
            int stride = width - 2 * pad + gap;
            int left = pad + k * stride / count;
            int right = pad + (k + 1) * stride / count - gap;
            int h = i < 8 ? rowHeight : tileHeight;
            int y = (i < 8 ? pad : bottom) + n / count * (h + gap);
            tiles[i].SetBounds(left, y + scroll, right - left, h);
        }
        canvas.ResumeLayout(true);
    }
}
