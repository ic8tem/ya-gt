using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using YaGt.Core.Tropo;

namespace YaGt.Core.Win7;

/// <summary>
/// [Claude] Linguetta «Tropo» per Windows 7 (idea di IC8FAX), come la linguetta Previsioni di LIVETROPOVHF: mappa con la
/// previsione tropo propria, Hepburn/F5LEN e spot; percorso verso il corrispondente (clic sulla mappa), andamento nelle
/// prossime 72 ore e calcolo del segnale. Stessi comandi della versione Avalonia.
/// </summary>
public sealed class TropoPage : Panel
{
    readonly AppState _st;
    readonly ComboBox _band;
    readonly TextBox _rx;
    readonly FlowLayoutPanel _out;
    readonly Label _status, _hover, _hoursLbl;
    readonly TrackBar _hours;
    readonly CheckBox _full;
    readonly MapPanel _map;
    readonly ToolTip _tips = new ToolTip();
    readonly Dictionary<string, TextBox> _box = new Dictionary<string, TextBox>();
    CancellationTokenSource _cts;

    double Num(string key, double def)
    {
        if (!_box.TryGetValue(key, out var tb)) return def;
        return double.TryParse((tb.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
    }

    public TropoPage(AppState st)
    {
        _st = st;
        var S = st.S;
        TextBox Box(string key, string def, int w, string tip = null)
        {
            var b = new TextBox { Text = S.Get(key, def), Width = w, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
            b.Leave += (_, _) => { S.Set(key, (b.Text ?? "").Trim()); st.SaveSettings(); };
            if (tip != null) _tips.SetToolTip(b, L.T(tip));
            _box[key] = b;
            return b;
        }
        FlowLayoutPanel Bar() => new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = W.C(W.Th.Bar), Padding = new Padding(4, 2, 4, 2) };

        var bar = Bar();
        bar.Controls.Add(W.Label("Corrispondente"));
        _rx = Box("tropo_rx_loc", "", 90, "Locatore del corrispondente (4, 6, 8 o 10 caratteri; con 8-10 caratteri il suolo viene dal terreno a 30 m)");
        _rx.Leave += (_, _) => UpdateRx();
        bar.Controls.Add(_rx);
        bar.Controls.Add(W.Button("Dalla stazione cliccata", () =>
        {
            if (!_st.SelPos.HasValue) { _status.Text = L.T("Fai clic su un fumetto della mappa, poi torna qui."); return; }
            var p = _st.SelPos.Value;
            SetRx(LocatorX.To10(p.Lat, p.Lon).Substring(0, 6), _st.SelCall);
        }));
        bar.Controls.Add(W.Label("Banda"));
        _band = W.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); _map?.Invalidate(); }, 95);
        bar.Controls.Add(_band);
        bar.Controls.Add(W.Label("Ora"));
        _hours = new TrackBar { Minimum = 0, Maximum = 24, TickFrequency = 1, Value = Math.Max(0, Math.Min(24, _st.Tropo.Hours / 3)), Width = 170, Height = 30, AutoSize = false };
        W.GuardWheel(_hours);
        _tips.SetToolTip(_hours, L.T("Ora della previsione tropo: da adesso fino a 3 giorni avanti, a passi di 3 ore."));
        _hours.ValueChanged += (_, _) => _st.Tropo.SetHours(_hours.Value * 3);
        bar.Controls.Add(_hours);
        _hoursLbl = W.Label("");
        bar.Controls.Add(_hoursLbl);

        var bar1 = Bar();
        bar1.Controls.Add(W.Check("Previsione propria (GFS)", st.TropoTabOwn, v => { st.TropoTabOwn = v; st.SaveSettings(); st.TickTropo(); Sync(); }));
        bar1.Controls.Add(W.Check("Mappe Hepburn e F5LEN", st.TropoTabExt, v => { st.TropoTabExt = v; st.SaveSettings(); st.TickTropo(); Sync(); }));
        bar1.Controls.Add(W.Check("Spot da 144 MHz in su (cluster)", st.TropoTabSpots, v => { st.TropoTabSpots = v; st.SaveSettings(); Sync(); }));
        bar1.Controls.Add(W.Check("Griglia Maidenhead", st.TropoTabGrid, v => { st.TropoTabGrid = v; st.SaveSettings(); Sync(); }));
        bar1.Controls.Add(W.Button("Calcola la zona visibile", ZoneVisible));
        bar1.Controls.Add(W.Button("Zona attorno a me", () =>
        {
            if (Locator.TryToLatLon(_st.MyLoc, out var home)) _st.Tropo.ResetArea(home);
            _map.Renderer.RequestTropoFit(); _map.Invalidate();
        }));
        bar1.Controls.Add(W.Button("Vista della zona", () => _map.ResetView()));

        var bar2 = Bar();
        bar2.Controls.Add(W.Label("Io", true));
        bar2.Controls.Add(W.Label("antenna dal suolo (m)")); bar2.Controls.Add(Box("tropo_tx_agl", "10", 40));
        bar2.Controls.Add(W.Label("boom yagi (m)")); bar2.Controls.Add(Box("tropo_tx_boom", "2", 40, "Lunghezza del boom: il guadagno è quello delle yagi DL6WU di quella lunghezza"));
        bar2.Controls.Add(W.Label("cavo (dB)")); bar2.Controls.Add(Box("tropo_tx_cable", "1", 40));
        bar2.Controls.Add(W.Label("potenza (W)")); bar2.Controls.Add(Box("tropo_tx_w", "100", 50));
        bar2.Controls.Add(W.Label("Corrispondente", true));
        bar2.Controls.Add(W.Label("antenna dal suolo (m)")); bar2.Controls.Add(Box("tropo_rx_agl", "10", 40));
        bar2.Controls.Add(W.Label("boom yagi (m)")); bar2.Controls.Add(Box("tropo_rx_boom", "2", 40));
        bar2.Controls.Add(W.Label("cavo (dB)")); bar2.Controls.Add(Box("tropo_rx_cable", "1", 40));
        bar2.Controls.Add(W.Label("cifra di rumore (dB)")); bar2.Controls.Add(Box("tropo_rx_nf", "6", 40));
        _full = W.Check("Tutti i dettagli", S.GetBool("tropo_full", false), v => { S.SetBool("tropo_full", v); st.SaveSettings(); });
        bar2.Controls.Add(_full);
        bar2.Controls.Add(W.Button("Calcola", () => Compute(_full.Checked), true));
        bar2.Controls.Add(W.Button("Stop", () => _cts?.Cancel()));

        _status = W.Label("", false, W.Th.Muted);
        _status.Dock = DockStyle.Top; _status.AutoSize = true; _status.Padding = new Padding(8, 2, 8, 2);
        _hover = W.Label("", false, W.Th.Muted);
        _hover.Dock = DockStyle.Bottom; _hover.AutoSize = true; _hover.Padding = new Padding(8, 2, 8, 4);

        _out = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 430, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10, 6, 10, 10), BackColor = W.C(W.Th.Page) };
        var help = W.Label("Clic sulla mappa: sceglie il corrispondente. Rotella: zoom; trascina: sposta. La previsione propria copre la zona attorno alla tua stazione o quella calcolata con «Calcola la zona visibile». Il calcolo del segnale usa il motore di LIVETROPOVHF: profili verticali GFS lungo il percorso, terreno Copernicus GLO-30, diffrazione, troposcatter, condotti e rumore. La prima volta si scaricano i riquadri del terreno (15-30 MB l'uno): può volerci qualche minuto. Le previsioni sono indicazioni, non garanzie.", false, W.Th.Muted);
        help.AutoSize = true; help.MaximumSize = new Size(400, 0);
        _out.Controls.Add(help);

        _map = new MapPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill };
        _map.Renderer.TropoMap = new MapRenderer.TropoMapOptions();
        _map.HoverChanged += t => _hover.Text = t;
        _map.PointClicked += ll => SetRx(LocatorX.To10(ll.Lat, ll.Lon).Substring(0, 6), "");
        _map.TimelineClicked += h => _st.Tropo.SetHours(h);

        Controls.Add(_map);
        Controls.Add(_out);
        Controls.Add(_hover);
        Controls.Add(_status);
        Controls.Add(bar2);
        Controls.Add(bar1);
        Controls.Add(bar);
        W.Translate(this);

        st.Tropo.Changed += () => { try { BeginInvoke((Action)(() => { _map.Invalidate(); _hoursLbl.Text = HoursText(); })); } catch { } };
        st.Tropo.HoursChanged += () => { try { BeginInvoke((Action)(() => { if (_hours.Value != _st.Tropo.Hours / 3) _hours.Value = _st.Tropo.Hours / 3; _hoursLbl.Text = HoursText(); _map.Invalidate(); })); } catch { } };
        _hoursLbl.Text = HoursText();
        Sync();
        UpdateRx();
    }

    string HoursText() => string.Format(CultureInfo.InvariantCulture, "+{0} h · {1:dd/MM HH}:00 UTC", _st.Tropo.Hours, _st.Tropo.Time);

    void Sync()
    {
        var o = _map.Renderer.TropoMap;
        o.Own = _st.TropoTabOwn; o.Ext = _st.TropoTabExt; o.Spots = _st.TropoTabSpots; o.Grid = _st.TropoTabGrid;
        _map.Invalidate();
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
        _map.Invalidate();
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

    public void Shown() { _st.TropoTabVisible = true; _st.TickTropo(); _map.Invalidate(); }

    public void SetTheme(Theme t) { _map.Theme = t; _map.Invalidate(); }

    public void SyncBand() { if (_band.SelectedIndex != _st.Tropo.BandIndex) _band.SelectedIndex = _st.Tropo.BandIndex; _map.Invalidate(); }

    void SetStatus(string s) { try { BeginInvoke((Action)(() => _status.Text = s ?? "")); } catch { } }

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
        _out.Controls.Clear();
        _out.Controls.Add(W.Label(L.T("Calcolo in corso…"), true, W.Th.Muted));
        Task.Run(async () =>
        {
            try
            {
                var r = await LinkRun.Compute(a, _st.Tropo.Own, _st.Tropo.Http, SetStatus, full, ct);
                BeginInvoke((Action)(() => Show(r.head, r.lines, r.error)));
                SetStatus(r.error.Length == 0 ? L.T("Calcolo completato.") : "");
            }
            catch (OperationCanceledException) { SetStatus(L.T("Interrotto.")); try { BeginInvoke((Action)(() => Show("", null, L.T("Calcolo interrotto.")))); } catch { } }
            catch (Exception ex) { SetStatus(L.T("Errore: ") + ex.Message); try { BeginInvoke((Action)(() => Show("", null, L.T("Calcolo non riuscito: ") + ex.Message))); } catch { } }
        });
    }

    void Show(string head, List<(string Label, string Value, FcTone Tone, bool Bold)> lines, string error)
    {
        _out.SuspendLayout();
        _out.Controls.Clear();
        if (!string.IsNullOrEmpty(error)) { var e = W.Label(error, true, 0xFFC0392B); e.MaximumSize = new Size(400, 0); _out.Controls.Add(e); _out.ResumeLayout(); return; }
        var h = W.Label(head, true, W.Th.Accent); h.Font = W.MakeFont(11, FontStyle.Bold); h.MaximumSize = new Size(400, 0);
        _out.Controls.Add(h);
        foreach (var (label, value, tone, bold) in lines)
        {
            uint col = tone == FcTone.Accent ? W.Th.Accent : tone == FcTone.Ok ? 0xFF1E8449 : tone == FcTone.Bad ? 0xFFC0392B : tone == FcTone.Warn ? 0xFFD08A10 : tone == FcTone.Muted ? W.Th.Muted : W.Th.Text;
            if (label == "") { var n = W.Label(value, false, col); n.MaximumSize = new Size(400, 0); _out.Controls.Add(n); continue; }
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var l = W.Label(label, false, W.Th.Muted); l.AutoSize = true; l.MaximumSize = new Size(150, 0); l.MinimumSize = new Size(150, 0);
            var v = W.Label(value, bold || tone == FcTone.Strong, col);
            v.MaximumSize = new Size(240, 0);
            var tip = ForecastText.Tip(label);
            if (!string.IsNullOrEmpty(tip)) { _tips.SetToolTip(l, tip); _tips.SetToolTip(v, tip); }
            row.Controls.Add(l); row.Controls.Add(v);
            _out.Controls.Add(row);
        }
        _out.ResumeLayout();
    }
}
