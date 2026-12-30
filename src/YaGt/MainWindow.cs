using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace YaGt.Core.Gui;

/// <summary>Finestra principale: barra in alto, livelli e fonti a sinistra, mappa al centro, stato in basso.</summary>
public sealed class MainWindow : Window
{
    readonly AppState _st;
    readonly MapControl _map;
    readonly TextBlock _status, _conn, _hover, _clock;
    readonly DispatcherTimer _tick;
    ComboBox _lotwTag;
    PropView _propView;
    TropoView _tropoView;
    TabControl _tabs;
    Window _tourWin;
    LayoutTransformControl _scale;

    public MainWindow(AppState st)
    {
        _st = st;
        Title = $"YA-GT {AppState.FullVersion} — {st.MyCall} {st.MyLoc}";
        Icon = Ui.WindowIcon();
        Width = 1340; Height = 700; MinWidth = 900; MinHeight = 560; Ui.FitToScreen(this);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.B(Ui.Th.Page);
        if (Environment.GetEnvironmentVariable("YAGT_MAXIMIZED") == "1") WindowState = WindowState.Maximized;

        _map = new MapControl { State = st, MapTheme = YaGt.Core.Theme.Get(st.ThemeKey) };
        _status = Ui.Label("", 11, false, Ui.Th.Muted);
        _conn = Ui.Label("", 11, false, Ui.Th.Text);
        _hover = Ui.Label("", 11, false, Ui.Th.Text);
        _clock = Ui.Label("", 11, true, Ui.Th.Text);
        _map.HoverChanged += t => _hover.Text = t;
        _map.CallRequested += t => { _hover.Text = "▶ " + t; ToolTip.SetTip(_map, t); ToolTip.SetIsOpen(_map, true); };

        var root = new DockPanel();
        var top = BuildToolbar();
        DockPanel.SetDock(top, Avalonia.Controls.Dock.Top); root.Children.Add(top);
        var bottom = new Border
        {
            Background = Ui.B(Ui.Th.Bar), BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(8, 3, 8, 10),
            // la riga del mouse (locatore, coordinate, distanza) sta in cima alla barra: non finisce sotto il bordo della finestra
            Child = new StackPanel { Children = { _hover, new DockPanel { Children = { Docked(_clock, Avalonia.Controls.Dock.Right), Docked(ReconnectButton(st), Avalonia.Controls.Dock.Right), _conn } }, _status } }
        };
        DockPanel.SetDock(bottom, Avalonia.Controls.Dock.Bottom); root.Children.Add(bottom);
        var left = new Border
        {
            Background = Ui.B(Ui.Th.Panel), BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0, 0, 1, 0), Width = 250,
            Child = new ScrollViewer { Content = BuildLayers(), Padding = new Thickness(10, 4, 14, 10) }
        };
        DockPanel.SetDock(left, Avalonia.Controls.Dock.Left); root.Children.Add(left);
        // al centro due linguette: la mappa e la previsione di propagazione (sperimentale)
        var prop = _propView = new PropView(st, YaGt.Core.Theme.Get(st.ThemeKey));
        var tabs = _tabs = new TabControl { Padding = new Thickness(0), Margin = new Thickness(0) };
        tabs.Items.Add(new TabItem { Header = L.T("Mappa"), FontSize = 13, Content = new Border { Child = _map, BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(0) } });
        tabs.Items.Add(new TabItem { Header = L.T("Propagazione (sperimentale)"), FontSize = 13, Content = prop });
        _tropoView = new TropoView(st);
        tabs.Items.Add(new TabItem { Header = L.T("Tropo"), FontSize = 13, Content = _tropoView });
        tabs.SelectionChanged += (_, _) =>
        {
            prop.Active = tabs.SelectedIndex == 1; if (prop.Active) st.RequestProp();
            st.TropoTabVisible = tabs.SelectedIndex == 2; if (st.TropoTabVisible) _tropoView?.Shown();
        };
        _propView = prop;
        root.Children.Add(tabs);
        // prove automatiche: linguetta da aprire all'avvio (YAGT_TAB=2 = Tropo)
        if (int.TryParse(Environment.GetEnvironmentVariable("YAGT_TAB"), out var startTab) && startTab >= 0 && startTab < tabs.ItemCount)
            Dispatcher.UIThread.Post(() => tabs.SelectedIndex = startTab, DispatcherPriority.Background);
        // grandezza dell'interfaccia (80-150%, Inter a 8 punti al 100%): tutta la finestra in scala, mappa compresa
        _scale = new LayoutTransformControl { LayoutTransform = new ScaleTransform(st.UiFactor, st.UiFactor), Child = root };
        Content = _scale;

        st.Updated += () => Dispatcher.UIThread.Post(() => { _map.InvalidateVisual(); _status.Text = st.StatusText(); });
        st.Tropo.Changed += () => Dispatcher.UIThread.Post(() => _map.InvalidateVisual());
        st.ConnectionsChanged += () => Dispatcher.UIThread.Post(() => _conn.Text = st.ConnectionsText());
        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Opened += (_, _) =>
        {
            st.Start(); _conn.Text = st.ConnectionsText();
            if (!string.IsNullOrEmpty(st.UpdateMessage)) _hover.Text = "YA-GT " + st.UpdateMessage;
        };
        st.UdpProblems += r => Dispatcher.UIThread.Post(() => { try { new UdpCheckWindow(st, r).ShowDialog(this); } catch { } });
        Updater.Ready += v => Dispatcher.UIThread.Post(() =>
        {
            var w = new Window
            {
                Title = L.T("YA-GT — aggiornamento"), Width = 420, Height = 160, CanResize = false, Icon = Ui.WindowIcon(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
            };
            var ok = Ui.Button("OK", () => w.Close(), true);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            w.Content = new StackPanel
            {
                Margin = new Thickness(16), Spacing = 12,
                Children = { Ui.Label(L.F("È stata installata la versione {0} di YA-GT.\nEntra in funzione al prossimo avvio del programma.", v), 13), ok }
            };
            w.ShowDialog(this);
        });
        // Windows: setup della versione nuova scaricato e controllato con la firma: si chiede se installarlo subito
        // avviso del setup pronto: dal controllo automatico non ruba la tastiera (non si attiva) e Invio vale "Più tardi";
        // dal pulsante "Controlla adesso" viene davanti (base comune IC8TEM, V2)
        Updater.SetupReady += (v, pkg, manual) => Dispatcher.UIThread.Post(() =>
        {
            var w = new Window
            {
                Title = L.T("YA-GT — aggiornamento"), Width = 460, Height = 190, CanResize = false, Icon = Ui.WindowIcon(),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.B(Ui.Th.Page),
                ShowActivated = manual, Topmost = false,
            };
            var yes = Ui.Button("Installa adesso", () =>
            {
                w.Close();
                if (Updater.RunSetup(pkg)) Close();
            });
            var no = Ui.Button("Più tardi", () => w.Close(), true);
            no.IsDefault = true; no.IsCancel = true;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { no, yes } };
            var msg = Ui.Label(L.F("È pronta la versione {0} di YA-GT (setup scaricato e controllato con la firma).\nChiudo YA-GT e la installo adesso? Impostazioni e dati restano.", v), 13);
            msg.TextWrapping = TextWrapping.Wrap;
            w.Content = new StackPanel { Margin = new Thickness(16), Spacing = 12, Children = { msg, row } };
            Ui.Translate(w);
            if (manual) w.ShowDialog(this); else w.Show(this);
        });
        Ui.Translate(this);
        StartTour();
    }

    static string L_F(string f, params object[] a) => YaGt.Core.L.F(f, a);

    static Control Docked(Control c, Avalonia.Controls.Dock d) { DockPanel.SetDock(c, d); return c; }

    /// <summary>Riconnetti (base comune IC8TEM, V4): riapre subito PSKReporter, RBN e i cluster.</summary>
    static Control ReconnectButton(AppState st)
    {
        var b = Ui.Button("Riconnetti", () => st.ReconnectAll());
        b.FontSize = 11; b.Padding = new Thickness(8, 1); b.Margin = new Thickness(6, 0, 12, 0);
        ToolTip.SetTip(b, "Riapre subito i collegamenti con PSKReporter, RBN e i cluster (da soli si riprovano ogni 5 secondi)");
        return b;
    }

    void Tick()
    {
        var now = DateTime.UtcNow;
        var left = _st.NextRefresh - now;
        _clock.Text = L.F("{0:HH:mm:ss} UTC   ·   prossimo aggiornamento tra {1}", now, left.TotalSeconds > 0 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : "—");
        if (now.Second == 0) _map.InvalidateVisual();     // greyline: un ridisegno al minuto
        if (now.Second % 10 == 0) _conn.Text = _st.ConnectionsText();   // l'ora dell'ultimo dato invecchia
        _st.RequestCoverage();
        _st.TickTropo();
    }

    // ------------------------------------------------------------------ barra in alto

    Control BuildToolbar()
    {
        var bar = new WrapPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(new Image { Source = Ui.Icon(), Width = 30, Height = 30, Margin = new Thickness(0, 0, 4, 0) });
        bar.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { Ui.Label("YA-GT", 16, true, Ui.Th.BandFg), Ui.Label(_st.MyCall + "  " + _st.MyLoc, 11, false, Ui.Th.BandFg) }
        });
        bar.Children.Add(new Border { Width = 14 });

        TextBlock L(string t) { var l = Ui.Label(t, 12, false, Ui.Th.BandFg); l.Margin = new Thickness(8, 0, 3, 0); return l; }
        bar.Children.Add(L("Proiezione"));
        bar.Children.Add(Ui.Combo(new[] { "Mercatore", "Azimutale" }, _st.Proj == ProjKind.Azimuthal ? 1 : 0, i =>
        {
            _st.Proj = i == 1 ? ProjKind.Azimuthal : ProjKind.Mercator; _st.SaveSettings(); _map.InvalidateVisual();
        }, 120));
        bar.Children.Add(L("Aggiornamento"));
        bar.Children.Add(Ui.Combo(AppState.RefreshChoices.Select(m => m + " min"), Array.IndexOf(AppState.RefreshChoices, _st.RefreshMin), i => _st.SetRefresh(AppState.RefreshChoices[i]), 90));
        var bandLabel = L(_st.BandLabel);
        bar.Children.Add(bandLabel);
        var bandBox = Ui.Combo(AppState.BandChoices, _st.BandChoice, i => { _st.ChooseBand(i); bandLabel.Text = _st.BandLabel; }, 90);
        ToolTip.SetTip(bandBox, YaGt.Core.L.T("Auto: il filtro segue la banda di NBMODES (o di WSJT-X, JTDX, MSHV), letta via UDP: le decodifiche UDP devono essere accese. Con più programmi aperti segue l'ultimo che cambia banda."));
        _st.Updated += () => Dispatcher.UIThread.Post(() => bandLabel.Text = _st.BandLabel);
        bar.Children.Add(bandBox);
        bar.Children.Add(L("Spot degli ultimi"));
        bar.Children.Add(Ui.Combo(AppState.AgeChoices.Select(m => m < 60 ? m + " min" : m / 60 + " h"), Array.IndexOf(AppState.AgeChoices, _st.AgeMin), i => { _st.AgeMin = AppState.AgeChoices[i]; _st.SaveSettings(); _st.Rebuild(); }, 85));
        bar.Children.Add(Ui.Button("Aggiorna ora", () => _st.RefreshNow(), true));
        bar.Children.Add(Ui.Button("Vista intera", () => _map.ResetView()));
        bar.Children.Add(Ui.Button("Impostazioni", () => new SettingsWindow(_st, () => _map.InvalidateVisual()).ShowDialog(this)));
        bar.Children.Add(Ui.Button("About", () => new AboutWindow().ShowDialog(this)));
        foreach (var (t, url) in new[] { ("GitHub", "https://github.com/ic8tem/ya-gt"), ("♥ Ko-fi", "https://ko-fi.com/ic8tem") })
        {
            var bl = Ui.Button(t, () => Ui.Open(url));
            ToolTip.SetTip(bl, url);
            bar.Children.Add(bl);
        }
        // grandezza dell'interfaccia 80-150%, come in YA-NEC
        var gl = L(L_F("Grandezza {0} %", _st.UiScale));
        gl.Margin = new Thickness(14, 0, 3, 0);
        var gs = new Slider { Minimum = 80, Maximum = 150, Value = _st.UiScale, Width = 120, SmallChange = 10, LargeChange = 10,
                              TickFrequency = 10, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, -6, 0, -6) };
        ToolTip.SetTip(gs, "Grandezza dell'interfaccia e delle scritte sulla mappa, dall'80 al 150 %. Si salva in YA-GT.ini.");
        gs.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            int v = (int)(Math.Round(gs.Value / 10) * 10);
            if (v == _st.UiScale) return;
            _st.UiScale = v; _st.SaveSettings();
            gl.Text = L_F("Grandezza {0} %", v);
            if (_scale != null) _scale.LayoutTransform = new ScaleTransform(_st.UiFactor, _st.UiFactor);
        };
        bar.Children.Add(gl);
        bar.Children.Add(gs);
        return new Border { Background = Ui.B(Ui.Th.Band), Padding = new Thickness(8, 5), Child = bar };
    }

    // ------------------------------------------------------------------ livelli e fonti

    Control BuildLayers()
    {
        var p = new StackPanel { Spacing = 2 };
        void Redraw() { _st.SaveSettings(); _map.InvalidateVisual(); }
        void Rebuild() { _st.SaveSettings(); _st.Rebuild(); }

        p.Children.Add(Ui.Section("Livelli della mappa"));
        p.Children.Add(Ui.Check("Statistiche (in alto a destra)", _st.LayerStats, v => { _st.LayerStats = v; Redraw(); }));
        p.Children.Add(Ui.Check("Chi mi sente (spot)", _st.LayerHeardMe, v => { _st.LayerHeardMe = v; Redraw(); }, "Stazioni che ricevono il tuo segnale: fumetto con l'SNR, bordo blu"));
        p.Children.Add(Ui.Check("Chi sento io (spot)", _st.LayerIHeard, v => { _st.LayerIHeard = v; Redraw(); }, "Stazioni che tu ricevi (PSKReporter, tuo skimmer RBN): bordo viola"));
        p.Children.Add(Ui.Check("Le mie decodifiche (UDP)", _st.LayerDecodes, v => { _st.LayerDecodes = v; Redraw(); }, "Decodifiche di WSJT-X/JTDX/MSHV ricevute via UDP: nuvoletta ovale"));
        p.Children.Add(Ui.Check("Nominativo nei fumetti", _st.BubbleCalls, v => { _st.BubbleCalls = v; Redraw(); }));
        p.Children.Add(Ui.Check("Colore della banda sui fumetti", _st.BandColors, v => { _st.BandColors = v; Redraw(); }, "Quando si vedono tutte le bande, un pallino colorato dice la banda di ogni fumetto; i colori sono nella legenda in basso. I colori dell'SNR non cambiano."));
        p.Children.Add(Ui.Check("Percorsi (cerchio massimo)", _st.LayerPaths, v => { _st.LayerPaths = v; Redraw(); }));
        p.Children.Add(Ui.Check("Clic sul fumetto: traiettoria SP e LP", _st.ClickPaths, v => { _st.ClickPaths = v; Redraw(); }));
        p.Children.Add(Ui.Check("Griglia Maidenhead", _st.LayerGrid, v => { _st.LayerGrid = v; Redraw(); }));
        p.Children.Add(Ui.Check("Call area dei prefissi", _st.LayerCallArea, v => { _st.LayerCallArea = v; Redraw(); }));
        p.Children.Add(Ui.Check("Greyline (giorno/notte)", _st.LayerGreyline, v => { _st.LayerGreyline = v; Redraw(); }));

        p.Children.Add(Ui.Check("Propagazione KC2G", _st.LayerKc2g, v => { _st.LayerKc2g = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "prop.kc2g.com: curve della MUF(3000) o della foF2 e valori delle ionosonde"));
        p.Children.Add(Indent(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Ui.Combo(new[] { "MUF(3000)", "foF2" }, _st.Kc2gMetric == "fof2" ? 1 : 0, i => { _st.Kc2gMetric = i == 1 ? "fof2" : "mufd"; _st.SaveSettings(); if (_st.LayerKc2g) _st.RefreshNow(); }, 125),
                Slider(_st.Kc2gAlpha, v => { _st.Kc2gAlpha = v; Redraw(); }),
            }
        }));
        p.Children.Add(Ui.Check("Aurora NOAA (OVATION)", _st.LayerAurora, v => { _st.LayerAurora = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "Probabilità di aurora del NOAA SWPC, ridisegnata in Mercatore e in azimutale"));
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Opacità", 11, false, Ui.Th.Muted), Slider(_st.AuroraAlpha, v => { _st.AuroraAlpha = v; Redraw(); }) } }));

        p.Children.Add(Ui.Check("Copertura VOACAP (banda in alto, ora attuale)", _st.LayerCoverage, v => { _st.LayerCoverage = v; _st.SaveSettings(); _st.RequestCoverage(); _map.InvalidateVisual(); },
            "SNR previsto da VOACAP dalla mia stazione a tutto il mondo (o verso di me, se nella linguetta Propagazione ricevo io), con le impostazioni della linguetta Propagazione: modo, potenza, antenna, rumore. Colori come i fumetti; senza colore dove non si arriva al SNR richiesto. Banda: quella scelta in alto (20 m se sono tutte)."));
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Opacità", 11, false, Ui.Th.Muted), Slider(_st.CoverageAlpha, v => { _st.CoverageAlpha = v; Redraw(); }) } }));

        // [Claude] strati tropo VHF/UHF ripresi da LIVETROPOVHF (idea di IC8FAX)
        p.Children.Add(Ui.Section("Tropo VHF/UHF (LIVETROPOVHF)"));
        p.Children.Add(Ui.Check("Previsione tropo propria (GFS)", _st.LayerTropoOwn, v => { _st.LayerTropoOwn = v; _st.SaveSettings(); _st.TickTropo(); Redraw(); },
            "Guadagno tropo stimato dai profili verticali GFS (soglie di Bean e Dutton, condotti con la formula di Kerr), come la previsione propria di LIVETROPOVHF. Zona di circa 2000×3000 km attorno alla mia stazione; si aggiorna da sola a ogni nuova corsa GFS. Sotto 7 dB nessun colore."));
        p.Children.Add(Ui.Check("Mappe Hepburn e F5LEN", _st.LayerTropoExt, v => { _st.LayerTropoExt = v; _st.SaveSettings(); _st.TickTropo(); Redraw(); },
            "Indici 0–10 delle mappe tropo di W. R. Hepburn e F5LEN, letti con le tarature di LIVETROPOVHF (media delle due fonti). Colorato da 3 in su."));
        p.Children.Add(Ui.Check("Spot da 144 MHz in su (cluster)", _st.LayerTropoSpots, v => { _st.LayerTropoSpots = v; _st.SaveSettings(); Redraw(); },
            "Collegamenti di tutte le stazioni da 144 MHz in su visti nei cluster accesi (DM4X, DXMAPS, RBN), colorati per banda; esclusi meteor scatter, EME, QO-100 e percorsi sotto 30 km. Durata: quella scelta in alto, al massimo 60 min."));
        p.Children.Add(Indent(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                Ui.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); Redraw(); _tropoView?.SyncBand(); }, 105),
                Slider(_st.TropoAlpha, v => { _st.TropoAlpha = v; Redraw(); }),
            }
        }));
        var hours = new Slider { Minimum = 0, Maximum = 72, TickFrequency = 3, IsSnapToTickEnabled = true, Value = _st.Tropo.Hours, Width = 150, Margin = new Thickness(6, -6, 0, -6) };
        var hoursLbl = Ui.Label("+0 h", 11, false, Ui.Th.Muted);
        hoursLbl.Text = "+" + _st.Tropo.Hours + " h";
        ToolTip.SetTip(hours, L.T("Ora della previsione tropo: da adesso fino a 3 giorni avanti, a passi di 3 ore."));
        hours.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) { _st.Tropo.SetHours((int)hours.Value); hoursLbl.Text = "+" + _st.Tropo.Hours + " h"; Redraw(); } };
        _st.Tropo.HoursChanged += () => Dispatcher.UIThread.Post(() => { if ((int)hours.Value != _st.Tropo.Hours) hours.Value = _st.Tropo.Hours; hoursLbl.Text = "+" + _st.Tropo.Hours + " h"; Redraw(); });
        p.Children.Add(Indent(new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Label("Ora", 11, false, Ui.Th.Muted), hours, hoursLbl } }));

        p.Children.Add(Ui.Check("Quadrati (LoTW + log)", _st.LayerLotw, v => { _st.LayerLotw = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _st.Rebuild(); }, "Arancio = lavorato, verde = LoTW, blu = QSL, grigio = confermato su tutte le bande 80-10 m (esclusi i 60 m)"));
        _lotwTag = new ComboBox { FontSize = 12, Width = 190, Margin = new Thickness(2) };
        FillLotwTags();
        _lotwTag.SelectionChanged += (_, _) => { if (_lotwTag.SelectedItem is ComboBoxItem it && it.Tag is string tag) { _st.LotwTag = tag; Rebuild(); } };
        p.Children.Add(Indent(_lotwTag));
        p.Children.Add(Indent(Ui.Check("Solo confermati", _st.LotwOnlyConfirmed, v => { _st.LotwOnlyConfirmed = v; Rebuild(); })));
        p.Children.Add(Indent(Ui.Check("Solo EME (PROP__MODE)", _st.LotwOnlyEme, v => { _st.LotwOnlyEme = v; Rebuild(); })));
        p.Children.Add(Indent(new WrapPanel
        {
            Children =
            {
                Ui.Button("Scarica da LoTW…", async () => { await new LotwWindow(_st).ShowDialog(this); FillLotwTags(); _st.Rebuild(); }),
                Ui.Button("Apri ADIF…", async () => await OpenAdif()),
            }
        }));

        p.Children.Add(Ui.Check("QSO dei log (QLog e altri)", _st.LayerQLog, v => { _st.LayerQLog = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.InvalidateVisual(); }, "Legge qlog.db e gli altri log scelti nelle Impostazioni (copie in sola lettura): quadratini verdi = LoTW, blu = QSL, arancio = lavorato"));
        p.Children.Add(Indent(Ui.Label((string.IsNullOrEmpty(_st.QLogPath) ? "qlog.db: posizione standard di QLog" : _st.QLogPath) + (StationLogs.Lines(_st.LogSources).Any() ? $" · altri log: {StationLogs.Lines(_st.LogSources).Count()}" : ""), 10, false, Ui.Th.Muted)));

        p.Children.Add(Ui.Section("Fonti degli spot"));
        p.Children.Add(Ui.Check("PSKReporter (MQTT)", _st.SrcPsk, v => { _st.SrcPsk = v; _st.SaveSettings(); _st.ApplySources(); }, "mqtt.pskreporter.info, più lo storico dell'ultima ora via HTTP"));
        p.Children.Add(Ui.Check("Reverse Beacon Network", _st.SrcRbn, v => { _st.SrcRbn = v; _st.SaveSettings(); _st.ApplySources(); }, "telnet.reversebeacon.net porte 7000 (CW/RTTY) e 7001 (FT8/FT4)"));
        p.Children.Add(Ui.Check("DM4X (cluster telnet)", _st.SrcDm4x, v => { _st.SrcDm4x = v; _st.SaveSettings(); _st.ApplySources(); }, "dm4x.ddns.net:8500, spot PSKReporter in forma di cluster"));
        p.Children.Add(Ui.Check("DXMAPS (2° cluster)", _st.SrcCl2, v => { _st.SrcCl2 = v; _st.SaveSettings(); _st.ApplySources(); }, "dxmaps.com:7300 (EA6VQ)"));
        p.Children.Add(Indent(Ui.Check("Rete skimmer", _st.Cl2Skimmer, v => _st.SetSkimmer(v), "Invia set/skimmer (o set/noskimmer) al secondo cluster")));
        p.Children.Add(Ui.Check("Decodifiche UDP (WSJT-X/MSHV)", _st.UdpEnabled, v => { _st.UdpEnabled = v; _st.SaveSettings(); _st.ApplySources(); }, "Porta e inoltro UDP in Impostazioni"));

        p.Children.Add(Ui.Section("Tema"));
        p.Children.Add(Ui.Combo(new[] { "Chiaro (YA-NEC)", "Notte" }, _st.ThemeKey == "notte" ? 1 : 0, i => { _st.ThemeKey = i == 1 ? "notte" : "chiaro"; _map.MapTheme = YaGt.Core.Theme.Get(_st.ThemeKey); _propView?.SetTheme(_map.MapTheme); _tropoView?.SetTheme(_map.MapTheme); Redraw(); }, 170));
        return p;
    }

    static Control Indent(Control c) { c.Margin = new Thickness(22, 0, 0, 2); return c; }

    static Slider Slider(int value, Action<int> changed)
    {
        var s = new Slider { Minimum = 10, Maximum = 100, Value = value, Width = 90, Margin = new Thickness(6, -6, 0, -6) };
        ToolTip.SetTip(s, "Opacità");
        s.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) changed((int)s.Value); };
        return s;
    }

    void FillLotwTags()
    {
        var keep = _st.LotwTag;
        _lotwTag.Items.Clear();
        void Add(string tag, string title) { _lotwTag.Items.Add(new ComboBoxItem { Content = L.T(title), Tag = tag }); }
        Add("BAND", "Banda scelta in alto"); Add("ALL", "Tutte le bande"); Add("G:1", "HF 80-10 m"); Add("G:2", "VHF 6 m-1,25 m"); Add("G:3", "UHF e oltre");
        foreach (var b in _st.Lotw.BandsPresent(_st.LogQsos())) Add("B:" + b, b);
        var idx = _lotwTag.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == keep);
        _lotwTag.SelectedIndex = idx >= 0 ? idx : 0;
    }

    async Task OpenAdif()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("Apri file ADIF del log"), AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("ADIF") { Patterns = new[] { "*.adi", "*.adif", "*.ADI" } }, FilePickerFileTypes.All },
        });
        foreach (var f in files)
        {
            var path = f.TryGetLocalPath();
            if (path == null) continue;
            try { _st.Lotw.Merge(File.ReadAllBytes(path), false, Path.GetFileName(path)); } catch (Exception ex) { _status.Text = "ADIF: " + ex.Message; }
        }
        FillLotwTags();
        _st.Rebuild();
    }

    // ------------------------------------------------------------------ prova automatica (GitHub): giro dei livelli con fotografie

    void StartTour()
    {
        var env = Environment.GetEnvironmentVariable("YAGT_TOUR");
        if (string.IsNullOrEmpty(env) || !int.TryParse(env, out var sec) || sec <= 0) return;
        int step = 0;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        t.Tick += (_, _) =>
        {
            step++;
            switch (step)
            {
                case 1: _st.LayerKc2g = true; _st.LayerAurora = true; _st.RefreshNow(); break;
                case 2: _st.Proj = ProjKind.Azimuthal; break;
                case 3: _st.LayerPaths = true; break;
                case 4: _st.Proj = ProjKind.Mercator; _st.LayerLotw = true; _st.Rebuild(); break;
                // linguetta Propagazione verso il Nord America, Yagi 3 elementi, poi la finestra delle antenne per banda
                case 5: _st.Prop.AntModel = YaGt.Core.Prop.AntModels.Yagi2 + 1; _st.Prop.AntHeight = 15; _st.PropLoc = "FN31"; _tabs.SelectedIndex = 1; _st.RequestProp(true); break;
                case 6: _tourWin = _propView.TourBandDialog(); break;
                // mappa con la copertura VOACAP dei 20 m
                case 7: try { _tourWin?.Close(); } catch { } _tabs.SelectedIndex = 0; _st.LayerLotw = false; _st.BandFilter = "20m"; _st.LayerCoverage = true; _st.Rebuild(); _st.RequestCoverage(); break;
                default: t.Stop(); break;
            }
            _map.InvalidateVisual();
        };
        t.Start();
    }
}
