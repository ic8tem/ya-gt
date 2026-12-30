using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace YaGt.Core.Win7;

/// <summary>La mappa in WinForms (stesso disegno della versione Avalonia).</summary>
public sealed class MapPanel : Control
{
    public readonly MapRenderer Renderer = new MapRenderer();
    public AppState State;
    public Theme Theme = Theme.Get("chiaro");
    public event Action<string> HoverChanged;
    readonly ToolTip _tip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 15000 };
    Point _last;
    bool _drag;
    string _hover = "";

    /// <summary>Esito della richiesta di chiamata (doppio clic su un fumetto), da mostrare nella barra in basso.</summary>
    public event Action<string> CallRequested;
    readonly Timer _blink = new Timer { Interval = 500 };

    public MapPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        // i fumetti dei quadrati nuovi lampeggiano: si ridisegna ogni mezzo secondo solo se ce n'è qualcuno
        _blink.Tick += (_, _) => { if (Renderer.Blinking) Invalidate(); };
        _blink.Start();
    }

    HitArea CallHit(double x, double y)
    {
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Call != "" && Renderer.Hits[i].Contains(x, y)) return Renderer.Hits[i];
        return null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (State == null) return;
        try { Renderer.Render(new GdiCanvas(e.Graphics), State, Theme, ClientSize.Width, ClientSize.Height); }
        catch (Exception ex) { ErrorLog.Write("disegno della mappa", ex); }
    }

    public void ResetView()
    {
        Renderer.Proj.Width = ClientSize.Width; Renderer.Proj.Height = ClientSize.Height;
        if (Renderer.TropoMap != null) Renderer.RequestTropoFit(); else Renderer.Proj.Fit();
        Invalidate();
    }

    /// <summary>[Claude] Mappa della linguetta Tropo: clic su un punto (corrispondente) e sulla barra dell'andamento (ore).</summary>
    public event Action<LatLon> PointClicked;
    public event Action<int> TimelineClicked;

    bool WorldAt(double x, double y, out LatLon ll)
    {
        var p = Renderer.Proj;
        p.ToWorld(x, y, out var wx, out var wy);
        if (p.Kind == ProjKind.Mercator) wx = ((wx + 1) % 2 + 2) % 2 - 1;
        ll = default;
        if (!p.Inverse(wx, wy, out var lat, out var lon)) return false;
        ll = new LatLon(lat, lon);
        return true;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        var p = Renderer.Proj;
        bool first = p.Width < 10 || p.Width == 800 && p.Height == 600;
        p.Width = ClientSize.Width; p.Height = ClientSize.Height;
        if (first && ClientSize.Width > 10) p.Fit(); else p.Clamp();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Renderer.Proj.ZoomAt(e.X, e.Y, e.Delta > 0 ? 1.25 : 0.8);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var h = State != null ? CallHit(e.X, e.Y) : null;
        if (h != null) CallRequested?.Invoke(State.RequestCall(h.Call, h.Grid)); else ResetView();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left) { _drag = true; _last = e.Location; _down = e.Location; Capture = true; }
    }

    Point _down;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag && e.Button == MouseButtons.Left && Math.Abs(e.X - _down.X) < 4 && Math.Abs(e.Y - _down.Y) < 4 && State != null && Renderer.TropoMap != null)
        {
            var hrs = Renderer.TimelineHours(e.X, e.Y);
            if (hrs.HasValue) TimelineClicked?.Invoke(hrs.Value);
            else if (WorldAt(e.X, e.Y, out var ll)) PointClicked?.Invoke(ll);
        }
        else if (_drag && e.Button == MouseButtons.Left && Math.Abs(e.X - _down.X) < 4 && Math.Abs(e.Y - _down.Y) < 4 && State != null)
        {
            // clic senza trascinare: sul fumetto sceglie la stazione per la traiettoria SP/LP, fuori la toglie
            HitArea h = null;
            for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
                if (Renderer.Hits[i].Pos.HasValue && Renderer.Hits[i].Contains(e.X, e.Y)) { h = Renderer.Hits[i]; break; }
            State.SelCall = h?.Call ?? ""; State.SelPos = h?.Pos;
            Invalidate();
        }
        _drag = false; Capture = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag)
        {
            Renderer.Proj.Pan(e.X - _last.X, e.Y - _last.Y);
            _last = e.Location;
            Invalidate();
            return;
        }
        string text = ""; bool hit = false;
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Contains(e.X, e.Y)) { text = Renderer.Hits[i].Text; hit = true; break; }
        if (!hit && State != null && Renderer.TropoMap != null && WorldAt(e.X, e.Y, out var tl))
            text = Renderer.TropoPointText(State, tl.Lat, tl.Lon);
        else if (!hit && State != null)
        {
            var p = Renderer.Proj;
            p.ToWorld(e.X, e.Y, out var wx, out var wy);
            if (p.Kind == ProjKind.Mercator) wx = ((wx + 1) % 2 + 2) % 2 - 1;
            if (p.Inverse(wx, wy, out var lat, out var lon))
            {
                var ll = new LatLon(lat, lon);
                text = $"{Locator.FromLatLon(lat, lon)}  {lat:0.00}°, {lon:0.00}°  ·  {Geo.DistKm(State.Home, ll):N0} km, az {Geo.Azimuth(State.Home, ll):0}°";
            }
        }
        if (text != _hover)
        {
            _hover = text;
            if (hit) _tip.SetToolTip(this, text); else _tip.SetToolTip(this, null);
            HoverChanged?.Invoke(text);
        }
    }
}

/// <summary>Finestra di avvio: nominativo e locatore a 6 caratteri.</summary>
public sealed class StartForm : Form
{
    readonly AppState _st;
    readonly TextBox _call, _loc;
    readonly Label _err;

    public StartForm(AppState st)
    {
        _st = st;
        Text = "YA-GT — avvio";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(460, 290);
        BackColor = W.C(W.Th.Page);
        Font = W.Ui;

        var head = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = W.C(W.Th.Band) };
        head.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(12, 10, 44, 44) });
        head.Controls.Add(new Label { Text = "YA-GT", Font = W.MakeFont(15, FontStyle.Bold), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Location = new Point(64, 8) });
        head.Controls.Add(new Label { Text = "Spot, LoTW, QLog e decodifiche sulla mappa — di Costantino IC8TEM", ForeColor = W.C(W.Th.BandFg), AutoSize = true, Location = new Point(66, 38) });
        Controls.Add(head);

        Controls.Add(new Label { Text = "Nominativo", AutoSize = true, Location = new Point(18, 88) });
        _call = new TextBox { Text = st.MyCall != "" ? st.MyCall : "IC8TEM", Font = W.MakeFont(12), Location = new Point(190, 84), Width = 200, CharacterCasing = CharacterCasing.Upper, MaxLength = 16 };
        Controls.Add(_call);
        Controls.Add(new Label { Text = "Locatore (6 caratteri)", AutoSize = true, Location = new Point(18, 128) });
        _loc = new TextBox { Text = Locator.IsValid6(st.MyLoc) ? st.MyLoc : "JN70cn", Font = W.MakeFont(12), Location = new Point(190, 124), Width = 120, MaxLength = 6 };
        Controls.Add(_loc);
        Controls.Add(new Label { Text = "Il locatore fa da centro della mappa azimutale e serve a calcolare distanza e azimut di ogni spot.", ForeColor = W.C(W.Th.Muted), Location = new Point(18, 162), Size = new Size(420, 34) });
        _err = new Label { ForeColor = Color.Firebrick, Location = new Point(18, 198), Size = new Size(420, 20) };
        Controls.Add(_err);
        var ok = new Button { Text = "Avvia", Location = new Point(352, 240), Size = new Size(90, 30), BackColor = W.C(W.Th.Accent), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Text = "Esci", Location = new Point(254, 240), Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(ok); Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;
        W.Translate(this);
    }

    void Accept()
    {
        var call = _call.Text.Trim().ToUpperInvariant();
        var loc = _loc.Text.Trim();
        if (call.Length < 3 || !call.Any(char.IsDigit) || !call.Any(char.IsLetter) || call.Any(ch => !char.IsLetterOrDigit(ch) && ch != '/'))
        { _err.Text = L.T("Nominativo non valido."); return; }
        if (!Locator.IsValid6(loc)) { _err.Text = L.T("Il locatore deve avere 6 caratteri, es. JN70cn."); return; }
        _st.SetStation(call, loc);
        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>Finestra principale della versione Windows 7.</summary>
public sealed class MainForm : Form
{
    readonly AppState _st;
    readonly MapPanel _map;
    readonly Label _status, _conn, _hover, _clock;
    TabControl _tabs;
    Form _tourWin;
    readonly Timer _tick;
    readonly ToolTip _tips = new ToolTip();
    ComboBox _lotwTag;
    PropPage _prop;
    TropoPage _tropo;
    ComboBox _tropoBand;
    FlowLayoutPanel _left;
    List<string> _lotwTags = new List<string>();

    public MainForm(AppState st)
    {
        _st = st;
        Text = $"YA-GT {AppState.FullVersion} (Windows 7) — {st.MyCall} {st.MyLoc}";
        Icon = W.AppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1340, 740);
        MinimumSize = new Size(900, 560);
        BackColor = W.C(W.Th.Page);
        Font = W.Ui;
        if (Environment.GetEnvironmentVariable("YAGT_MAXIMIZED") == "1") WindowState = FormWindowState.Maximized;

        _map = new MapPanel { State = st, Theme = Theme.Get(st.ThemeKey), Dock = DockStyle.Fill };
        _status = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 18, ForeColor = W.C(W.Th.Muted) };
        _conn = new Label { AutoSize = false, Dock = DockStyle.Fill, Height = 18 };
        _clock = new Label { AutoSize = true, Dock = DockStyle.Right, Font = W.UiBold };
        _hover = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 18 };
        _map.HoverChanged += t => _hover.Text = t;
        _map.CallRequested += t => { _hover.Text = t; try { _tips.Show(t, _map, 20, 20, 4000); } catch { } };

        // la riga del mouse (locatore, coordinate, distanza) sta in cima alla barra, con margine sotto: non finisce sotto il bordo
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = W.C(W.Th.Bar), Padding = new Padding(8, 3, 8, 10) };
        var row1 = new Panel { Dock = DockStyle.Top, Height = 18 };
        var reconnect = W.Button("Riconnetti", () => st.ReconnectAll());
        reconnect.Dock = DockStyle.Right; reconnect.AutoSize = false; reconnect.Height = 18; reconnect.Width = (int)(90 * W.Factor); reconnect.Margin = new Padding(0);
        reconnect.Font = W.MakeFont(7.5f, FontStyle.Regular);
        _tips.SetToolTip(reconnect, L.T("Riapre subito i collegamenti con PSKReporter, RBN e i cluster (da soli si riprovano ogni 5 secondi)"));
        row1.Controls.Add(_conn); row1.Controls.Add(reconnect); row1.Controls.Add(_clock);
        bottom.Controls.Add(_status); bottom.Controls.Add(row1); bottom.Controls.Add(_hover);

        var left = _left = new FlowLayoutPanel { Dock = DockStyle.Left, Width = (int)(262 * W.Factor * 9 / 8), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = W.C(W.Th.Panel), Padding = new Padding(8, 4, 4, 8) };
        BuildLayers(left);

        // al centro due linguette: la mappa e la previsione di propagazione (sperimentale)
        _map.Dock = DockStyle.Fill;
        _prop = new PropPage(st, Theme.Get(st.ThemeKey)) { Dock = DockStyle.Fill };
        var tabs = _tabs = new TabControl { Dock = DockStyle.Fill, Font = W.Ui };
        var tMap = new TabPage("Mappa"); tMap.Controls.Add(_map);
        var tProp = new TabPage("Propagazione (sperimentale)"); tProp.Controls.Add(_prop);
        tabs.TabPages.Add(tMap); tabs.TabPages.Add(tProp);
        _tropo = new TropoPage(st) { Dock = DockStyle.Fill };
        var tTropo = new TabPage("Tropo"); tTropo.Controls.Add(_tropo);
        tabs.TabPages.Add(tTropo);
        tabs.SelectedIndexChanged += (_, _) =>
        {
            _prop.Active = tabs.SelectedIndex == 1; if (_prop.Active) st.RequestProp();
            st.TropoTabVisible = tabs.SelectedIndex == 2; if (st.TropoTabVisible) _tropo?.Shown();
        };
        Controls.Add(tabs);
        Controls.Add(left);
        Controls.Add(BuildToolbar());
        Controls.Add(bottom);
        W.Translate(this);

        st.Updated += () => { try { BeginInvoke((Action)(() => { _map.Invalidate(); _status.Text = st.StatusText(); })); } catch { } };
        st.Tropo.Changed += () => { try { BeginInvoke((Action)(() => _map.Invalidate())); } catch { } };
        st.ConnectionsChanged += () => { try { BeginInvoke((Action)(() => _conn.Text = st.ConnectionsText())); } catch { } };
        _tick = new Timer { Interval = 1000 };
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Shown += (_, _) =>
        {
            st.Start(); _conn.Text = st.ConnectionsText(); StartTour();
            if (!string.IsNullOrEmpty(st.UpdateMessage)) _hover.Text = "YA-GT " + st.UpdateMessage;
        };
        st.UdpProblems += r => { try { BeginInvoke((Action)(() => { using (var f = new UdpCheckForm(st, r)) f.ShowDialog(this); })); } catch { } };
        // Windows: setup della versione nuova scaricato e controllato con la firma: si chiede se installarlo subito
        // avviso del setup pronto: dal controllo automatico non ruba la tastiera e Invio vale "Più tardi";
        // dal pulsante "Controlla adesso" viene davanti (base comune IC8TEM, V2)
        Updater.SetupReady += (v, pkg, manual) =>
        {
            try
            {
                BeginInvoke((Action)(() =>
                {
                    var f = new UpdateAskForm(L.F("È pronta la versione {0} di YA-GT (setup scaricato e controllato con la firma).\nChiudo YA-GT e la installo adesso? Impostazioni e dati restano.", v), manual);
                    f.Install += () => { if (Updater.RunSetup(pkg)) Close(); };
                    if (manual) f.ShowDialog(this); else f.Show(this);
                }));
            }
            catch { }
        };
        Updater.Ready += v => { try { BeginInvoke((Action)(() => MessageBox.Show(this, L.F("È stata installata la versione {0} di YA-GT.\nEntra in funzione al prossimo avvio del programma.", v), L.T("YA-GT — aggiornamento"), MessageBoxButtons.OK, MessageBoxIcon.Information))); } catch { } };
    }

    void Tick()
    {
        var now = DateTime.UtcNow;
        var left = _st.NextRefresh - now;
        _clock.Text = L.F("{0:HH:mm:ss} UTC   ·   prossimo aggiornamento tra {1}", now, left.TotalSeconds > 0 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : "—");
        if (now.Second == 0) _map.Invalidate();
        if (now.Second % 10 == 0) _conn.Text = _st.ConnectionsText();   // l'ora dell'ultimo dato invecchia
        _st.RequestCoverage();
        _st.TickTropo();
    }

    /// <summary>Cambia la grandezza di tutte le scritte della finestra (si leggono prima tutte, poi si cambiano: niente doppio ingrandimento).</summary>
    void Rescale(double oldF, double newF)
    {
        var list = new List<(Control c, float size, FontStyle style)>();
        void Walk(Control c)
        {
            if (c.Font.FontFamily.Name == W.Family.Name) list.Add((c, c.Font.SizeInPoints, c.Font.Style));
            foreach (Control k in c.Controls) Walk(k);
        }
        Walk(this);
        SuspendLayout();
        foreach (var (c, size, style) in list) c.Font = new Font(W.Family, (float)Math.Max(5, size * newF / oldF), style);
        if (_left != null) _left.Width = (int)(262 * newF * 9 / 8);
        ResumeLayout(true);
        _map.Invalidate();
        _prop?.Invalidate(true);
    }

    Control BuildToolbar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = W.C(W.Th.Band), Padding = new Padding(6, 4, 6, 2), WrapContents = true, AutoScroll = false };
        bar.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(28, 28), Margin = new Padding(2, 2, 4, 2) });
        bar.Controls.Add(new Label { Text = "YA-GT  " + _st.MyCall + " " + _st.MyLoc, Font = W.MakeFont(10, FontStyle.Bold), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(2, 8, 14, 2) });
        Label L(string t) => new Label { Text = t, ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(3, 8, 2, 2) };
        bar.Controls.Add(L("Proiezione"));
        bar.Controls.Add(W.Combo(new[] { "Mercatore", "Azimutale" }, _st.Proj == ProjKind.Azimuthal ? 1 : 0, i => { _st.Proj = i == 1 ? ProjKind.Azimuthal : ProjKind.Mercator; _st.SaveSettings(); _map.Invalidate(); }, 100));
        bar.Controls.Add(L("Aggiornamento"));
        bar.Controls.Add(W.Combo(AppState.RefreshChoices.Select(m => m + " min"), Array.IndexOf(AppState.RefreshChoices, _st.RefreshMin), i => _st.SetRefresh(AppState.RefreshChoices[i]), 70));
        var bandLabel = L(_st.BandLabel);
        bar.Controls.Add(bandLabel);
        var bandBox = W.Combo(AppState.BandChoices, _st.BandChoice, i => { _st.ChooseBand(i); bandLabel.Text = _st.BandLabel; }, 70);
        _tips.SetToolTip(bandBox, YaGt.Core.L.T("Auto: il filtro segue la banda di NBMODES (o di WSJT-X, JTDX, MSHV), letta via UDP: le decodifiche UDP devono essere accese. Con più programmi aperti segue l'ultimo che cambia banda."));
        _st.Updated += () => { try { BeginInvoke((Action)(() => bandLabel.Text = _st.BandLabel)); } catch { } };
        bar.Controls.Add(bandBox);
        bar.Controls.Add(L("Spot degli ultimi"));
        bar.Controls.Add(W.Combo(AppState.AgeChoices.Select(m => m < 60 ? m + " min" : m / 60 + " h"), Array.IndexOf(AppState.AgeChoices, _st.AgeMin), i => { _st.AgeMin = AppState.AgeChoices[i]; _st.SaveSettings(); _st.Rebuild(); }, 70));
        bar.Controls.Add(W.Button("Aggiorna ora", () => _st.RefreshNow(), true));
        bar.Controls.Add(W.Button("Vista intera", () => _map.ResetView()));
        bar.Controls.Add(W.Button("Impostazioni", () => { using (var f = new SettingsForm(_st)) f.ShowDialog(this); _map.Invalidate(); }));
        bar.Controls.Add(W.Button("About", () => { using (var f = new AboutForm()) f.ShowDialog(this); }));
        foreach (var (t, url) in new[] { ("GitHub", "https://github.com/ic8tem/ya-gt"), ("♥ Ko-fi", "https://ko-fi.com/ic8tem") })
        {
            var bl = W.Button(t, () => W.Open(url));
            _tips.SetToolTip(bl, url);
            bar.Controls.Add(bl);
        }
        // grandezza dell'interfaccia 80-150% (carattere Inter, 8 punti al 100%), come in YA-NEC
        var gl = new Label { Text = YaGt.Core.L.F("Grandezza {0} %", _st.UiScale), ForeColor = W.C(W.Th.BandFg), AutoSize = true, Margin = new Padding(14, 8, 2, 2) };
        var gs = new TrackBar { Minimum = 8, Maximum = 15, Value = Math.Max(8, Math.Min(15, _st.UiScale / 10)), TickFrequency = 1, SmallChange = 1, LargeChange = 1,
                                Width = 120, AutoSize = false, Height = 28, BackColor = W.C(W.Th.Band), Margin = new Padding(2, 2, 2, 0) };
        W.GuardWheel(gs);
        _tips.SetToolTip(gs, YaGt.Core.L.T("Grandezza dell'interfaccia e delle scritte sulla mappa, dall'80 al 150 %. Si salva in YA-GT.ini."));
        gs.ValueChanged += (_, _) =>
        {
            int v = gs.Value * 10;
            if (v == _st.UiScale) return;
            double old = W.Factor;
            _st.UiScale = v; _st.SaveSettings();
            W.SetFactor(_st.UiFactor);
            gl.Text = YaGt.Core.L.F("Grandezza {0} %", v);
            Rescale(old, W.Factor);
        };
        bar.Controls.Add(gl);
        bar.Controls.Add(gs);
        return bar;
    }

    void BuildLayers(FlowLayoutPanel p)
    {
        void Redraw() { _st.SaveSettings(); _map.Invalidate(); }
        void Rebuild() { _st.SaveSettings(); _st.Rebuild(); }
        Label Sec(string t) => new Label { Text = t, Font = W.UiBold, ForeColor = W.C(W.Th.Accent), AutoSize = true, Margin = new Padding(3, 10, 3, 2) };
        Control Ind(Control c) { c.Margin = new Padding(22, c.Margin.Top, 3, c.Margin.Bottom); return c; }

        p.Controls.Add(Sec("Livelli della mappa"));
        p.Controls.Add(W.Check("Statistiche (in alto a destra)", _st.LayerStats, v => { _st.LayerStats = v; Redraw(); }));
        p.Controls.Add(W.Check("Chi mi sente (spot)", _st.LayerHeardMe, v => { _st.LayerHeardMe = v; Redraw(); }, _tips, "Stazioni che ricevono il tuo segnale: fumetto con l'SNR, bordo blu"));
        p.Controls.Add(W.Check("Chi sento io (spot)", _st.LayerIHeard, v => { _st.LayerIHeard = v; Redraw(); }, _tips, "Stazioni che tu ricevi: bordo viola"));
        p.Controls.Add(W.Check("Le mie decodifiche (UDP)", _st.LayerDecodes, v => { _st.LayerDecodes = v; Redraw(); }, _tips, "Decodifiche di WSJT-X/JTDX/MSHV via UDP: nuvoletta ovale"));
        p.Controls.Add(W.Check("Nominativo nei fumetti", _st.BubbleCalls, v => { _st.BubbleCalls = v; Redraw(); }));
        p.Controls.Add(W.Check("Colore della banda sui fumetti", _st.BandColors, v => { _st.BandColors = v; Redraw(); }, _tips, "Quando si vedono tutte le bande, un pallino colorato dice la banda di ogni fumetto; i colori sono nella legenda in basso. I colori dell'SNR non cambiano."));
        p.Controls.Add(W.Check("Percorsi (cerchio massimo)", _st.LayerPaths, v => { _st.LayerPaths = v; Redraw(); }));
        p.Controls.Add(W.Check("Clic sul fumetto: traiettoria SP e LP", _st.ClickPaths, v => { _st.ClickPaths = v; Redraw(); }));
        p.Controls.Add(W.Check("Griglia Maidenhead", _st.LayerGrid, v => { _st.LayerGrid = v; Redraw(); }));
        p.Controls.Add(W.Check("Call area dei prefissi", _st.LayerCallArea, v => { _st.LayerCallArea = v; Redraw(); }));
        p.Controls.Add(W.Check("Greyline (giorno/notte)", _st.LayerGreyline, v => { _st.LayerGreyline = v; Redraw(); }));
        p.Controls.Add(W.Check("Propagazione KC2G", _st.LayerKc2g, v => { _st.LayerKc2g = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }, _tips, "prop.kc2g.com: curve della MUF(3000) o della foF2"));
        p.Controls.Add(Ind(W.Combo(new[] { "MUF(3000)", "foF2" }, _st.Kc2gMetric == "fof2" ? 1 : 0, i => { _st.Kc2gMetric = i == 1 ? "fof2" : "mufd"; _st.SaveSettings(); if (_st.LayerKc2g) _st.RefreshNow(); }, 110)));
        p.Controls.Add(Ind(Track(_st.Kc2gAlpha, v => { _st.Kc2gAlpha = v; Redraw(); })));
        p.Controls.Add(W.Check("Aurora NOAA (OVATION)", _st.LayerAurora, v => { _st.LayerAurora = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }));
        p.Controls.Add(Ind(Track(_st.AuroraAlpha, v => { _st.AuroraAlpha = v; Redraw(); })));
        p.Controls.Add(W.Check("Copertura VOACAP (banda in alto, ora attuale)", _st.LayerCoverage, v => { _st.LayerCoverage = v; _st.SaveSettings(); _st.RequestCoverage(); _map.Invalidate(); }, _tips,
            "SNR previsto da VOACAP dalla mia stazione a tutto il mondo (o verso di me, se nella linguetta Propagazione ricevo io), con le impostazioni della linguetta Propagazione: modo, potenza, antenna, rumore. Colori come i fumetti; senza colore dove non si arriva al SNR richiesto. Banda: quella scelta in alto (20 m se sono tutte)."));
        p.Controls.Add(Ind(Track(_st.CoverageAlpha, v => { _st.CoverageAlpha = v; Redraw(); })));
        // [Claude] strati tropo VHF/UHF ripresi da LIVETROPOVHF (idea di IC8FAX)
        p.Controls.Add(Sec("Tropo VHF/UHF (LIVETROPOVHF)"));
        p.Controls.Add(W.Check("Previsione tropo propria (GFS)", _st.LayerTropoOwn, v => { _st.LayerTropoOwn = v; _st.SaveSettings(); _st.TickTropo(); Redraw(); }, _tips,
            "Guadagno tropo stimato dai profili verticali GFS (soglie di Bean e Dutton, condotti con la formula di Kerr), come la previsione propria di LIVETROPOVHF. Zona di circa 2000×3000 km attorno alla mia stazione; si aggiorna da sola a ogni nuova corsa GFS. Sotto 7 dB nessun colore."));
        p.Controls.Add(W.Check("Mappe Hepburn e F5LEN", _st.LayerTropoExt, v => { _st.LayerTropoExt = v; _st.SaveSettings(); _st.TickTropo(); Redraw(); }, _tips,
            "Indici 0–10 delle mappe tropo di W. R. Hepburn e F5LEN, letti con le tarature di LIVETROPOVHF (media delle due fonti). Colorato da 3 in su."));
        p.Controls.Add(W.Check("Spot da 144 MHz in su (cluster)", _st.LayerTropoSpots, v => { _st.LayerTropoSpots = v; _st.SaveSettings(); Redraw(); }, _tips,
            "Collegamenti di tutte le stazioni da 144 MHz in su visti nei cluster accesi (DM4X, DXMAPS, RBN), colorati per banda; esclusi meteor scatter, EME, QO-100 e percorsi sotto 30 km. Durata: quella scelta in alto, al massimo 60 min."));
        _tropoBand = W.Combo(TropoLayer.Bands.Select(b => b + " MHz"), _st.Tropo.BandIndex, i => { _st.Tropo.BandIndex = i; _st.SaveSettings(); Redraw(); _tropo?.SyncBand(); }, 100);
        p.Controls.Add(Ind(_tropoBand));
        p.Controls.Add(Ind(Track(_st.TropoAlpha, v => { _st.TropoAlpha = v; Redraw(); })));
        var hrs = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var hrsLbl = W.Label("+" + _st.Tropo.Hours + " h");
        var hrsBar = new TrackBar { Minimum = 0, Maximum = 24, TickFrequency = 1, Value = Math.Max(0, Math.Min(24, _st.Tropo.Hours / 3)), Width = 130, Height = 30, AutoSize = false };
        W.GuardWheel(hrsBar);
        _tips.SetToolTip(hrsBar, L.T("Ora della previsione tropo: da adesso fino a 3 giorni avanti, a passi di 3 ore."));
        hrsBar.ValueChanged += (_, _) => { _st.Tropo.SetHours(hrsBar.Value * 3); hrsLbl.Text = "+" + _st.Tropo.Hours + " h"; Redraw(); };
        _st.Tropo.HoursChanged += () => { try { BeginInvoke((Action)(() => { if (hrsBar.Value != _st.Tropo.Hours / 3) hrsBar.Value = _st.Tropo.Hours / 3; hrsLbl.Text = "+" + _st.Tropo.Hours + " h"; Redraw(); })); } catch { } };
        hrs.Controls.Add(W.Label("Ora")); hrs.Controls.Add(hrsBar); hrs.Controls.Add(hrsLbl);
        p.Controls.Add(Ind(hrs));
        p.Controls.Add(W.Check("Quadrati (LoTW + log)", _st.LayerLotw, v => { _st.LayerLotw = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _st.Rebuild(); }, _tips, "Arancio = lavorato, verde = LoTW, blu = QSL, grigio = confermato su tutte le bande 80-10 m (esclusi i 60 m)"));
        _lotwTag = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        FillLotwTags();
        _lotwTag.SelectedIndexChanged += (_, _) => { if (_lotwTag.SelectedIndex >= 0 && _lotwTag.SelectedIndex < _lotwTags.Count) { _st.LotwTag = _lotwTags[_lotwTag.SelectedIndex]; Rebuild(); } };
        p.Controls.Add(Ind(_lotwTag));
        p.Controls.Add(Ind(W.Check("Solo confermati", _st.LotwOnlyConfirmed, v => { _st.LotwOnlyConfirmed = v; Rebuild(); })));
        p.Controls.Add(Ind(W.Check("Solo EME (PROP_MODE)", _st.LotwOnlyEme, v => { _st.LotwOnlyEme = v; Rebuild(); })));
        var lb = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        lb.Controls.Add(W.Button("Scarica da LoTW…", () => { using (var f = new LotwForm(_st)) f.ShowDialog(this); FillLotwTags(); _st.Rebuild(); }));
        lb.Controls.Add(W.Button("Apri ADIF…", OpenAdif));
        p.Controls.Add(Ind(lb));
        p.Controls.Add(W.Check("QSO dei log (QLog e altri)", _st.LayerQLog, v => { _st.LayerQLog = v; _st.SaveSettings(); if (v) _st.RefreshNow(); else _map.Invalidate(); }, _tips, "Legge qlog.db e gli altri log scelti nelle Impostazioni (copie in sola lettura)"));

        p.Controls.Add(Sec("Fonti degli spot"));
        p.Controls.Add(W.Check("PSKReporter (MQTT)", _st.SrcPsk, v => { _st.SrcPsk = v; _st.SaveSettings(); _st.ApplySources(); }));
        p.Controls.Add(W.Check("Reverse Beacon Network", _st.SrcRbn, v => { _st.SrcRbn = v; _st.SaveSettings(); _st.ApplySources(); }));
        p.Controls.Add(W.Check("DM4X (cluster telnet)", _st.SrcDm4x, v => { _st.SrcDm4x = v; _st.SaveSettings(); _st.ApplySources(); }));
        p.Controls.Add(W.Check("DXMAPS (2° cluster)", _st.SrcCl2, v => { _st.SrcCl2 = v; _st.SaveSettings(); _st.ApplySources(); }));
        p.Controls.Add(Ind(W.Check("Rete skimmer", _st.Cl2Skimmer, v => _st.SetSkimmer(v))));
        p.Controls.Add(W.Check("Decodifiche UDP (WSJT-X/MSHV)", _st.UdpEnabled, v => { _st.UdpEnabled = v; _st.SaveSettings(); _st.ApplySources(); }));
        p.Controls.Add(Sec("Tema"));
        p.Controls.Add(W.Combo(new[] { "Chiaro (YA-NEC)", "Notte" }, _st.ThemeKey == "notte" ? 1 : 0, i => { _st.ThemeKey = i == 1 ? "notte" : "chiaro"; _map.Theme = Theme.Get(_st.ThemeKey); _prop?.SetTheme(_map.Theme); _tropo?.SetTheme(_map.Theme); Redraw(); }, 170));
    }

    TrackBar Track(int value, Action<int> changed)
    {
        var t = new TrackBar { Minimum = 10, Maximum = 100, TickFrequency = 10, Value = Math.Max(10, Math.Min(100, value)), Width = 170, Height = 30, AutoSize = false };
        W.GuardWheel(t);
        _tips.SetToolTip(t, L.T("Opacità"));
        t.ValueChanged += (_, _) => changed(t.Value);
        return t;
    }

    void FillLotwTags()
    {
        var keep = _st.LotwTag;
        _lotwTag.Items.Clear(); _lotwTags.Clear();
        void Add(string tag, string title) { _lotwTags.Add(tag); _lotwTag.Items.Add(title); }
        Add("BAND", L.T("Banda scelta in alto")); Add("ALL", L.T("Tutte le bande")); Add("G:1", "HF 80-10 m"); Add("G:2", "VHF 6 m-1,25 m"); Add("G:3", L.T("UHF e oltre"));
        foreach (var b in _st.Lotw.BandsPresent(_st.LogQsos())) Add("B:" + b, b);
        var idx = _lotwTags.IndexOf(keep);
        _lotwTag.SelectedIndex = idx >= 0 ? idx : 0;
    }

    void OpenAdif()
    {
        using (var d = new OpenFileDialog { Title = L.T("Apri file ADIF del log"), Filter = "ADIF (*.adi;*.adif)|*.adi;*.adif|" + L.T("Tutti i file") + "|*.*", Multiselect = true })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            foreach (var f in d.FileNames)
                try { _st.Lotw.Merge(File.ReadAllBytes(f), false, Path.GetFileName(f)); } catch (Exception ex) { _status.Text = "ADIF: " + ex.Message; }
        }
        FillLotwTags();
        _st.Rebuild();
    }

    void StartTour()
    {
        var env = Environment.GetEnvironmentVariable("YAGT_TOUR");
        if (string.IsNullOrEmpty(env) || !int.TryParse(env, out var sec) || sec <= 0) return;
        int step = 0;
        var t = new Timer { Interval = sec * 1000 };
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
                case 6: _tourWin = _prop.TourBandDialog(); break;
                // mappa con la copertura VOACAP dei 20 m
                case 7: try { _tourWin?.Close(); } catch { } _tabs.SelectedIndex = 0; _st.LayerLotw = false; _st.BandFilter = "20m"; _st.LayerCoverage = true; _st.Rebuild(); _st.RequestCoverage(); break;
                default: t.Stop(); break;
            }
            _map.Invalidate();
        };
        t.Start();
    }
}

/// <summary>Avviso dell'aggiornamento pronto: "Più tardi" è il pulsante predefinito; se viene dal controllo automatico non si attiva.</summary>
public sealed class UpdateAskForm : Form
{
    readonly bool _activate;
    public event Action Install;
    protected override bool ShowWithoutActivation => !_activate;

    public UpdateAskForm(string text, bool activate)
    {
        _activate = activate;
        Text = L.T("YA-GT — aggiornamento");
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterParent;
        Font = W.Ui; BackColor = W.C(W.Th.Page);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(14);
        var msg = new Label { Text = text, AutoSize = true, MaximumSize = new Size(440, 0), Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 10) };
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Top };
        var later = W.Button(L.T("Più tardi"), () => Close(), true);
        var yes = W.Button(L.T("Installa adesso"), () => { Close(); Install?.Invoke(); });
        row.Controls.Add(later); row.Controls.Add(yes);
        Controls.Add(row); Controls.Add(msg);
        AcceptButton = later; CancelButton = later;
    }
}

/// <summary>Impostazioni: UDP e QLog.</summary>
public sealed class SettingsForm : Form
{
    public SettingsForm(AppState st)
    {
        Text = "YA-GT — impostazioni";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(580, 600);
        AutoScroll = true;
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        int y = 12;
        Label Lab(string t, int x, int yy, bool bold = false, int w = 0) { var l = new Label { Text = t, Location = new Point(x, yy), AutoSize = w == 0, Font = bold ? W.UiBold : W.Ui }; if (w > 0) l.Size = new Size(w, 32); Controls.Add(l); return l; }
        Lab("Decodifiche UDP (protocollo WSJT-X: WSJT-X, JTDX, MSHV)", 14, y, true).ForeColor = W.C(W.Th.Accent); y += 26;
        Lab("Ricezione su", 14, y + 3);
        var addr = new TextBox { Text = st.Udp.ListenAddress, Location = new Point(130, y), Width = 140 }; Controls.Add(addr);
        Lab("porta", 282, y + 3);
        var port = new TextBox { Text = st.Udp.ListenPort.ToString(CultureInfo.InvariantCulture), Location = new Point(330, y), Width = 70 }; Controls.Add(port);
        y += 32;
        var fwd = new CheckBox { Text = "Rimbalzo UDP: inoltra i pacchetti e riporta indietro le risposte", Checked = st.Udp.Forward, Location = new Point(14, y), AutoSize = true }; Controls.Add(fwd);
        y += 28;
        Lab("Ritrasmetti a", 14, y + 3);
        var fwdHost = new TextBox { Text = st.Udp.ForwardHost, Location = new Point(130, y), Width = 140 }; Controls.Add(fwdHost);
        Lab("porta", 282, y + 3);
        var fwdPort = new TextBox { Text = st.Udp.ForwardPort.ToString(CultureInfo.InvariantCulture), Location = new Point(330, y), Width = 70 }; Controls.Add(fwdPort);
        y += 28;
        Lab("Altre (facolt.)", 14, y + 3);
        var fwdTo = new TextBox { Text = st.Udp.ForwardTo, Location = new Point(130, y), Width = 390 }; Controls.Add(fwdTo);
        y += 28;
        var hint = Lab("La destinazione principale è di solito QLog; nelle altre host:porta separati da virgola (GridTracker, JTAlert). Passano anche i QSO registrati, quindi QLog scrive il QSO da solo; le risposte tornano al programma digitale. In QLog metti come porta WSJT-X la porta di ritrasmissione.", 14, y, false, 520);
        hint.ForeColor = W.C(W.Th.Muted); hint.Size = new Size(520, 48);
        y += 56;
        Lab("Log di QLog", 14, y, true).ForeColor = W.C(W.Th.Accent); y += 26;
        var qlog = new TextBox { Text = st.QLogPath, Location = new Point(14, y), Width = 420 }; Controls.Add(qlog);
        var browse = new Button { Text = "Sfoglia…", Location = new Point(442, y - 2), Size = new Size(90, 26) }; Controls.Add(browse);
        browse.Click += (_, _) => { using (var d = new OpenFileDialog { Filter = "qlog.db|*.db|" + L.T("Tutti i file") + "|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) qlog.Text = d.FileName; };
        y += 30;
        Lab("Vuoto = posizione standard di QLog (%LOCALAPPDATA%\\hamradio\\QLog\\qlog.db). Si legge una copia: il file di QLog non viene mai modificato.", 14, y, false, 520).ForeColor = W.C(W.Th.Muted);
        y += 40;
        var bUdp = new Button { Text = "Verifica UDP…", Location = new Point(14, y), Size = new Size(110, 26) }; Controls.Add(bUdp);
        bUdp.Click += (_, _) => { using (var f = new UdpCheckForm(st)) f.ShowDialog(this); };
        var udpStart = new CheckBox { Text = "Controlla all'avvio le impostazioni UDP degli altri programmi", Checked = st.UdpCheckAtStart, Location = new Point(132, y + 4), AutoSize = true }; Controls.Add(udpStart);
        y += 32;
        Lab("UDP secondaria (ADIF)", 14, y + 3);
        var u2 = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(150, y), Width = 170 }; Controls.Add(u2);
        u2.Items.AddRange(new object[] { L.T("non toccarla, solo avvisi"), L.T("mandala a"), L.T("spegnila") });
        u2.SelectedIndex = st.Udp2Mode == "set" ? 1 : st.Udp2Mode == "off" ? 2 : 0;
        var u2h = new TextBox { Text = st.Udp2Host, Location = new Point(326, y), Width = 110 }; Controls.Add(u2h);
        Lab("porta", 442, y + 3);
        var u2p = new TextBox { Text = st.Udp2Port.ToString(CultureInfo.InvariantCulture), Location = new Point(484, y), Width = 56 }; Controls.Add(u2p);
        y += 26;
        var u2hint = Lab("Porta solo l'ADIF dei QSO a un altro log (Log4OM, N1MM, HRD…). Di base YA-GT non la tocca e segnala solo le scelte fuorvianti.", 14, y, false, 530);
        u2hint.ForeColor = W.C(W.Th.Muted);
        y += 36;
        Lab("Altri log di stazione", 14, y, true).ForeColor = W.C(W.Th.Accent); y += 24;
        var logs = new TextBox { Text = st.LogSources.Replace("\n", "\r\n"), Location = new Point(14, y), Size = new Size(530, 84), Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 8.5f) }; Controls.Add(logs);
        void AddLine(string l) { var t = logs.Text.TrimEnd(); if (!StationLogs.Lines(t).Contains(l)) logs.Text = (t == "" ? "" : t + "\r\n") + l; }
        y += 90;
        var bFile = new Button { Text = "Aggiungi file…", Location = new Point(14, y), Size = new Size(110, 26) }; Controls.Add(bFile);
        var bFind = new Button { Text = "Trova i log sul computer", Location = new Point(128, y), Size = new Size(150, 26) }; Controls.Add(bFind);
        var bMy = new Button { Text = "+ MySQL", Location = new Point(282, y), Size = new Size(76, 26) }; Controls.Add(bMy);
        var bWl = new Button { Text = "+ Wavelog", Location = new Point(362, y), Size = new Size(84, 26) }; Controls.Add(bWl);
        var bQrz = new Button { Text = "+ QRZ", Location = new Point(450, y), Size = new Size(64, 26) }; Controls.Add(bQrz);
        bFile.Click += (_, _) => { using (var d = new OpenFileDialog { Multiselect = true, Filter = "Log (ADIF, Cabrillo, SQLite, Access)|*.adi;*.adif;*.adx;*.log;*.cbr;*.SQLite;*.s3db;*.db;*.dat;*.sql;*.mdb;*.accdb|Tutti i file|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) foreach (var f in d.FileNames) AddLine(f); };
        bMy.Click += (_, _) => AddLine("mysql: server=localhost;port=3306;database=NOME;user=UTENTE;password=PASSWORD");
        bWl.Click += (_, _) => AddLine("wavelog: https://INDIRIZZO CHIAVE_API ID_STAZIONE");
        bQrz.Click += (_, _) => AddLine("qrz: CHIAVE_API_LOGBOOK");
        y += 30;
        var logHint = Lab("Uno per riga (# = spenta): file ADIF, Cabrillo, SQLite o Access, oppure mysql:, wavelog:, qrz:. I file si rileggono quando cambiano, i log in rete ogni 30 minuti. I file degli altri programmi non vengono mai modificati.", 14, y, false, 530);
        logHint.ForeColor = W.C(W.Th.Muted); logHint.Size = new Size(530, 46);
        y += 50;
        Lab("Aggiornamento automatico", 14, y, true).ForeColor = W.C(W.Th.Accent); y += 24;
        var auto = new CheckBox { Text = L.F("Aggiornamento automatico dal GitHub (ogni {0} minuti)", Updater.IntervalMinutes), Checked = Updater.Enabled, Location = new Point(14, y), AutoSize = true }; Controls.Add(auto);
        var now = new Button { Text = "Controlla adesso", Location = new Point(400, y - 3), Size = new Size(130, 26) }; Controls.Add(now);
        y += 28;
        var upd = Lab(L.F("Stato: {0}", L.T(Updater.Status)), 14, y, false, 520); upd.ForeColor = W.C(W.Th.Muted);
        Action<string> onChange = m => { try { if (!upd.IsDisposed) upd.BeginInvoke((Action)(() => upd.Text = L.F("Stato: {0}", L.T(m)))); } catch { } };
        Updater.Changed += onChange;
        FormClosed += (_, _) => Updater.Changed -= onChange;
        now.Click += async (_, _) => await Updater.CheckAsync(true);
        y += 36;
        Lab("Lingua", 14, y, true).ForeColor = W.C(W.Th.Accent); y += 24;
        var lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(14, y), Width = 220 };
        foreach (var n in L.All) lang.Items.Add(n[1]);
        lang.SelectedIndex = Math.Max(0, L.IndexOf(L.Code));
        Controls.Add(lang);
        Lab("La nuova lingua vale dal prossimo avvio del programma.", 244, y + 3).ForeColor = W.C(W.Th.Muted);
        y += 30;
        var err = Lab("", 14, y, false, 520); err.ForeColor = Color.Firebrick;
        bFind.Click += (_, _) => { var k = StationLogs.FindKnown(); foreach (var f in k) AddLine(f); if (k.Count == 0) err.Text = L.T("Nessun log trovato nelle cartelle abituali."); };
        var ok = new Button { Text = "Salva", Location = new Point(452, y + 30), Size = new Size(90, 30), BackColor = W.C(W.Th.Accent), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        var cancel = new Button { Text = "Annulla", Location = new Point(354, y + 30), Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(ok); Controls.Add(cancel);
        ClientSize = new Size(600, Math.Min(y + 80, Screen.PrimaryScreen.WorkingArea.Height - 60));
        AcceptButton = ok; CancelButton = cancel;
        ok.Click += (_, _) =>
        {
            if (!int.TryParse(port.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pr) || pr <= 0 || pr > 65535) { err.Text = L.T("Porta UDP non valida."); return; }
            if (!System.Net.IPAddress.TryParse(addr.Text.Trim(), out _)) { err.Text = L.T("Indirizzo d'ascolto non valido."); return; }
            if (!int.TryParse(fwdPort.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fp) || fp <= 0 || fp > 65535) { err.Text = L.T("Porta di ritrasmissione non valida."); return; }
            var fh = fwdHost.Text.Trim();
            WsjtxUdp.ParseTargets(fh + ":" + fp + "," + fwdTo.Text, out var e2);
            if (fwd.Checked && e2 != "") { err.Text = L.F("Ritrasmissione: {0}", e2); return; }
            if (fwd.Checked && fp == pr && (fh == "127.0.0.1" || fh == "localhost" || fh == addr.Text.Trim())) { err.Text = L.T("La porta di ritrasmissione deve essere diversa da quella di ricezione."); return; }
            st.Udp.ListenAddress = addr.Text.Trim(); st.Udp.ListenPort = pr; st.Udp.Forward = fwd.Checked;
            st.Udp.ForwardHost = fh; st.Udp.ForwardPort = fp; st.Udp.ForwardTo = fwdTo.Text.Trim();
            st.QLogPath = qlog.Text.Trim();
            if (lang.SelectedIndex >= 0) st.S.Set("lingua", L.All[lang.SelectedIndex][0]);
            st.LogSources = string.Join("\n", StationLogs.Lines(logs.Text));
            st.UdpCheckAtStart = udpStart.Checked;
            if (u2.SelectedIndex == 1 && (!int.TryParse(u2p.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p2) || p2 <= 0 || p2 > 65535)) { err.Text = L.T("Porta della UDP secondaria non valida."); return; }
            st.Udp2Mode = u2.SelectedIndex == 1 ? "set" : u2.SelectedIndex == 2 ? "off" : "warn";
            st.Udp2Host = u2h.Text.Trim() == "" ? "127.0.0.1" : u2h.Text.Trim();
            if (int.TryParse(u2p.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p3) && p3 > 0 && p3 <= 65535) st.Udp2Port = p3;
            bool wasOn = Updater.Enabled;
            Updater.Enabled = auto.Checked;
            if (Updater.Enabled && !wasOn) Updater.Start(); else if (!Updater.Enabled) Updater.Stop();
            st.SaveSettings();
            st.RestartUdp();
            if (st.LayerQLog || st.LayerLotw) st.RefreshNow();
            DialogResult = DialogResult.OK;
            Close();
        };
        W.Translate(this);
    }
}

/// <summary>Scaricamento del report ADIF da LoTW (la password non viene mai salvata).</summary>
public sealed class LotwForm : Form
{
    readonly CancellationTokenSource _cts = new CancellationTokenSource();

    public LotwForm(AppState st)
    {
        Text = "Scarica da LoTW";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(470, 268);
        Font = W.Ui;
        int y = 14;
        void Lab(string t, int yy) => Controls.Add(new Label { Text = t, AutoSize = true, Location = new Point(14, yy + 3) });
        Lab("Nome utente LoTW:", y);
        var user = new TextBox { Location = new Point(200, y), Width = 250, Text = st.S.Get("lotw_user", "") }; Controls.Add(user); y += 34;
        Lab("Password LoTW:", y);
        var pass = new TextBox { Location = new Point(200, y), Width = 250, UseSystemPasswordChar = true }; Controls.Add(pass); y += 34;
        Lab("Solo nominativo (facoltativo):", y);
        var own = new TextBox { Location = new Point(200, y), Width = 250, CharacterCasing = CharacterCasing.Upper, Text = st.S.Get("lotw_owncall", "") }; Controls.Add(own); y += 32;
        var remember = new CheckBox { Text = "Ricorda il nome utente (la password non viene mai salvata)", Location = new Point(14, y), Size = new Size(440, 24), Checked = st.S.GetBool("lotw_remember", true) }; Controls.Add(remember); y += 30;
        var info = new Label { Location = new Point(14, y), Size = new Size(440, 54), ForeColor = Color.DimGray, Text = "Vengono scaricati tutti i QSO caricati su LoTW, con i dettagli delle conferme (locatore del corrispondente). Con log grandi LoTW può impiegare qualche minuto." };
        Controls.Add(info); y += 62;
        var ok = new Button { Text = "Scarica", Location = new Point(254, y), Size = new Size(96, 30) };
        var cancel = new Button { Text = "Annulla", Location = new Point(356, y), Size = new Size(96, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(ok); Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;
        FormClosing += (_, _) => { try { _cts.Cancel(); } catch { } };
        ok.Click += async (_, _) =>
        {
            if (user.Text.Trim() == "" || pass.Text == "") { info.Text = L.T("Inserisci nome utente e password di LoTW."); info.ForeColor = Color.DarkRed; return; }
            ok.Enabled = false;
            st.S.SetBool("lotw_remember", remember.Checked);
            st.S.Set("lotw_user", remember.Checked ? user.Text.Trim() : "");
            st.S.Set("lotw_owncall", own.Text.Trim());
            st.S.Save();
            var prog = new Progress<string>(m => { info.Text = m; info.ForeColor = Color.DimGray; });
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                {
                    var e = await st.Lotw.DownloadAsync(http, user.Text, pass.Text, own.Text, prog, _cts.Token);
                    if (e != "") { info.Text = e; info.ForeColor = Color.DarkRed; ok.Enabled = true; return; }
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { if (!IsDisposed) { info.Text = L.F("Errore di collegamento: {0}", ex.Message); info.ForeColor = Color.DarkRed; ok.Enabled = true; } }
        };
        W.Translate(this);
    }
}

/// <summary>About: autore, contatti, riconoscimenti.</summary>
public sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About YA-GT";
        Icon = W.AppIcon();
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620, 600);
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16, 10, 10, 10) };
        var head = new Panel { Size = new Size(570, 80) };
        head.Controls.Add(new PictureBox { Image = W.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(0, 4, 72, 72) });
        head.Controls.Add(new Label { Text = "YA-GT " + AppState.FullVersion + " (Windows 7)", Font = W.MakeFont(15, FontStyle.Bold), AutoSize = true, Location = new Point(84, 4) });
        head.Controls.Add(new Label { Text = "Spot di un nominativo, LoTW, QLog e decodifiche UDP su una mappa a livelli", ForeColor = W.C(W.Th.Muted), AutoSize = true, Location = new Point(86, 36) });
        head.Controls.Add(new Label { Text = "Costantino Cerrotta • IC8TEM", Font = W.UiBold, ForeColor = W.C(W.Th.Accent), AutoSize = true, Location = new Point(86, 56) });
        p.Controls.Add(head);
        Label Sec(string t) => new Label { Text = t, Font = W.UiBold, ForeColor = W.C(W.Th.Accent), AutoSize = true, Margin = new Padding(3, 10, 3, 3) };
        Control Link(string t, string url)
        {
            if (url == "") return new Label { Text = t, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 1, 3, 1) };
            var l = new LinkLabel { Text = t, AutoSize = true, MaximumSize = new Size(560, 0), LinkColor = W.C(W.Th.Accent), Margin = new Padding(3, 1, 3, 1) };
            l.LinkClicked += (_, _) => W.Open(url);
            return l;
        }
        p.Controls.Add(Sec("Contatti"));
        p.Controls.Add(Link("ccerrotta@gmail.com", "mailto:ccerrotta@gmail.com"));
        p.Controls.Add(Link("ic8tem@gmail.com", "mailto:ic8tem@gmail.com"));
        p.Controls.Add(Link("www.qrz.com/db/ic8tem", "https://www.qrz.com/db/ic8tem"));
        p.Controls.Add(Link("Sostieni il progetto: ko-fi.com/ic8tem", "https://ko-fi.com/ic8tem"));
        p.Controls.Add(Sec("Riconoscimenti (credits)"));
        foreach (var c in Credits.List) p.Controls.Add(Link("• " + L.T(c.text), c.url));
        p.Controls.Add(new Label { Text = "I dati restano accanto al programma (YA-GT.ini, CALL3.TXT, cartella Dati): nulla in AppData. La password LoTW non viene mai salvata.", AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = W.C(W.Th.Muted), Margin = new Padding(3, 10, 3, 3) });
        var close = new Button { Text = "Chiudi", DialogResult = DialogResult.OK, Size = new Size(90, 30), Margin = new Padding(470, 10, 3, 3) };
        p.Controls.Add(close);
        AcceptButton = close;
        Controls.Add(p);
        W.Translate(this);
    }
}

/// <summary>Verifica UDP: impostazioni di WSJT-X, JTDX, MSHV, MadModem, Aurora, N1MM Logger+ e QLog confrontate con quelle di YA-GT, con la correzione.</summary>
public sealed class UdpCheckForm : Form
{
    readonly AppState _st;
    readonly RichTextBox _box;
    readonly Button _fix;
    List<UdpDoctor.Finding> _res = new List<UdpDoctor.Finding>();

    public UdpCheckForm(AppState st, List<UdpDoctor.Finding> first = null)
    {
        _st = st;
        Text = "YA-GT — verifica UDP";
        Icon = W.AppIcon();
        Font = W.Ui;
        BackColor = W.C(W.Th.Page);
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 520);
        var t = st.UdpTarget();
        var head = new Label
        {
            Dock = DockStyle.Top, Height = 58, Padding = new Padding(10, 8, 10, 0), ForeColor = W.C(W.Th.Muted),
            Text = L.F("YA-GT ascolta su {0}:{1}", t.ListenHost, t.ListenPort) + (t.Forward ? L.F(" e ritrasmette a {0}:{1}", t.ForwardHost, t.ForwardPort) : L.T(" (rimbalzo UDP spento)")) +
                   ". " + L.T("\"Correggi\" mette questi valori nei programmi chiusi, dopo averne copiato le impostazioni nella cartella Dati\\copie-impostazioni. I programmi aperti vanno chiusi prima: alla chiusura riscrivono le loro impostazioni."),
        };
        _box = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = W.MakeFont(9.5) };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var close = new Button { Text = "Chiudi", Size = new Size(90, 28) };
        _fix = new Button { Text = "Correggi", Size = new Size(100, 28), BackColor = W.C(W.Th.Accent), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        var again = new Button { Text = "Ricontrolla", Size = new Size(100, 28) };
        bar.Controls.Add(close); bar.Controls.Add(_fix); bar.Controls.Add(again);
        Controls.Add(_box); Controls.Add(head); Controls.Add(bar);
        close.Click += (_, _) => Close();
        again.Click += async (_, _) => await Run();
        _fix.Click += async (_, _) =>
        {
            _fix.Enabled = false;
            var done = await Task.Run(() => UdpDoctor.FixAll(_res));
            await Run(string.Join("\n", done));
        };
        if (first != null) ShowList(first, ""); else Shown += async (_, _) => await Run();
    }

    async Task Run(string extra = "")
    {
        _box.Text = L.T("Controllo in corso…");
        _fix.Enabled = false;
        var r = await Task.Run(() => { try { return _st.CheckUdp(); } catch (Exception ex) { return new List<UdpDoctor.Finding> { new UdpDoctor.Finding { Program = "Verifica", Text = ex.Message } }; } });
        ShowList(r, extra);
    }

    void ShowList(List<UdpDoctor.Finding> r, string extra)
    {
        _res = r;
        _box.Clear();
        foreach (var f in r)
        {
            _box.SelectionFont = W.MakeFont(10, FontStyle.Bold);
            _box.SelectionColor = f.Ok ? Color.FromArgb(46, 125, 50) : Color.Firebrick;
            _box.AppendText((f.Ok ? "✔  " : "✘  ") + f.Program + (f.Running ? "  (" + L.T("aperto") + ")" : "") + "\n");
            _box.SelectionFont = W.MakeFont(9.5);
            _box.SelectionColor = Color.Black;
            _box.AppendText("     " + f.Text + "\n");
            if (f.File != "") { _box.SelectionColor = Color.Gray; _box.SelectionFont = W.MakeFont(8.5); _box.AppendText("     " + f.File + "\n"); }
            _box.AppendText("\n");
        }
        if (extra != "") { _box.SelectionColor = Color.Black; _box.SelectionFont = W.MakeFont(9.5, FontStyle.Bold); _box.AppendText(extra + "\n"); }
        _fix.Enabled = r.Any(x => x.Fix != null);
    }
}

/// <summary>Tabella della previsione di propagazione (PropRenderer), con suggerimenti al passaggio del mouse.</summary>
public sealed class PropPanel : Control
{
    public readonly PropRenderer Renderer = new PropRenderer();
    public AppState State;
    public Theme Theme = Theme.Get("chiaro");
    readonly ToolTip _tip = new ToolTip { InitialDelay = 200, ReshowDelay = 100, AutoPopDelay = 20000 };
    string _hover = "";

    public PropPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (State == null) return;
        try { Renderer.Render(new GdiCanvas(e.Graphics), State.PropResult, State.PropBusy, Theme, ClientSize.Width, ClientSize.Height, DateTime.UtcNow); }
        catch (Exception ex) { ErrorLog.Write("disegno della previsione", ex); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string text = "";
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Contains(e.X, e.Y)) { text = Renderer.Hits[i].Text; break; }
        if (text == _hover) return;
        _hover = text;
        if (text.Length > 0) _tip.Show(text, this, e.X + 14, e.Y + 18, 20000); else _tip.Hide(this);
    }
}

/// <summary>Linguetta "Propagazione (sperimentale)" della versione Windows 7.</summary>
public sealed class PropPage : Panel
{
    readonly AppState _st;
    readonly PropPanel _table;
    readonly Label _ant;
    readonly Timer _timer = new Timer { Interval = 2000 };
    readonly ToolTip _tips = new ToolTip();
    public bool Active;

    static double Num(string s, double def) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : def;

    static string F(double v, string fmt) => v.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

    public PropPage(AppState st, Theme th)
    {
        _st = st;
        var p = st.Prop;
        _table = new PropPanel { State = st, Theme = th, Dock = DockStyle.Fill };
        void Changed() { st.SaveSettings(); st.RequestProp(true); _table.Invalidate(); }
        TextBox Box(string text, int w, Action<string> set, string tip = null)
        {
            var b = new TextBox { Text = text, Width = w, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
            b.Leave += (_, _) => set(b.Text);
            b.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { set(b.Text); e.SuppressKeyPress = true; } };
            if (tip != null) _tips.SetToolTip(b, L.T(tip));
            return b;
        }

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = W.C(W.Th.Bar), Padding = new Padding(4, 2, 4, 2) };
        bar.Controls.Add(W.Label("Verso"));
        bar.Controls.Add(Box(st.PropLoc, 80, v => { st.PropLoc = (v ?? "").Trim(); st.RequestProp(true); _table.Invalidate(); }, "Locatore della stazione; vuoto = la stazione cliccata sulla mappa"));
        bar.Controls.Add(W.Combo(new[] { "Via corta (SP)", "Via lunga (LP)" }, p.LongPath ? 1 : 0, i => { p.LongPath = i == 1; Changed(); }, 120));
        bar.Controls.Add(W.Combo(new[] { "Io trasmetto", "Io ricevo" }, p.Reverse ? 1 : 0, i => { p.Reverse = i == 1; Changed(); }, 105));
        bar.Controls.Add(W.Label("Modo"));
        TextBox req = null;
        bar.Controls.Add(W.Combo(PropSettings.Modes, p.Mode, i => { p.Mode = i; p.ReqSnr = PropSettings.ModeSnr[i]; if (req != null) req.Text = F(p.ReqSnr, "0.#"); Changed(); }, 60));
        bar.Controls.Add(W.Label("SNR richiesto (dB)"));
        req = Box(F(p.ReqSnr, "0.#"), 40, v => { p.ReqSnr = Num(v, p.ReqSnr); Changed(); }, "SNR in 2500 Hz, come in WSJT-X: FT8 -21, FT4 -17, CW -15, SSB +3");
        bar.Controls.Add(req);
        bar.Controls.Add(W.Label("Potenza (W)"));
        bar.Controls.Add(Box(F(p.PowerW, "0.#"), 50, v => { p.PowerW = Math.Max(0.1, Num(v, p.PowerW)); Changed(); }));
        bar.Controls.Add(W.Label("Rumore"));
        bar.Controls.Add(W.Combo(PropSettings.NoiseNames, p.Noise, i => { p.Noise = i; Changed(); }, 105));
        bar.Controls.Add(W.Label("SSN"));
        bar.Controls.Add(W.Combo(new[] { "Automatico (eSSN KC2G)", "Manuale" }, p.SsnMode == "manual" ? 1 : 0, i => { p.SsnMode = i == 1 ? "manual" : "auto"; Changed(); }, 170));
        bar.Controls.Add(Box(F(p.SsnManual, "0"), 40, v => { p.SsnManual = Math.Max(0, Math.Min(300, Num(v, p.SsnManual))); Changed(); }, "SSN manuale (usato anche se gli indici in rete non sono raggiungibili)"));
        bar.Controls.Add(W.Check("Correggi con gli spot", p.Nowcast, v => { p.Nowcast = v; Changed(); }, _tips, "Confronta la previsione con gli spot dell'ultima ora e corregge le ore vicine all'adesso"));
        bar.SetFlowBreak(bar.Controls[bar.Controls.Count - 1], true);
        bar.Controls.Add(W.Label("Mia antenna"));
        var model = W.Combo(YaGt.Core.Prop.AntModels.Names, p.AntModel, i =>
        {
            p.AntModel = i;
            if (i == YaGt.Core.Prop.AntModels.File && string.IsNullOrWhiteSpace(p.AntFile)) PickAntenna();
            _ant.Text = AntText(); Changed();
        }, 125);
        _tips.SetToolTip(model, L.T("Antenne pronte calcolate sul suolo scelto (o sul terreno vero), un file d'antenna VOACAP oppure l'isotropa. Le Yagi hanno le correnti delle impedenze mutue; Moxon, quad e delta sono modelli semplificati."));
        bar.Controls.Add(model);
        bar.Controls.Add(W.Label("altezza (m)"));
        bar.Controls.Add(Box(F(p.AntHeight, "0.#"), 40, v => { p.AntHeight = Math.Max(0, Math.Min(300, Num(v, p.AntHeight))); Changed(); },
            "Altezza sul suolo: del centro (dipolo, Yagi, Moxon, loop), del vertice (V invertita) o della base (verticali, 0 = a terra con i radiali)"));
        bar.Controls.Add(W.Combo(YaGt.Core.Prop.AntModels.GroundNames, p.Ground, i => { p.Ground = i; Changed(); }, 105));
        bar.Controls.Add(W.Button("Per banda…", BandDialog));
        bar.Controls.Add(W.Button("File VOACAP…", PickAntenna));
        // le antenne di VOACAP (itshfbc/antennas di voacapl) già dentro YA-GT
        var lib = YaGt.Core.Prop.VoaLibrary.All;
        if (lib.Count > 0)
        {
            int sel = 0;
            for (int i = 0; i < lib.Count; i++) if (string.Equals(lib[i].Name, p.VoaLibName, StringComparison.OrdinalIgnoreCase)) sel = i + 1;
            var libCombo = W.Combo(new[] { "Antenne di VOACAP…" }.Concat(lib.Select(a => a.ToString())).ToArray(), sel, i =>
            {
                if (i <= 0) return;
                p.VoaLibName = lib[i - 1].Name;
                if (model.SelectedIndex != YaGt.Core.Prop.AntModels.VoaLib) model.SelectedIndex = YaGt.Core.Prop.AntModels.VoaLib;
                else { _ant.Text = AntText(); Changed(); }
            }, 210);
            libCombo.DropDownWidth = 420;
            _tips.SetToolTip(libCombo, L.T("Le antenne che vengono con VOACAP (cartelle default e samples di itshfbc/antennas): cortine CCIR, rombiche, log-periodiche, verticali, dipoli, Yagi… calcolate con le routine di voacapl per ogni MHz da 2 a 30"));
            bar.Controls.Add(libCombo);
        }
        _ant = W.Label(AntText(), false, W.Th.Muted);
        bar.Controls.Add(_ant);
        bar.Controls.Add(W.Check("Rotativa (punta la stazione)", p.AntRotating, v => { p.AntRotating = v; Changed(); }, _tips, "Per le antenne direttive: se spenta, vale la direzione fissa scritta accanto"));
        bar.Controls.Add(W.Label("direzione fissa (°)"));
        bar.Controls.Add(Box(F(p.AntBearing, "0"), 40, v => { p.AntBearing = ((Num(v, p.AntBearing) % 360) + 360) % 360; Changed(); }));
        bar.Controls.Add(W.Button("Ricalcola", () => { st.RequestProp(true); _table.Invalidate(); }, true));
        bar.SetFlowBreak(bar.Controls[bar.Controls.Count - 1], true);
        bar.Controls.Add(W.Check("Terreno reale (HFTA, Copernicus GLO-30)", p.Terrain, v => { p.Terrain = v; Changed(); }, _tips,
            "Angoli di partenza dalla posizione vera: il calcolo del terreno di YA-NEC (alla HFTA) sul profilo Copernicus GLO-30 verso la stazione, per le antenne orizzontali"));
        bar.Controls.Add(W.Label("locatore preciso dell'antenna"));
        bar.Controls.Add(Box(p.TerrainLoc, 95, v => { p.TerrainLoc = (v ?? "").Trim(); Changed(); }, "Locatore a 8 o 10 caratteri (es. JN70CN83CL): il profilo del terreno parte da qui; vuoto = il locatore della stazione"));
        bar.Controls.Add(W.Button("Esporta per voacapl…", Export));

        Controls.Add(_table);
        Controls.Add(bar);
        W.Translate(this);

        st.PropUpdated += () => { try { BeginInvoke((Action)(() => _table.Invalidate())); } catch { } };
        _timer.Tick += (_, _) => { if (Active) { st.RequestProp(); _table.Invalidate(); } };
        _timer.Start();
    }

    public void SetTheme(Theme th) { _table.Theme = th; _table.Invalidate(); }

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
    public Form TourBandDialog() => BandDialog(false);

    void BandDialog() => BandDialog(true);

    Form BandDialog(bool modal)
    {
        var p = _st.Prop;
        int nb = PropTable.BandNames.Length;
        var names = new[] { "come la mia antenna" }.Concat(YaGt.Core.Prop.AntModels.Names).ToArray();
        var f = new Form
        {
            Text = L.T("Antenne per banda"), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = W.C(W.Th.Page),
            Font = W.Ui, Padding = new Padding(10), ShowInTaskbar = false,
        };
        {
            var tl = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Top };
            var combos = new ComboBox[nb]; var boxes = new TextBox[nb];
            for (int b = 0; b < nb; b++)
            {
                bool own = !string.IsNullOrWhiteSpace(p.BandAnts[b]);
                var (m, h) = p.BandAnt(b);
                combos[b] = W.Combo(names, own ? m + 1 : 0, _ => { }, 190);
                boxes[b] = new TextBox { Text = F(h, "0.#"), Width = 50, Font = W.Ui, Margin = new Padding(3, 4, 3, 3) };
                tl.Controls.Add(W.Label(PropTable.BandNames[b], true), 0, b);
                tl.Controls.Add(combos[b], 1, b);
                tl.Controls.Add(W.Label(L.T("altezza (m)")), 2, b);
                tl.Controls.Add(boxes[b], 3, b);
            }
            var note = new Label
            {
                Text = L.T("Ogni antenna si considera accordata sulla sua banda. Il file VOACAP è quello scelto con \"File VOACAP…\"; il suolo, la direzione e il terreno reale valgono per tutte."),
                AutoSize = true, MaximumSize = new Size(Math.Max(380, tl.PreferredSize.Width), 0), Font = W.Ui, ForeColor = W.C(W.Th.Muted), Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6),
            };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 6, 0, 0) };
            buttons.Controls.Add(W.Button("OK", () =>
            {
                for (int b = 0; b < nb; b++)
                {
                    int sel = combos[b].SelectedIndex;
                    double h = Math.Max(0, Math.Min(300, Num(boxes[b].Text, p.AntHeight)));
                    p.BandAnts[b] = sel <= 0 ? "" : (sel - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + F(h, "0.##");
                }
                f.DialogResult = DialogResult.OK;
            }, true));
            buttons.Controls.Add(W.Button(L.T("Annulla"), () => f.DialogResult = DialogResult.Cancel));
            buttons.Controls.Add(W.Button(L.T("Tutte come la mia antenna"), () => { foreach (var c in combos) c.SelectedIndex = 0; }));
            f.Controls.Add(buttons);
            f.Controls.Add(tl);
            f.Controls.Add(note);
            if (!modal) { f.Show(this); return f; }
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                _ant.Text = AntText();
                _st.SaveSettings(); _st.RequestProp(true); _table.Invalidate();
            }
            f.Dispose();
            return null;
        }
    }

    void Export()
    {
        var t = _st.PropResult;
        if (t == null || t.Error != "") { MessageBox.Show(this, L.T("Prima scegli una stazione o scrivi un locatore."), "YA-GT"); return; }
        using (var d = new SaveFileDialog { Title = L.T("Esporta il file d'ingresso per voacapl / VOACAP"), FileName = "voacapx.dat", Filter = "VOACAP (*.dat)|*.dat|*.*|*.*" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(d.FileName, VoacapDeck.Build(t, _st.MyCall));
                var voa = Path.ChangeExtension(d.FileName, ".voa");
                File.WriteAllText(voa, VoacapDeck.BuildVoa(t, _st.MyCall));
                string msg = L.F("Salvati {0} (voacapl: in itshfbc/run, poi voacapl ~/itshfbc) e {1} (VOACAP per Windows).", Path.GetFileName(d.FileName), Path.GetFileName(voa));
                if (t.MyAnt != null)
                {
                    Cursor = Cursors.WaitCursor;
                    try { File.WriteAllText(Path.Combine(Path.GetDirectoryName(d.FileName) ?? "", VoacapDeck.AntFileOut), VoacapDeck.BuildAntFile(t)); }
                    finally { Cursor = Cursors.Default; }
                    msg += " " + L.F("Copia {0} (la mia antenna verso questa stazione, tipo 14) in itshfbc/antennas/user.", VoacapDeck.AntFileOut);
                }
                MessageBox.Show(this, msg, "YA-GT");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "YA-GT"); }
        }
    }

    void PickAntenna()
    {
        using (var d = new OpenFileDialog { Title = L.T("File d'antenna VOACAP (tipo 11, 13 o 14)"), Filter = "*.*|*.*" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            _st.Prop.AntFile = d.FileName;
            _st.Prop.AntModel = YaGt.Core.Prop.AntModels.File;
            _ant.Text = AntText();
            _st.SaveSettings();
            _st.RequestProp(true);
        }
    }
}
