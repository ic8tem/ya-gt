using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using YaGt.Core.Tropo;

namespace YaGt.Core.Win7;

/// <summary>
/// [Claude] Linguetta «Tropo» per Windows 7 (idea di IC8FAX): calcolo del segnale tra la mia stazione e un corrispondente da
/// 144 MHz in su, con il motore della linguetta Previsioni di LIVETROPOVHF. Stessi comandi della versione Avalonia.
/// </summary>
public sealed class TropoPage : Panel
{
    readonly AppState _st;
    readonly ComboBox _band;
    readonly TextBox _rx;
    readonly FlowLayoutPanel _out;
    readonly Label _status;
    readonly CheckBox _full;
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
        bar.Controls.Add(_rx);
        bar.Controls.Add(W.Button("Dalla stazione cliccata", () =>
        {
            if (!_st.SelPos.HasValue) { _status.Text = L.T("Fai clic su un fumetto della mappa, poi torna qui."); return; }
            var p = _st.SelPos.Value;
            _rx.Text = LocatorX.To10(p.Lat, p.Lon).Substring(0, 6);
            S.Set("tropo_rx_loc", _rx.Text); _st.SaveSettings();
        }));
        bar.Controls.Add(W.Label("Banda"));
        _band = W.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); }, 95);
        bar.Controls.Add(_band);
        bar.Controls.Add(W.Label("Ora: quella della mappa tropo (cursore «Ora»)"));

        var bar2 = Bar();
        bar2.Controls.Add(W.Label("Io", true));
        bar2.Controls.Add(W.Label("antenna dal suolo (m)")); bar2.Controls.Add(Box("tropo_tx_agl", "10", 40));
        bar2.Controls.Add(W.Label("boom yagi (m)")); bar2.Controls.Add(Box("tropo_tx_boom", "2", 40, "Lunghezza del boom: il guadagno è quello delle yagi DL6WU di quella lunghezza"));
        bar2.Controls.Add(W.Label("cavo (dB)")); bar2.Controls.Add(Box("tropo_tx_cable", "1", 40));
        bar2.Controls.Add(W.Label("potenza (W)")); bar2.Controls.Add(Box("tropo_tx_w", "100", 50));

        var bar3 = Bar();
        bar3.Controls.Add(W.Label("Corrispondente", true));
        bar3.Controls.Add(W.Label("antenna dal suolo (m)")); bar3.Controls.Add(Box("tropo_rx_agl", "10", 40));
        bar3.Controls.Add(W.Label("boom yagi (m)")); bar3.Controls.Add(Box("tropo_rx_boom", "2", 40));
        bar3.Controls.Add(W.Label("cavo (dB)")); bar3.Controls.Add(Box("tropo_rx_cable", "1", 40));
        bar3.Controls.Add(W.Label("cifra di rumore (dB)")); bar3.Controls.Add(Box("tropo_rx_nf", "6", 40));
        _full = W.Check("Tutti i dettagli", S.GetBool("tropo_full", false), v => { S.SetBool("tropo_full", v); st.SaveSettings(); });
        bar3.Controls.Add(_full);
        bar3.Controls.Add(W.Button("Calcola", () => Compute(_full.Checked), true));
        bar3.Controls.Add(W.Button("Stop", () => _cts?.Cancel()));

        var help = W.Label("Calcolo del segnale tra la mia stazione e il corrispondente con il motore di LIVETROPOVHF: profili verticali GFS lungo il percorso, terreno Copernicus GLO-30, diffrazione, troposcatter, condotti e rumore. La prima volta si scaricano i riquadri del terreno (15-30 MB l'uno): può volerci qualche minuto. Le previsioni sono indicazioni, non garanzie.", false, W.Th.Muted);
        help.Dock = DockStyle.Top; help.AutoSize = true; help.MaximumSize = new Size(1100, 0); help.Padding = new Padding(8, 4, 8, 4);
        _status = W.Label("", false, W.Th.Muted);
        _status.Dock = DockStyle.Top; _status.AutoSize = true; _status.Padding = new Padding(8, 2, 8, 4);
        _out = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10, 6, 10, 10), BackColor = W.C(W.Th.Page) };

        Controls.Add(_out);
        Controls.Add(_status);
        Controls.Add(help);
        Controls.Add(bar3);
        Controls.Add(bar2);
        Controls.Add(bar);
        W.Translate(this);
    }

    public void SyncBand() { if (_band.SelectedIndex != _st.Tropo.BandIndex) _band.SelectedIndex = _st.Tropo.BandIndex; }

    void SetStatus(string s) { try { BeginInvoke((Action)(() => _status.Text = s ?? "")); } catch { } }

    void Compute(bool full)
    {
        _cts?.Cancel(); _cts = new CancellationTokenSource();
        var ct = _cts.Token;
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
        if (!string.IsNullOrEmpty(error)) { _out.Controls.Add(W.Label(error, true, 0xFFC0392B)); _out.ResumeLayout(); return; }
        var h = W.Label(head, true, W.Th.Accent); h.Font = W.MakeFont(12, FontStyle.Bold);
        _out.Controls.Add(h);
        foreach (var (label, value, tone, bold) in lines)
        {
            uint col = tone == FcTone.Accent ? W.Th.Accent : tone == FcTone.Ok ? 0xFF1E8449 : tone == FcTone.Bad ? 0xFFC0392B : tone == FcTone.Warn ? 0xFFD08A10 : tone == FcTone.Muted ? W.Th.Muted : W.Th.Text;
            if (label == "") { var n = W.Label(value, false, col); n.MaximumSize = new Size(1000, 0); _out.Controls.Add(n); continue; }
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var l = W.Label(label, false, W.Th.Muted, 260);
            var v = W.Label(value, bold || tone == FcTone.Strong, col);
            v.MaximumSize = new Size(760, 0);
            var tip = ForecastText.Tip(label);
            if (!string.IsNullOrEmpty(tip)) { _tips.SetToolTip(l, tip); _tips.SetToolTip(v, tip); }
            row.Controls.Add(l); row.Controls.Add(v);
            _out.Controls.Add(row);
        }
        _out.ResumeLayout();
    }
}
