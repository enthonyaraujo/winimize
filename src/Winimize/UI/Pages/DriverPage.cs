namespace Winimize;

internal sealed partial class MainForm
{
    Computer? computer;
    Scan scan = new([]);
    string checkedAt = "";
    void DriverPage()
    {
        Txt("Drivers", 26, 119, 244, 46, 16, Ink, true);
        Btn("Verificar drivers", 718, 126, 204, () => _ = ReadOnlyJob("Identificando dispositivos…", async token =>
        {
            var inventory = await Scripts.Query<Computer>("Drivers", token: token);
            status.Text = "Consultando fontes oficiais…";
            var result = await Task.Run(() => Vendors.ScanAll(inventory, token), token);
            token.ThrowIfCancellationRequested();
            computer = inventory;
            scan = result;
            checkedAt = DateTime.Now.ToString("g");
        }), true, symbol: Symbols.Search);
        if (computer == null)
        {
            Txt("Verificação sob demanda. Nenhum driver será baixado ou instalado.", 26, 170, 895, 32, 10, Soft);
            OptionRow(222, Symbols.Device, "Dispositivos do computador", "Identifica dispositivos com falha ou sem driver instalado.");
            OptionRow(293, Symbols.Globe, "Sites oficiais dos fabricantes", "Compara versões quando há um catálogo compatível com o modelo, o componente e a versão do Windows.");
            OptionRow(364, Symbols.Info, "Resultados e suporte", "Se a comparação for inconclusiva, consulte os detalhes do dispositivo e o suporte oficial do fabricante.");
            status.Text = "Somente sites oficiais. Sem envio de número de série.";
            return;
        }
        var rows = computer.Devices.Select(d => (device: d, state: scan.State(d), offer: scan.Best(d))).ToArray();
        var count = rows.Count(x => x.offer != null);
        var updates = rows.Count(x => x.state == "Atualização disponível");
        var failures = scan.Reports.Count(x => x.Error != null);
        Txt($"{checkedAt}    /    {rows.Count(x => x.device.Code == 28)} ausentes    /    {updates} atualizações    /    {count} de {rows.Length} versões comparadas", 26, 170, 895, 32, 10, Soft);
        var list = Grid(false, 212, 323, ("Dispositivo", 258), ("Fabricante", 121), ("Instalado", 136), ("Publicado", 138), ("Resultado", 221));
        foreach (var (d, state, offer) in rows.OrderBy(x => x.device.Code == 28 ? 0 : x.device.Code != 0 ? 1 : x.state == "Atualização disponível" ? 2 : x.offer != null ? 3 : 4).ThenBy(x => x.device.Name))
        {
            list.Items.Add(new ListViewItem([d.Name, d.Provider == "" ? d.Maker : d.Provider, offer?.InstalledPublic ?? (d.Version == "" ? "—" : d.Version), offer?.Published ?? "—", state])
            { Tag = d, ToolTipText = d.Name + " · " + (offer?.Source.Host ?? state), ForeColor = d.Code != 0 || state == "Atualização disponível" ? Alert : offer != null ? Green : Ink });
        }
        Txt(computer.ComputerMaker + "  " + computer.Model + "   ·   Clique duas vezes para ver a origem e os critérios.", 26, 549, 888, 34, 10, Soft);
        status.Text = $"{scan.Reports.Length} consultas automáticas   /   {failures} incompletas";
        if (failures > 0) status.ForeColor = Alert;
        void Details(bool open)
        {
            if (list.SelectedItems.Count == 0) { Warn("Selecione um dispositivo."); return; }
            var d = (Device)list.SelectedItems[0].Tag!;
            var reports = scan.Reports.Where(x => x.Applies(d)).ToArray();
            var offer = scan.Best(d);
            var page = offer?.Source.AbsoluteUri;
            if (page == null || page.EndsWith(".cab", StringComparison.OrdinalIgnoreCase) || page.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                page = Vendors.Page(computer, d);
            if (!open)
            {
                var notes = reports.Select(x =>
                {
                    var one = Vendors.Compare(d, x.Offers);
                    return x.Name + " · " + (x.Error ?? (one == null ? "sem versão compatível confirmada" : one.Published + " " + one.Label)) + "\r\n" + (one?.Source ?? x.Source);
                });
                Review(d.Name, $"{scan.State(d)}    /    {checkedAt}\r\n{d.Maker} · {d.Provider}\r\n{d.Hardware}\r\nCódigo {d.Code}   ·   Instalada   {d.Version}\r\n\r\n" +
                    (reports.Length == 0 ? "Sem catálogo automático compatível." : string.Join("\r\n\r\n", notes)) +
                    "\r\n\r\n" + (page ?? "Página oficial não identificada.") + "\r\nCompare somente versões da mesma linha. Em notebooks, priorize as orientações do fabricante do computador.");
                return;
            }
            if (page == null) { Warn("Fabricante não identificado com segurança."); return; }
            _ = Run("Validando o endereço oficial…", async () => Open((await Vendors.Check(page)).AbsoluteUri));
        }
        list.DoubleClick += (_, _) => Details(false);
        Btn("Fontes", 461, 617, 119, () => Review("Consultas oficiais", scan.Reports.Length == 0 ? "Nenhum catálogo automático compatível com os dispositivos encontrados." : string.Join("\r\n\r\n", scan.Reports.Select(x => x.Name + " · " + (x.Error ?? computer.Devices.Count(d => x.Applies(d) && Vendors.Compare(d, x.Offers) != null) + " versões comparadas") + "\r\n" + x.Source))));
        Btn("Detalhes", 590, 617, 124, () => Details(false), symbol: Symbols.Info);
        Btn("Abrir site oficial ↗", 724, 617, 198, () => Details(true));
    }
}
