using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace YaGt.Core.Gui;

/// <summary>Tabella della previsione disegnata da PropRenderer, con i suggerimenti al passaggio del mouse.</summary>
public sealed class PropControl : Control
{
    public readonly PropRenderer Renderer = new PropRenderer();
    public AppState State;
    public Theme Th = YaGt.Core.Theme.Get("chiaro");
    string _hover = "";

    public PropControl() { ClipToBounds = true; }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (State == null) return;
        try { Renderer.Render(new AvaloniaCanvas(context), State.PropResult, State.PropBusy, Th, Bounds.Width, Bounds.Height, DateTime.UtcNow); }
        catch (Exception ex) { ErrorLog.Write("disegno della previsione", ex); }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pt = e.GetPosition(this);
        string text = "";
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Contains(pt.X, pt.Y)) { text = Renderer.Hits[i].Text; break; }
        if (text == _hover) return;
        _hover = text;
        ToolTip.SetTip(this, text.Length > 0 ? text : null);
        ToolTip.SetIsOpen(this, text.Length > 0);
    }
}

/// <summary>Linguetta "Propagazione (sperimentale)": comandi in alto e tabella sotto.</summary>
public sealed class PropView : DockPanel
{
    readonly AppState _st;
    readonly PropControl _table;
    readonly TextBox _req, _ssn, _power, _loc, _bearing;
    readonly TextBlock _ant;
    readonly DispatcherTimer _timer;
    public bool Active;

    static double Num(string s, double def) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;

    public PropView(AppState st, Theme th)
    {
        _st = st;
        var p = st.Prop;
        _table = new PropControl { State = st, Th = th };
        void Changed() { st.SaveSettings(); st.RequestProp(true); _table.InvalidateVisual(); }
        TextBox Box(string text, double w, Action<string> set)
        {
            var b = new TextBox { Text = text, Width = w, FontSize = 12, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            b.LostFocus += (_, _) => set(b.Text);
            b.KeyDown += (_, e) => { if (e.Key == Key.Enter) set(b.Text); };
            return b;
        }
        TextBlock Lb(string t) { var l = Ui.Label(t, 12); l.Margin = new Thickness(8, 0, 3, 0); return l; }

        var bar = new WrapPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(Lb("Verso"));
        _loc = Box(st.PropLoc, 90, v => { st.PropLoc = (v ?? "").Trim(); st.RequestProp(true); _table.InvalidateVisual(); });
        _loc.Watermark = "locatore";
        ToolTip.SetTip(_loc, "Locatore della stazione; vuoto = la stazione cliccata sulla mappa");
        bar.Children.Add(_loc);
        bar.Children.Add(Ui.Combo(new[] { "Via corta (SP)", "Via lunga (LP)" }, p.LongPath ? 1 : 0, i => { p.LongPath = i == 1; Changed(); }, 135));
        bar.Children.Add(Ui.Combo(new[] { "Io trasmetto", "Io ricevo" }, p.Reverse ? 1 : 0, i => { p.Reverse = i == 1; Changed(); }, 120));
        bar.Children.Add(Lb("Modo"));
        _req = Box(p.ReqSnr.ToString("0.#", CultureInfo.InvariantCulture), 46, v => { p.ReqSnr = Num(v, p.ReqSnr); Changed(); });
        bar.Children.Add(Ui.Combo(PropSettings.Modes, p.Mode, i => { p.Mode = i; p.ReqSnr = PropSettings.ModeSnr[i]; _req.Text = p.ReqSnr.ToString("0.#", CultureInfo.InvariantCulture); Changed(); }, 75));
        bar.Children.Add(Lb("SNR richiesto (dB)"));
        ToolTip.SetTip(_req, "SNR in 2500 Hz, come in WSJT-X: FT8 -21, FT4 -17, CW -15, SSB +3");
        bar.Children.Add(_req);
        bar.Children.Add(Lb("Potenza (W)"));
        _power = Box(p.PowerW.ToString("0.#", CultureInfo.InvariantCulture), 56, v => { p.PowerW = Math.Max(0.1, Num(v, p.PowerW)); Changed(); });
        bar.Children.Add(_power);
        bar.Children.Add(Lb("Rumore"));
        bar.Children.Add(Ui.Combo(PropSettings.NoiseNames, p.Noise, i => { p.Noise = i; Changed(); }, 120));
        bar.Children.Add(Lb("SSN"));
        bar.Children.Add(Ui.Combo(new[] { "Automatico (eSSN KC2G)", "Manuale" }, p.SsnMode == "manual" ? 1 : 0, i => { p.SsnMode = i == 1 ? "manual" : "auto"; Changed(); }, 190));
        _ssn = Box(p.SsnManual.ToString("0", CultureInfo.InvariantCulture), 46, v => { p.SsnManual = Math.Max(0, Math.Min(300, Num(v, p.SsnManual))); Changed(); });
        ToolTip.SetTip(_ssn, "SSN manuale (usato anche se gli indici in rete non sono raggiungibili)");
        bar.Children.Add(_ssn);
        bar.Children.Add(Ui.Check("Correggi con gli spot", p.Nowcast, v => { p.Nowcast = v; Changed(); }, "Confronta la previsione con gli spot dell'ultima ora e corregge le ore vicine all'adesso"));

        var bar2 = new WrapPanel { Orientation = Orientation.Horizontal };
        bar2.Children.Add(Lb("Mia antenna"));
        var model = Ui.Combo(YaGt.Core.Prop.AntModels.Names, p.AntModel, i =>
        {
            p.AntModel = i;
            if (i == YaGt.Core.Prop.AntModels.File && string.IsNullOrWhiteSpace(p.AntFile)) _ = PickAntenna();
            _ant.Text = AntText(); Changed();
        }, 140);
        ToolTip.SetTip(model, "Antenne pronte calcolate sul suolo scelto (o sul terreno vero), un file d'antenna VOACAP oppure l'isotropa. Le Yagi hanno le correnti delle impedenze mutue; Moxon, quad e delta sono modelli semplificati.");
        bar2.Children.Add(model);
        bar2.Children.Add(Lb("altezza (m)"));
        var hb = Box(p.AntHeight.ToString("0.#", CultureInfo.InvariantCulture), 46, v => { p.AntHeight = Math.Max(0, Math.Min(300, Num(v, p.AntHeight))); Changed(); });
        ToolTip.SetTip(hb, "Altezza sul suolo: del centro (dipolo, Yagi, Moxon, loop), del vertice (V invertita) o della base (verticali, 0 = a terra con i radiali)");
        bar2.Children.Add(hb);
        bar2.Children.Add(Ui.Combo(YaGt.Core.Prop.AntModels.GroundNames, p.Ground, i => { p.Ground = i; Changed(); }, 120));
        bar2.Children.Add(Ui.Button("Per banda…", () => BandDialog()));
        bar2.Children.Add(Ui.Button("File VOACAP…", async () => await PickAntenna()));
        // le antenne di VOACAP (itshfbc/antennas di voacapl) già dentro YA-GT
        var lib = YaGt.Core.Prop.VoaLibrary.All;
        if (lib.Count > 0)
        {
            int sel = 0;
            for (int i = 0; i < lib.Count; i++) if (string.Equals(lib[i].Name, p.VoaLibName, StringComparison.OrdinalIgnoreCase)) sel = i + 1;
            var libCombo = Ui.Combo(new[] { "Antenne di VOACAP…" }.Concat(lib.Select(a => a.ToString())).ToArray(), sel, i =>
            {
                if (i <= 0) return;
                p.VoaLibName = lib[i - 1].Name;
                if (model.SelectedIndex != YaGt.Core.Prop.AntModels.VoaLib) model.SelectedIndex = YaGt.Core.Prop.AntModels.VoaLib;
                else { _ant.Text = AntText(); Changed(); }
            }, 230);
            ToolTip.SetTip(libCombo, "Le antenne che vengono con VOACAP (cartelle default e samples di itshfbc/antennas): cortine CCIR, rombiche, log-periodiche, verticali, dipoli, Yagi… calcolate con le routine di voacapl per ogni MHz da 2 a 30");
            bar2.Children.Add(libCombo);
        }
        _ant = Ui.Label(AntText(), 12, false, Ui.Th.Muted);
        _ant.TextWrapping = TextWrapping.Wrap;
        _ant.MaxWidth = 420;
        _ant.Margin = new Thickness(6, 0, 6, 0);
        bar2.Children.Add(_ant);
        bar2.Children.Add(Ui.Check("Rotativa (punta la stazione)", p.AntRotating, v => { p.AntRotating = v; Changed(); }, "Per le antenne direttive: se spenta, vale la direzione fissa scritta accanto"));
        bar2.Children.Add(Lb("direzione fissa (°)"));
        _bearing = Box(p.AntBearing.ToString("0", CultureInfo.InvariantCulture), 46, v => { p.AntBearing = ((Num(v, p.AntBearing) % 360) + 360) % 360; Changed(); });
        bar2.Children.Add(_bearing);
        var bar3 = new WrapPanel { Orientation = Orientation.Horizontal };
        bar3.Children.Add(Ui.Check("Terreno reale (HFTA, Copernicus GLO-30)", p.Terrain, v => { p.Terrain = v; Changed(); },
            "Angoli di partenza dalla posizione vera: il calcolo del terreno di YA-NEC (alla HFTA) sul profilo Copernicus GLO-30 verso la stazione, per le antenne orizzontali"));
        bar3.Children.Add(Lb("locatore preciso dell'antenna"));
        var tl = Box(p.TerrainLoc, 110, v => { p.TerrainLoc = (v ?? "").Trim(); Changed(); });
        tl.Watermark = st.MyLoc;
        ToolTip.SetTip(tl, "Locatore a 8 o 10 caratteri (es. JN70CN83CL): il profilo del terreno parte da qui; vuoto = il locatore della stazione");
        bar3.Children.Add(tl);
        bar3.Children.Add(Ui.Button("Esporta per voacapl…", async () => await Export()));
        bar2.Children.Add(Ui.Button("Ricalcola", () => { st.RequestProp(true); _table.InvalidateVisual(); }, true));

        var top = new Border
        {
            Background = Ui.B(Ui.Th.Bar), BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 3),
            Child = new StackPanel { Children = { bar, bar2, bar3 } }
        };
        SetDock(top, Avalonia.Controls.Dock.Top);
        Children.Add(top);
        Children.Add(_table);

        st.PropUpdated += () => Dispatcher.UIThread.Post(() => _table.InvalidateVisual());
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => { if (Active) { st.RequestProp(); _table.InvalidateVisual(); } };
        _timer.Start();
    }

    async Task Export()
    {
        var t = _st.PropResult;
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        if (t == null || t.Error != "") { ToolTip.SetTip(_table, L.T("Prima scegli una stazione o scrivi un locatore.")); ToolTip.SetIsOpen(_table, true); return; }
        var f = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = L.T("Esporta il file d'ingresso per voacapl / VOACAP"), SuggestedFileName = "voacapx.dat", DefaultExtension = "dat",
        });
        var path = f?.TryGetLocalPath();
        if (path == null) return;
        try
        {
            File.WriteAllText(path, VoacapDeck.Build(t, _st.MyCall));
            File.WriteAllText(Path.ChangeExtension(path, ".voa"), VoacapDeck.BuildVoa(t, _st.MyCall));
            string msg = L.F("Salvati {0} (voacapl: in itshfbc/run, poi voacapl ~/itshfbc) e {1} (VOACAP per Windows).", Path.GetFileName(path), Path.GetFileName(Path.ChangeExtension(path, ".voa")));
            if (t.MyAnt != null)
            {
                var antPath = Path.Combine(Path.GetDirectoryName(path) ?? "", VoacapDeck.AntFileOut);
                _ant.Text = L.T("aggiornamento…");
                File.WriteAllText(antPath, await Task.Run(() => VoacapDeck.BuildAntFile(t)));
                msg += " " + L.F("Copia {0} (la mia antenna verso questa stazione, tipo 14) in itshfbc/antennas/user.", VoacapDeck.AntFileOut);
            }
            _ant.Text = msg;
        }
        catch (Exception ex) { _ant.Text = "⚠ " + ex.Message; }
    }

    public void SetTheme(Theme th) { _table.Th = th; _table.InvalidateVisual(); }

    string AntText()
    {
        var p = _st.Prop;
        var parts = new List<string>();
        if (p.AntModel == YaGt.Core.Prop.AntModels.File) parts.Add(string.IsNullOrWhiteSpace(p.AntFile) ? L.T("nessun file scelto") : Path.GetFileName(p.AntFile));
        if (p.AntModel == YaGt.Core.Prop.AntModels.VoaLib) parts.Add(YaGt.Core.Prop.VoaLibrary.Find(p.VoaLibName)?.Name ?? L.T("scegli l'antenna di VOACAP"));
        if (p.PerBand) parts.Add(L.T("antenne per banda"));
        return string.Join(" · ", parts);
    }

    /// <summary>Finestra delle antenne per banda: per ogni banda il modello e l'altezza, oppure "come la mia antenna".</summary>
    /// <summary>Apre la finestra senza bloccare (per la prova automatica su GitHub) e la restituisce.</summary>
    public Window TourBandDialog() => BandDialog(false);

    Window BandDialog(bool modal = true)
    {
        var p = _st.Prop;
        var w = new Window
        {
            Title = L.T("Antenne per banda"), Width = 470, SizeToContent = SizeToContent.Height, CanResize = true, Icon = Ui.WindowIcon(),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
        };
        var names = new[] { "come la mia antenna" }.Concat(YaGt.Core.Prop.AntModels.Names).ToArray();
        int nb = PropTable.BandNames.Length;
        var combos = new ComboBox[nb]; var boxes = new TextBox[nb];
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("60,220,Auto,70"), Margin = new Thickness(0, 4) };
        for (int b = 0; b < nb; b++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            bool own = !string.IsNullOrWhiteSpace(p.BandAnts[b]);
            var (m, h) = p.BandAnt(b);
            var lb = Ui.Label(PropTable.BandNames[b], 12, true);
            var cb = Ui.Combo(names, own ? m + 1 : 0, _ => { }, 210);
            var hl = Ui.Label("altezza (m)", 12); hl.Margin = new Thickness(6, 0, 4, 0);
            var tb = new TextBox { Text = h.ToString("0.#", CultureInfo.InvariantCulture), Width = 60, FontSize = 12, Margin = new Thickness(2) };
            Grid.SetRow(lb, b); Grid.SetRow(cb, b); Grid.SetRow(hl, b); Grid.SetRow(tb, b);
            Grid.SetColumn(cb, 1); Grid.SetColumn(hl, 2); Grid.SetColumn(tb, 3);
            grid.Children.Add(lb); grid.Children.Add(cb); grid.Children.Add(hl); grid.Children.Add(tb);
            combos[b] = cb; boxes[b] = tb;
        }
        var ok = Ui.Button("OK", () =>
        {
            for (int b = 0; b < nb; b++)
            {
                int sel = combos[b].SelectedIndex;
                double h = Math.Max(0, Math.Min(300, Num(boxes[b].Text, p.AntHeight)));
                p.BandAnts[b] = sel <= 0 ? "" : (sel - 1).ToString(CultureInfo.InvariantCulture) + ":" + h.ToString("0.##", CultureInfo.InvariantCulture);
            }
            w.Close();
            _ant.Text = AntText();
            _st.SaveSettings(); _st.RequestProp(true); _table.InvalidateVisual();
        }, true);
        var all = Ui.Button("Tutte come la mia antenna", () => { foreach (var c in combos) c.SelectedIndex = 0; });
        var cancel = Ui.Button("Annulla", () => w.Close());
        var note = Ui.Label("Ogni antenna si considera accordata sulla sua banda. Il file VOACAP è quello scelto con \"File VOACAP…\"; il suolo, la direzione e il terreno reale valgono per tutte.", 11, false, Ui.Th.Muted);
        note.TextWrapping = TextWrapping.Wrap;
        w.Content = new StackPanel
        {
            Margin = new Thickness(14), Spacing = 8,
            Children = { note, grid, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 6, Children = { all, cancel, ok } } }
        };
        Ui.Translate(w);
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner != null && modal) w.ShowDialog(owner); else if (owner != null) w.Show(owner); else w.Show();
        return w;
    }

    async Task PickAntenna()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("File d'antenna VOACAP (tipo 11, 13 o 14)"), AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.All },
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path == null) return;
        _st.Prop.AntFile = path;
        _st.Prop.AntModel = YaGt.Core.Prop.AntModels.File;
        _ant.Text = AntText();
        _st.SaveSettings();
        _st.RequestProp(true);
    }
}
