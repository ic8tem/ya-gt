using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YaGt.Core.Tropo;

namespace YaGt.Core.Gui;

/// <summary>
/// [Claude] Linguetta «Tropo» (idea di IC8FAX): calcolo del segnale tra la mia stazione e un corrispondente da 144 MHz in su,
/// con lo stesso motore della linguetta Previsioni di LIVETROPOVHF (profili GFS, terreno Copernicus GLO-30, condotti, troposcatter).
/// </summary>
public sealed class TropoView : DockPanel
{
    readonly AppState _st;
    readonly ComboBox _band;
    readonly TextBox _rx;
    readonly StackPanel _out;
    readonly TextBlock _status;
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
        TextBlock Lb(string t) { var l = Ui.Label(t, 12); l.Margin = new Thickness(8, 0, 3, 0); return l; }
        TextBox Box(string key, string def, double w, string tip = null)
        {
            var b = new TextBox { Text = S.Get(key, def), Width = w, FontSize = 12, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            b.LostFocus += (_, _) => { S.Set(key, (b.Text ?? "").Trim()); st.SaveSettings(); };
            if (tip != null) ToolTip.SetTip(b, tip);
            _box[key] = b;
            return b;
        }

        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 6, 6, 0) };
        bar.Children.Add(Lb("Corrispondente"));
        _rx = Box("tropo_rx_loc", "", 100, "Locatore del corrispondente (4, 6, 8 o 10 caratteri; con 8-10 caratteri il suolo viene dal terreno a 30 m)");
        _rx.Watermark = L.T("locatore");
        bar.Children.Add(_rx);
        bar.Children.Add(Ui.Button("Dalla stazione cliccata", () =>
        {
            if (!_st.SelPos.HasValue) { _status.Text = L.T("Fai clic su un fumetto della mappa, poi torna qui."); return; }
            var p = _st.SelPos.Value;
            _rx.Text = LocatorX.To10(p.Lat, p.Lon).Substring(0, 6);
            S.Set("tropo_rx_loc", _rx.Text); _st.SaveSettings();
        }));
        bar.Children.Add(Lb("Banda"));
        _band = Ui.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); }, 105);
        bar.Children.Add(_band);
        bar.Children.Add(Lb("Ora: quella della mappa tropo (cursore «Ora»)"));

        var bar2 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 0) };
        bar2.Children.Add(Ui.Label("Io", 12, true));
        bar2.Children.Add(Lb("antenna dal suolo (m)")); bar2.Children.Add(Box("tropo_tx_agl", "10", 46));
        bar2.Children.Add(Lb("boom yagi (m)")); bar2.Children.Add(Box("tropo_tx_boom", "2", 46, "Lunghezza del boom: il guadagno è quello delle yagi DL6WU di quella lunghezza"));
        bar2.Children.Add(Lb("cavo (dB)")); bar2.Children.Add(Box("tropo_tx_cable", "1", 46));
        bar2.Children.Add(Lb("potenza (W)")); bar2.Children.Add(Box("tropo_tx_w", "100", 56));
        var bar3 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 0) };
        bar3.Children.Add(Ui.Label("Corrispondente", 12, true));
        bar3.Children.Add(Lb("antenna dal suolo (m)")); bar3.Children.Add(Box("tropo_rx_agl", "10", 46));
        bar3.Children.Add(Lb("boom yagi (m)")); bar3.Children.Add(Box("tropo_rx_boom", "2", 46));
        bar3.Children.Add(Lb("cavo (dB)")); bar3.Children.Add(Box("tropo_rx_cable", "1", 46));
        bar3.Children.Add(Lb("cifra di rumore (dB)")); bar3.Children.Add(Box("tropo_rx_nf", "6", 46));
        var full = Ui.Check("Tutti i dettagli", S.GetBool("tropo_full", false), v => { S.SetBool("tropo_full", v); st.SaveSettings(); });
        bar3.Children.Add(full);
        bar3.Children.Add(Ui.Button("Calcola", () => Compute(full.IsChecked == true), true));
        bar3.Children.Add(Ui.Button("Stop", () => _cts?.Cancel()));

        _status = Ui.Label("", 11, false, Ui.Th.Muted);
        _status.Margin = new Thickness(10, 4, 10, 4);
        var help = Ui.Label("Calcolo del segnale tra la mia stazione e il corrispondente con il motore di LIVETROPOVHF: profili verticali GFS lungo il percorso, terreno Copernicus GLO-30, diffrazione, troposcatter, condotti e rumore. La prima volta si scaricano i riquadri del terreno (15-30 MB l'uno): può volerci qualche minuto. Le previsioni sono indicazioni, non garanzie.", 11, false, Ui.Th.Muted);
        help.Margin = new Thickness(10, 4, 10, 4);
        var top = new StackPanel { Children = { bar, bar2, bar3, help, _status } };
        DockPanel.SetDock(top, Avalonia.Controls.Dock.Top);
        Children.Add(top);
        _out = new StackPanel { Margin = new Thickness(12, 6, 12, 12), Spacing = 2 };
        Children.Add(new ScrollViewer { Content = _out });
    }

    public void SyncBand() { if (_band.SelectedIndex != _st.Tropo.BandIndex) _band.SelectedIndex = _st.Tropo.BandIndex; }

    void SetStatus(string s) => Dispatcher.UIThread.Post(() => _status.Text = s ?? "");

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
        if (!string.IsNullOrEmpty(error)) { _out.Children.Add(Ui.Label(error, 12, true, 0xFFC0392B)); return; }
        _out.Children.Add(Ui.Label(head, 14, true, Ui.Th.Accent));
        foreach (var (label, value, tone, bold) in lines)
        {
            uint col = tone switch
            {
                FcTone.Accent => Ui.Th.Accent, FcTone.Ok => 0xFF1E8449, FcTone.Bad => 0xFFC0392B, FcTone.Warn => 0xFFD08A10, FcTone.Muted => Ui.Th.Muted, _ => Ui.Th.Text
            };
            if (label == "") { _out.Children.Add(Ui.Label(value, 11, false, col)); continue; }
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*") };
            var l = Ui.Label(label, 12, false, Ui.Th.Muted);
            var v = Ui.Label(value, 12, bold || tone == FcTone.Strong, col);
            var tip = ForecastText.Tip(label);
            if (!string.IsNullOrEmpty(tip)) { ToolTip.SetTip(l, tip); ToolTip.SetTip(v, tip); }
            Grid.SetColumn(v, 1);
            row.Children.Add(l); row.Children.Add(v);
            _out.Children.Add(row);
        }
    }
}
