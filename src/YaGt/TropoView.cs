using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YaGt.Core.Tropo;

namespace YaGt.Core.Gui;

/// <summary>
/// [Claude] Linguetta «Tropo» (idea di IC8FAX), come la linguetta Previsioni di LIVETROPOVHF: mappa con la previsione tropo
/// propria (GFS), le mappe Hepburn e F5LEN e gli spot da 144 MHz in su; percorso verso il corrispondente (clic sulla mappa),
/// andamento lungo il percorso nelle prossime 72 ore e calcolo del segnale con il motore di LIVETROPOVHF.
/// </summary>
public sealed class TropoView : DockPanel
{
    readonly AppState _st;
    readonly ComboBox _band;
    readonly TextBox _rx;
    readonly StackPanel _out;
    readonly TextBlock _status, _hover, _hoursLbl;
    readonly Slider _hours;
    readonly MapControl _map;
    CancellationTokenSource _cts;
    readonly Dictionary<string, TextBox> _box = new Dictionary<string, TextBox>();

    double Num(string key, double def)
    {
        if (!_box.TryGetValue(key, out var tb)) return def;
        return double.TryParse((tb.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
    }

    public TropoView(AppState st)
    {
        _st = st;
        var S = st.S;
        TextBlock Lb(string t) { var l = Ui.Label(t, 12); l.Margin = new Thickness(8, 0, 3, 0); l.VerticalAlignment = VerticalAlignment.Center; return l; }
        TextBox Box(string key, string def, double w, string tip = null)
        {
            var b = new TextBox { Text = S.Get(key, def), Width = w, FontSize = 12, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            b.LostFocus += (_, _) => { S.Set(key, (b.Text ?? "").Trim()); st.SaveSettings(); };
            if (tip != null) ToolTip.SetTip(b, tip);
            _box[key] = b;
            return b;
        }

        // --- corrispondente, banda, ora
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 6, 6, 0) };
        bar.Children.Add(Lb("Corrispondente"));
        _rx = Box("tropo_rx_loc", "", 100, "Locatore del corrispondente (4, 6, 8 o 10 caratteri; con 8-10 caratteri il suolo viene dal terreno a 30 m)");
        _rx.Watermark = L.T("locatore");
        _rx.LostFocus += (_, _) => UpdateRx();
        bar.Children.Add(_rx);
        bar.Children.Add(Ui.Button("Dalla stazione cliccata", () =>
        {
            if (!_st.SelPos.HasValue) { _status.Text = L.T("Fai clic su un fumetto della mappa, poi torna qui."); return; }
            var p = _st.SelPos.Value;
            SetRx(LocatorX.To10(p.Lat, p.Lon).Substring(0, 6), _st.SelCall);
        }));
        bar.Children.Add(Lb("Banda"));
        _band = Ui.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); _map?.InvalidateVisual(); }, 105);
        bar.Children.Add(_band);
        bar.Children.Add(Lb("Ora"));
        _hours = new Slider { Minimum = 0, Maximum = 72, TickFrequency = 3, IsSnapToTickEnabled = true, Value = _st.Tropo.Hours, Width = 170, Margin = new Thickness(4, -6, 0, -6), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_hours, L.T("Ora della previsione tropo: da adesso fino a 3 giorni avanti, a passi di 3 ore."));
        _hours.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) _st.Tropo.SetHours((int)_hours.Value); };
        bar.Children.Add(_hours);
        _hoursLbl = Lb("");
        bar.Children.Add(_hoursLbl);

        // --- livelli della mappa e zona
        var bar1 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 0) };
        bar1.Children.Add(Ui.Check("Previsione propria (GFS)", st.TropoTabOwn, v => { st.TropoTabOwn = v; st.SaveSettings(); st.TickTropo(); Sync(); }));
        bar1.Children.Add(Ui.Check("Mappe Hepburn e F5LEN", st.TropoTabExt, v => { st.TropoTabExt = v; st.SaveSettings(); st.TickTropo(); Sync(); }));
        bar1.Children.Add(Ui.Check("Spot da 144 MHz in su (cluster)", st.TropoTabSpots, v => { st.TropoTabSpots = v; st.SaveSettings(); Sync(); }));
        bar1.Children.Add(Ui.Check("Griglia Maidenhead", st.TropoTabGrid, v => { st.TropoTabGrid = v; st.SaveSettings(); Sync(); }));
        bar1.Children.Add(Ui.Button("Calcola la zona visibile", ZoneVisible));
        bar1.Children.Add(Ui.Button("Zona attorno a me", () =>
        {
            if (Locator.TryToLatLon(_st.MyLoc, out var home)) _st.Tropo.ResetArea(home);
            _map.Renderer.RequestTropoFit(); _map.InvalidateVisual();
        }));
        bar1.Children.Add(Ui.Button("Vista della zona", () => _map.ResetView()));

        // --- le due stazioni
        var bar2 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 0) };
        bar2.Children.Add(Ui.Label("Io", 12, true));
        bar2.Children.Add(Lb("antenna dal suolo (m)")); bar2.Children.Add(Box("tropo_tx_agl", "10", 46));
        bar2.Children.Add(Lb("boom yagi (m)")); bar2.Children.Add(Box("tropo_tx_boom", "2", 46, "Lunghezza del boom: il guadagno è quello delle yagi DL6WU di quella lunghezza"));
        bar2.Children.Add(Lb("cavo (dB)")); bar2.Children.Add(Box("tropo_tx_cable", "1", 46));
        bar2.Children.Add(Lb("potenza (W)")); bar2.Children.Add(Box("tropo_tx_w", "100", 56));
        bar2.Children.Add(Ui.Label("Corrispondente", 12, true));
        bar2.Children.Add(Lb("antenna dal suolo (m)")); bar2.Children.Add(Box("tropo_rx_agl", "10", 46));
        bar2.Children.Add(Lb("boom yagi (m)")); bar2.Children.Add(Box("tropo_rx_boom", "2", 46));
        bar2.Children.Add(Lb("cavo (dB)")); bar2.Children.Add(Box("tropo_rx_cable", "1", 46));
        bar2.Children.Add(Lb("cifra di rumore (dB)")); bar2.Children.Add(Box("tropo_rx_nf", "6", 46));
        var full = Ui.Check("Tutti i dettagli", S.GetBool("tropo_full", false), v => { S.SetBool("tropo_full", v); st.SaveSettings(); });
        bar2.Children.Add(full);
        bar2.Children.Add(Ui.Button("Calcola", () => Compute(full.IsChecked == true), true));
        bar2.Children.Add(Ui.Button("Stop", () => _cts?.Cancel()));

        _status = Ui.Label("", 11, false, Ui.Th.Muted);
        _status.Margin = new Thickness(10, 2, 10, 2);
        var top = new StackPanel { Children = { bar, bar1, bar2, _status } };
        DockPanel.SetDock(top, Avalonia.Controls.Dock.Top);
        Children.Add(top);

        _hover = Ui.Label("", 11, false, Ui.Th.Muted);
        _hover.Margin = new Thickness(10, 2, 10, 4);
        DockPanel.SetDock(_hover, Avalonia.Controls.Dock.Bottom);
        Children.Add(_hover);

        // --- mappa a sinistra, risultati a destra
        _map = new MapControl { State = st, MapTheme = YaGt.Core.Theme.Get(st.ThemeKey) };
        _map.Renderer.TropoMap = new MapRenderer.TropoMapOptions();
        _map.HoverChanged += t => _hover.Text = t;
        _map.PointClicked += ll => SetRx(LocatorX.To10(ll.Lat, ll.Lon).Substring(0, 6), "");
        _map.TimelineClicked += h => _st.Tropo.SetHours(h);
        var help = Ui.Label("Clic sulla mappa: sceglie il corrispondente. Rotella: zoom; trascina: sposta. La previsione propria copre la zona attorno alla tua stazione o quella calcolata con «Calcola la zona visibile». Il calcolo del segnale usa il motore di LIVETROPOVHF: profili verticali GFS lungo il percorso, terreno Copernicus GLO-30, diffrazione, troposcatter, condotti e rumore. La prima volta si scaricano i riquadri del terreno (15-30 MB l'uno): può volerci qualche minuto. Le previsioni sono indicazioni, non garanzie.", 11, false, Ui.Th.Muted);
        help.TextWrapping = TextWrapping.Wrap;
        _out = new StackPanel { Margin = new Thickness(10, 6, 10, 10), Spacing = 2 };
        _out.Children.Add(help);
        var right = new Border
        {
            BorderBrush = Ui.B(Ui.Th.Line), BorderThickness = new Thickness(1, 0, 0, 0),
            Child = new ScrollViewer { Content = _out, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }
        };
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,420") };
        body.Children.Add(_map);
        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        Children.Add(body);

        st.Tropo.Changed += () => Dispatcher.UIThread.Post(() => { _map.InvalidateVisual(); _hoursLbl.Text = HoursText(); });
        st.Tropo.HoursChanged += () => Dispatcher.UIThread.Post(() => { if ((int)_hours.Value != _st.Tropo.Hours) _hours.Value = _st.Tropo.Hours; _hoursLbl.Text = HoursText(); _map.InvalidateVisual(); });
        _hoursLbl.Text = HoursText();
        Sync();
        UpdateRx();
    }

    string HoursText() => string.Format(CultureInfo.InvariantCulture, "+{0} h · {1:dd/MM HH}:00 UTC", _st.Tropo.Hours, _st.Tropo.Time);

    void Sync()
    {
        var o = _map.Renderer.TropoMap;
        o.Own = _st.TropoTabOwn; o.Ext = _st.TropoTabExt; o.Spots = _st.TropoTabSpots; o.Grid = _st.TropoTabGrid;
        _map.InvalidateVisual();
    }

    void SetRx(string loc, string label)
    {
        _rx.Text = loc;
        _st.S.Set("tropo_rx_loc", loc); _st.SaveSettings();
        _map.Renderer.TropoMap.RxLabel = label ?? "";
        UpdateRx();
    }

    void UpdateRx()
    {
        var o = _map.Renderer.TropoMap;
        o.Rx = LocatorX.TryParse((_rx.Text ?? "").Trim(), out var p) ? new LatLon(p.Lat, p.Lon) : (LatLon?)null;
        _map.InvalidateVisual();
    }

    void ZoneVisible()
    {
        var pr = _map.Renderer.Proj;
        double h = Math.Max(50, pr.Height - MapRenderer.TimelineH);
        pr.ToWorld(0, 0, out var x0, out var y0);
        pr.ToWorld(pr.Width, h, out var x1, out var y1);
        if (!pr.Inverse(x0, y0, out var la2, out var lo1) || !pr.Inverse(x1, y1, out var la1, out var lo2)) return;
        if (lo2 < lo1) lo2 += 360;
        _st.Tropo.UpdateArea(la1, la2, lo1, lo2);
        _status.Text = L.T("Previsione propria: calcolo della zona visibile (al massimo 40° × 60°)…");
    }

    /// <summary>La linguetta è in vista: scarica la previsione per la mappa se serve.</summary>
    public void Shown() { _st.TropoTabVisible = true; _st.TickTropo(); _map.InvalidateVisual(); }

    public void SetTheme(Theme t) { _map.MapTheme = t; _map.InvalidateVisual(); }

    public void SyncBand() { if (_band.SelectedIndex != _st.Tropo.BandIndex) _band.SelectedIndex = _st.Tropo.BandIndex; _map.InvalidateVisual(); }

    void SetStatus(string s) => Dispatcher.UIThread.Post(() => _status.Text = s ?? "");

    void Compute(bool full)
    {
        _cts?.Cancel(); _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        UpdateRx();
        var a = new LinkInput
        {
            TxLoc = _st.MyLoc, RxLoc = (_rx.Text ?? "").Trim(), FreqMHz = _st.Tropo.FreqMHz, Utc = _st.Tropo.Time,
            TxAgl = Num("tropo_tx_agl", 10), TxBoom = Num("tropo_tx_boom", 2), TxCable = Num("tropo_tx_cable", 1), TxPowerW = Num("tropo_tx_w", 100),
            RxAgl = Num("tropo_rx_agl", 10), RxBoom = Num("tropo_rx_boom", 2), RxCable = Num("tropo_rx_cable", 1), RxNf = Num("tropo_rx_nf", 6),
        };
        _out.Children.Clear();
        _out.Children.Add(Ui.Label(L.T("Calcolo in corso…"), 12, true, Ui.Th.Muted));
        Task.Run(async () =>
        {
            try
            {
                var r = await LinkRun.Compute(a, _st.Tropo.Own, _st.Tropo.Http, SetStatus, full, ct);
                Dispatcher.UIThread.Post(() => Show(r.head, r.lines, r.error));
                SetStatus(r.error.Length == 0 ? L.T("Calcolo completato.") : "");
            }
            catch (OperationCanceledException) { SetStatus(L.T("Interrotto.")); Dispatcher.UIThread.Post(() => Show("", null, L.T("Calcolo interrotto."))); }
            catch (Exception ex) { SetStatus(L.T("Errore: ") + ex.Message); Dispatcher.UIThread.Post(() => Show("", null, L.T("Calcolo non riuscito: ") + ex.Message)); }
        });
    }

    void Show(string head, List<(string Label, string Value, FcTone Tone, bool Bold)> lines, string error)
    {
        _out.Children.Clear();
        if (!string.IsNullOrEmpty(error)) { var e = Ui.Label(error, 12, true, 0xFFC0392B); e.TextWrapping = TextWrapping.Wrap; _out.Children.Add(e); return; }
        var h = Ui.Label(head, 13, true, Ui.Th.Accent); h.TextWrapping = TextWrapping.Wrap;
        _out.Children.Add(h);
        foreach (var (label, value, tone, bold) in lines)
        {
            uint col = tone switch
            {
                FcTone.Accent => Ui.Th.Accent, FcTone.Ok => 0xFF1E8449, FcTone.Bad => 0xFFC0392B, FcTone.Warn => 0xFFD08A10, FcTone.Muted => Ui.Th.Muted, _ => Ui.Th.Text
            };
            if (label == "") { var n = Ui.Label(value, 11, false, col); n.TextWrapping = TextWrapping.Wrap; _out.Children.Add(n); continue; }
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*") };
            var l = Ui.Label(label, 11, false, Ui.Th.Muted); l.TextWrapping = TextWrapping.Wrap;
            var v = Ui.Label(value, 11, bold || tone == FcTone.Strong, col); v.TextWrapping = TextWrapping.Wrap;
            var tip = ForecastText.Tip(label);
            if (!string.IsNullOrEmpty(tip)) { ToolTip.SetTip(l, tip); ToolTip.SetTip(v, tip); }
            Grid.SetColumn(v, 1);
            row.Children.Add(l); row.Children.Add(v);
            _out.Children.Add(row);
        }
    }
}
