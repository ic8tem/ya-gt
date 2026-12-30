using System.Globalization;

namespace YaGt.Core;

/// <summary>Area sensibile al mouse (fumetto, punto, quadrato) con il testo del suggerimento.</summary>
public sealed class HitArea
{
    public double X, Y, W, H;
    public string Text = "";
    /// <summary>Stazione del fumetto (per il doppio clic che chiede al programma digitale di chiamarla).</summary>
    public string Call = "", Grid = "";
    public LatLon? Pos;
    public bool Contains(double x, double y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
}

/// <summary>
/// Disegno della mappa a livelli, uguale per le due versioni (Avalonia e Windows 7). Ogni livello si accende e si spegne
/// dalle caselle: base (terre, coste, confini), griglia Maidenhead, greyline, KC2G, aurora NOAA, quadrati LoTW, QSO di QLog,
/// percorsi, chi mi sente, chi sento io, le mie decodifiche UDP.
/// </summary>
public sealed class MapRenderer
{
    public readonly Projection Proj = new Projection();
    public readonly List<HitArea> Hits = new List<HitArea>();
    /// <summary>Nell'ultimo disegno c'era almeno un fumetto lampeggiante (quadrato nuovo): la finestra ridisegna ogni mezzo secondo.</summary>
    public bool Blinking;
    public const uint ColNewSquare = 0xFFFF2D95;

    /// <summary>Quadrato del fumetto: quello dichiarato o, se la posizione non è solo quella del paese, quello della posizione.</summary>
    static string Grid4(string grid, LatLon pos, bool approx)
    {
        if (grid != null && grid.Length >= 4 && Locator.IsValid(grid.Substring(0, 4))) return grid.Substring(0, 4).ToUpperInvariant();
        return approx ? "" : Locator.FromLatLon(pos.Lat, pos.Lon).Substring(0, 4);
    }

    /// <summary>La stazione è in un quadrato non ancora lavorato (secondo i quadrati colorati della banda scelta)? Lampeggia
    /// finché resta nuovo e comunque almeno 2 minuti da quando è comparso.</summary>
    bool NewSquare(AppState st, Frame f, string call, string g4, out bool blink)
    {
        blink = false;
        if (!st.LayerLotw || f.Squares == null || f.Squares.Count == 0 || g4 == "") return false;
        bool isNew = !f.Squares.ContainsKey(g4);
        var key = call + "|" + g4;
        var now = DateTime.UtcNow;
        lock (st.NewSquareSeen)
        {
            if (isNew && !st.NewSquareSeen.ContainsKey(key)) st.NewSquareSeen[key] = now;
            blink = isNew || st.NewSquareSeen.TryGetValue(key, out var t0) && now - t0 < TimeSpan.FromMinutes(2);
        }
        if (blink) Blinking = true;
        return isNew;
    }

    static bool BlinkOn => DateTime.UtcNow.Millisecond < 500;
    public static readonly uint ColHeardMe = 0xFF1F6FD1;   // bordo dei fumetti "mi sentono" (blu YA-NEC)
    public static readonly uint ColIHeard = 0xFF8E24AA;    // bordo dei fumetti "sento io" (viola)
    public static readonly uint ColDecode = 0xFF0F766E;    // bordo delle nuvolette delle mie decodifiche (verde petrolio)

    // --- cache delle geometrie in coordinate mondo (cambiano solo con proiezione e stazione)
    ProjKind _cacheKind = (ProjKind)(-1);
    LatLon _cacheHome;
    readonly List<(P2[] ring, double x0, double y0, double x1, double y1)> _land = new List<(P2[], double, double, double, double)>();
    readonly List<(P2[] line, double x0, double y0, double x1, double y1)> _coast = new List<(P2[], double, double, double, double)>();
    readonly List<(P2[] line, double x0, double y0, double x1, double y1)> _borders = new List<(P2[], double, double, double, double)>();
    readonly List<(P2[] line, double x0, double y0, double x1, double y1)> _areas = new List<(P2[], double, double, double, double)>();

    // --- cache del raster (notte + aurora)
    uint[] _raster; int _rw, _rh; string _rasterKey = "";

    static (double, double, double, double) Box(IList<P2> pts)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var p in pts) { if (p.X < x0) x0 = p.X; if (p.Y < y0) y0 = p.Y; if (p.X > x1) x1 = p.X; if (p.Y > y1) y1 = p.Y; }
        return (x0, y0, x1, y1);
    }

    void EnsureGeometry()
    {
        if (_cacheKind == Proj.Kind && _cacheHome.Lat == Proj.Home.Lat && _cacheHome.Lon == Proj.Home.Lon) return;
        _cacheKind = Proj.Kind; _cacheHome = Proj.Home;
        _land.Clear(); _coast.Clear(); _borders.Clear(); _areas.Clear();
        foreach (var ring in BaseMap.Land)
        {
            var r = Proj.ProjectRing(ring);
            if (r != null) { var b = Box(r); _land.Add((r, b.Item1, b.Item2, b.Item3, b.Item4)); }
            foreach (var seg in Proj.ProjectLine(ring, true)) { var a = seg.ToArray(); var b = Box(a); _coast.Add((a, b.Item1, b.Item2, b.Item3, b.Item4)); }
        }
        foreach (var line in BaseMap.Borders)
            foreach (var seg in Proj.ProjectLine(line)) { var a = seg.ToArray(); var b = Box(a); _borders.Add((a, b.Item1, b.Item2, b.Item3, b.Item4)); }
        foreach (var line in BaseMap.CallAreaLines)
            foreach (var seg in Proj.ProjectLine(line)) { var a = seg.ToArray(); var b = Box(a); _areas.Add((a, b.Item1, b.Item2, b.Item3, b.Item4)); }
    }

    bool Visible(double x0, double y0, double x1, double y1, double off)
    {
        var a = Proj.ToScreen(x0 + off, y0); var b = Proj.ToScreen(x1 + off, y1);
        return !(b.X < 0 || a.X > Proj.Width || b.Y < 0 || a.Y > Proj.Height);
    }

    static double Lum(uint c) => ((c >> 16) & 255) * 0.299 + ((c >> 8) & 255) * 0.587 + (c & 255) * 0.114;

    // ================================================================== disegno

    public void Render(ICanvas g, AppState st, Theme th, double width, double height)
    {
        if (TropoMap != null) { RenderTropoMap(g, st, th, width, height); return; }
        Hits.Clear();
        Blinking = false;
        Proj.Width = width; Proj.Height = height;
        if (Proj.Kind != st.Proj || Proj.Home.Lat != st.Home.Lat || Proj.Home.Lon != st.Home.Lon)
        {
            Proj.Kind = st.Proj;
            Proj.SetHome(st.Home);
            Proj.Fit();
        }
        EnsureGeometry();
        var f = st.Current;
        bool merc = Proj.Kind == ProjKind.Mercator;
        var offs = Proj.WorldCopies().ToList();

        // --- 1. fondo e terre
        g.FillRect(0, 0, width, height, merc ? th.MapSea : th.Page);
        P2 c0 = Proj.ToScreen(0, 0);
        double rad = Proj.Scale;
        if (!merc)
        {
            g.FillEllipse(c0.X, c0.Y, rad, rad, th.MapSea);
            g.PushClipEllipse(c0.X, c0.Y, rad, rad);
        }
        foreach (var off in offs)
            foreach (var l in _land)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.FillPolygon(Proj.ToScreen(l.ring, off), th.MapLand);
        foreach (var off in offs)
        {
            foreach (var l in _borders)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), th.MapBorder, 0.8);
            foreach (var l in _coast)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), th.MapCoast, 0.9);
        }

        // --- 2. raster: notte (greyline) e aurora
        if (st.LayerGreyline || st.LayerAurora && st.Aurora.Valid || st.LayerCoverage && st.Coverage != null) DrawRaster(g, st, th, f.Utc);

        // --- 2b. tropo VHF/UHF (LIVETROPOVHF)
        if (st.LayerTropoExt || st.LayerTropoOwn) DrawTropo(g, st, offs, st.LayerTropoOwn, st.LayerTropoExt);

        // --- 3. KC2G
        if (st.LayerKc2g) DrawKc2g(g, st, th, offs);

        // --- 4. griglia Maidenhead
        if (st.LayerGrid) DrawGrid(g, th, offs);
        if (st.LayerCallArea) DrawCallAreas(g, st, th, offs);

        // --- 5. quadrati LoTW
        if (st.LayerLotw) DrawSquares(g, st, f, offs);

        // --- 6. terminatore
        if (st.LayerGreyline) DrawTerminator(g, th, f.Utc, offs);

        // --- 7. percorsi (e traiettoria SP/LP della stazione cliccata)
        if (st.ClickPaths && st.SelPos.HasValue) DrawSpLp(g, st, st.Home, st.SelPos.Value, st.SelCall, offs);
        if (st.LayerPaths)
        {
            if (st.LayerHeardMe) foreach (var s in f.HeardMe) DrawPath(g, st.Home, s.Pos, Theme.WithAlpha(ColHeardMe, 160), offs);
            if (st.LayerIHeard) foreach (var s in f.IHeard) DrawPath(g, st.Home, s.Pos, Theme.WithAlpha(ColIHeard, 160), offs);
            if (st.LayerDecodes) foreach (var d in f.Decodes) DrawPath(g, st.Home, d.Pos, Theme.WithAlpha(ColDecode, 160), offs);
        }

        // --- 8. QLog
        if (st.LayerQLog) DrawQLog(g, f, offs);

        if (!merc)
        {
            g.PopClip();
            g.StrokeEllipse(c0.X, c0.Y, rad, rad, th.MapCoast, 1.2);
            DrawAzimuthRing(g, th, c0, rad);
        }

        // --- 9. fumetti: prima le decodifiche (nuvolette), poi gli spot; i più forti hanno la precedenza sul posto
        var placed = new List<(double x, double y, double w, double h)>();
        var home = Proj.Screen(st.Home);
        placed.Add((home.X - 8, home.Y - 8, 16, 16));
        if (st.LayerDecodes) DrawDecodes(g, st, f, offs, placed);
        var spots = new List<SpotItem>();
        if (st.LayerHeardMe) spots.AddRange(f.HeardMe);
        if (st.LayerIHeard) spots.AddRange(f.IHeard);
        DrawSpots(g, st, f, spots.OrderByDescending(s => s.Snr ?? -99).ToList(), offs, placed);

        // --- 10. stazione
        foreach (var off in offs)
        {
            Proj.Forward(st.Home.Lat, st.Home.Lon, out var hx, out var hy);
            var h = Proj.ToScreen(hx + off, hy);
            if (h.X < -20 || h.X > width + 20) continue;
            g.FillEllipse(h.X, h.Y, 6.5, 6.5, 0xFFFFFFFF);
            g.FillEllipse(h.X, h.Y, 5, 5, th.Home);
            g.StrokeEllipse(h.X, h.Y, 6.5, 6.5, 0xFF000000, 1);
            var lbl = st.MyCall + " " + st.MyLoc;
            var sz = g.MeasureText(lbl, 11, true);
            g.FillRoundRect(h.X + 9, h.Y - sz.Y / 2 - 2, sz.X + 8, sz.Y + 4, 3, 0xE6FFFFFF);
            g.DrawText(lbl, h.X + 13, h.Y - sz.Y / 2, 11, 0xFF111827, true);
        }

        if (st.LayerTropoSpots) DrawTropoSpots(g, st, th, offs);
        DrawLegend(g, st, th, width, height);
        if (st.LayerTropoOwn || st.LayerTropoExt || st.LayerTropoSpots) DrawTropoLegend(g, st, th, width, height, st.LayerTropoOwn, st.LayerTropoExt, st.LayerTropoSpots, 0);
        if (st.LayerStats) DrawStats(g, st, f, width);
    }

    // ------------------------------------------------------------------ [Claude] strati tropo da LIVETROPOVHF (idea di IC8FAX)

    /// <summary>Mappa della linguetta Tropo, come la linguetta Previsioni di LIVETROPOVHF: solo la previsione tropo, il percorso
    /// verso il corrispondente e l'andamento della previsione lungo il percorso nelle prossime ore.</summary>
    public sealed class TropoMapOptions
    {
        public bool Own = true, Ext, Spots = true, Grid = true;
        public LatLon? Rx;
        public string RxLabel = "";
    }
    public TropoMapOptions TropoMap;
    bool _tropoFit = true;
    public void RequestTropoFit() => _tropoFit = true;
    readonly List<(double x0, double x1, double y0, double y1, int hours)> _timeline = new List<(double, double, double, double, int)>();
    public const double TimelineH = 46;

    /// <summary>Ore di scostamento della barra dell'andamento sotto il punto (null fuori dalla barra).</summary>
    public int? TimelineHours(double x, double y)
    {
        foreach (var t in _timeline) if (x >= t.x0 && x < t.x1 && y >= t.y0 && y <= t.y1) return t.hours;
        return null;
    }

    /// <summary>Riquadro della vista sulla zona (latitudini e longitudini) in Mercatore.</summary>
    public void FitBox(double la1, double la2, double lo1, double lo2, double bottom = 0)
    {
        if (!Proj.Forward(la1, lo1, out var x0, out var y0) || !Proj.Forward(la2, lo2, out var x1, out var y1)) { Proj.Fit(); return; }
        double dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
        double h = Math.Max(50, Proj.Height - bottom);
        Proj.Scale = Math.Min(Proj.Width / Math.Max(1e-6, dx), h / Math.Max(1e-6, dy)) * 0.95;
        Proj.ViewCx = (x0 + x1) / 2; Proj.ViewCy = (y0 + y1) / 2 + bottom / 2 / Proj.Scale;
        Proj.Clamp();
    }

    /// <summary>Testo del punto sotto il mouse nella mappa tropo: locatore, distanza e valori della previsione.</summary>
    public string TropoPointText(AppState st, double lat, double lon)
    {
        var ll = new LatLon(lat, lon); var tr = st.Tropo; var t = tr.Time;
        var txt = $"{Locator.FromLatLon(lat, lon)}  ·  {Geo.DistKm(st.Home, ll):N0} km, az {Geo.Azimuth(st.Home, ll):0}°";
        double db = tr.GainDb(lat, lon, t);
        if (!double.IsNaN(db)) txt += "  ·  " + L.F("previsione propria {0:0.0} dB", db);
        double ix = tr.Ext.HasData ? tr.ExtIndex(lat, lon, t) : double.NaN;
        if (!double.IsNaN(ix)) txt += "  ·  " + L.F("Hepburn/F5LEN {0:0.0}", ix);
        return txt;
    }

    static LatLon GcPoint(LatLon a, LatLon b, double f) => f <= 0 ? a : Geo.Destination(a, Geo.Azimuth(a, b), Geo.DistKm(a, b) * f);

    void RenderTropoMap(ICanvas g, AppState st, Theme th, double width, double height)
    {
        Hits.Clear(); _timeline.Clear();
        Blinking = false;
        var o = TropoMap; var tr = st.Tropo;
        Proj.Width = width; Proj.Height = height;
        if (Proj.Kind != ProjKind.Mercator || Proj.Home.Lat != st.Home.Lat || Proj.Home.Lon != st.Home.Lon)
        {
            Proj.Kind = ProjKind.Mercator; Proj.SetHome(st.Home); _tropoFit = true;
        }
        if (_tropoFit && width > 50 && height > 50)
        {
            var b = tr.Area ?? TropoLayer.Box(st.Home);
            FitBox(b.la1, b.la2, b.lo1, b.lo2, TimelineH);
            _tropoFit = false;
        }
        EnsureGeometry();
        var offs = Proj.WorldCopies().ToList();
        g.FillRect(0, 0, width, height, th.MapSea);
        foreach (var off in offs)
            foreach (var l in _land)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.FillPolygon(Proj.ToScreen(l.ring, off), th.MapLand);
        DrawTropo(g, st, offs, o.Own, o.Ext);
        foreach (var off in offs)
        {
            foreach (var l in _borders)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), th.MapBorder, 0.8);
            foreach (var l in _coast)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), th.MapCoast, 0.9);
        }
        if (o.Grid) DrawGrid(g, th, offs);
        if (o.Spots) DrawTropoSpots(g, st, th, offs);

        // percorso verso il corrispondente (cerchio massimo), con il nome e la distanza
        if (o.Rx.HasValue)
        {
            var rx = o.Rx.Value;
            var pts = new List<LatLon>();
            for (int i = 0; i <= 64; i++) pts.Add(GcPoint(st.Home, rx, i / 64.0));
            foreach (var seg in Proj.ProjectLine(pts))
                foreach (var off in offs)
                {
                    var sc = Proj.ToScreen(seg, off);
                    g.DrawPolyline(sc, 0xFFFFFFFF, 4.5);
                    g.DrawPolyline(sc, th.Accent, 2.5);
                }
            if (Proj.Forward(rx.Lat, rx.Lon, out var rxw, out var ryw))
                foreach (var off in offs)
                {
                    var p = Proj.ToScreen(rxw + off, ryw);
                    if (p.X < -20 || p.X > width + 20) continue;
                    g.FillEllipse(p.X, p.Y, 6.5, 6.5, 0xFFFFFFFF);
                    g.FillEllipse(p.X, p.Y, 5, 5, th.Accent);
                    g.StrokeEllipse(p.X, p.Y, 6.5, 6.5, 0xFF000000, 1);
                    var lbl = (o.RxLabel.Length > 0 ? o.RxLabel + " · " : "") + L.F("{0:N0} km", Geo.DistKm(st.Home, rx));
                    var sz = g.MeasureText(lbl, 11, true);
                    g.FillRoundRect(p.X + 9, p.Y - sz.Y / 2 - 2, sz.X + 8, sz.Y + 4, 3, 0xE6FFFFFF);
                    g.DrawText(lbl, p.X + 13, p.Y - sz.Y / 2, 11, 0xFF111827, true);
                }
        }

        // stazione
        foreach (var off in offs)
        {
            Proj.Forward(st.Home.Lat, st.Home.Lon, out var hx, out var hy);
            var h = Proj.ToScreen(hx + off, hy);
            if (h.X < -20 || h.X > width + 20) continue;
            g.FillEllipse(h.X, h.Y, 6.5, 6.5, 0xFFFFFFFF);
            g.FillEllipse(h.X, h.Y, 5, 5, th.Home);
            g.StrokeEllipse(h.X, h.Y, 6.5, 6.5, 0xFF000000, 1);
            var lbl = st.MyCall + " " + st.MyLoc;
            var sz = g.MeasureText(lbl, 11, true);
            g.FillRoundRect(h.X + 9, h.Y - sz.Y / 2 - 2, sz.X + 8, sz.Y + 4, 3, 0xE6FFFFFF);
            g.DrawText(lbl, h.X + 13, h.Y - sz.Y / 2, 11, 0xFF111827, true);
        }

        DrawTimeline(g, st, th, width, height);
        DrawTropoLegend(g, st, th, width, height, o.Own, o.Ext, o.Spots, TimelineH);
    }

    /// <summary>
    /// Andamento della previsione propria nelle prossime 72 ore: guadagno medio lungo il percorso verso il corrispondente
    /// (o nel punto della mia stazione se manca), una casella ogni 3 ore; clic su una casella = ora della mappa.
    /// </summary>
    void DrawTimeline(ICanvas g, AppState st, Theme th, double width, double height)
    {
        var tr = st.Tropo;
        double y0 = height - TimelineH;
        g.FillRect(0, y0, width, TimelineH, Theme.WithAlpha(th.Panel, 240));
        g.DrawLine(0, y0, width, y0, th.Line, 1);
        var rx = TropoMap.Rx;
        string title = rx.HasValue ? L.T("Previsione propria lungo il percorso, prossime 72 ore (clic = ora della mappa)") : L.T("Previsione propria alla mia stazione, prossime 72 ore (clic = ora della mappa)");
        g.DrawText(title, 8, y0 + 3, 10, th.Muted);
        if (!tr.Own.HasData) { g.DrawText(tr.Own.Status, 8, y0 + 20, 10, th.Muted); return; }
        var n = DateTime.UtcNow; var now = new DateTime(n.Year, n.Month, n.Day, n.Hour, 0, 0, DateTimeKind.Utc);
        int count = 25;
        double x = 8, w = (width - 16) / count, yy = y0 + 17, hh = TimelineH - 21;
        var pts = new List<LatLon>();
        if (rx.HasValue) for (int i = 1; i < 12; i++) pts.Add(GcPoint(st.Home, rx.Value, i / 12.0));
        else pts.Add(st.Home);
        for (int k = 0; k < count; k++)
        {
            int hours = k * 3;
            var t = now.AddHours(hours);
            double sum = 0; int nn = 0;
            foreach (var p in pts) { double v = tr.GainDb(p.Lat, p.Lon, t); if (!double.IsNaN(v)) { sum += v; nn++; } }
            double db = nn > 0 ? sum / nn : double.NaN;
            uint col = double.IsNaN(db) ? 0xFFDDDDDD : TropoLayer.GainColor(db) ?? 0xFFEFF2F5;
            g.FillRect(x + 1, yy, w - 2, hh, col);
            if (hours == tr.Hours) g.StrokeRoundRect(x, yy - 1, w, hh + 2, 2, 0xFF111827, 2);
            string lbl = t.Hour == 0 ? t.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture) : t.ToString("HH", System.Globalization.CultureInfo.InvariantCulture);
            g.DrawText(lbl, x + 3, yy + 1, 9, 0xFF333333, t.Hour == 0);
            if (!double.IsNaN(db) && w > 34) g.DrawText(db.ToString("0", System.Globalization.CultureInfo.CurrentCulture), x + 3, yy + hh - 13, 9, 0xFF111111, true);
            _timeline.Add((x, x + w, yy, yy + hh, hours));
            Hits.Add(new HitArea { X = x, Y = yy, W = w, H = hh, Text = $"{t:dd/MM HH}:00 UTC · " + (double.IsNaN(db) ? "—" : L.F("{0:0.0} dB", db)) });
            x += w;
        }
    }

    P2[] CellPoly(double la, double lo, double step, double off)
    {
        var pts = new P2[4];
        double[] las = { la, la, la + step, la + step }, los = { lo, lo + step, lo + step, lo };
        for (int i = 0; i < 4; i++)
        {
            if (!Proj.Forward(las[i], los[i], out var x, out var y)) return null;
            pts[i] = Proj.ToScreen(x + off, y);
        }
        // in azimutale una casella a cavallo del bordo del disco si allunga a dismisura: si salta
        double w = Math.Abs(pts[1].X - pts[0].X) + Math.Abs(pts[2].Y - pts[1].Y);
        if (w > Proj.Width) return null;
        return pts;
    }

    bool OnScreen(P2[] p)
    {
        if (p == null) return false;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var q in p) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
        return !(x1 < 0 || x0 > Proj.Width || y1 < 0 || y0 > Proj.Height);
    }

    void DrawTropo(ICanvas g, AppState st, List<double> offs, bool showOwn, bool showExt)
    {
        var tr = st.Tropo; var t = tr.Time;
        int a = (int)(255 * st.TropoAlpha / 100.0);
        if (showExt && tr.Ext.HasData && Locator.TryToLatLon(st.MyLoc, out var home))
        {
            // Hepburn e F5LEN: indice 0…10, colorato da 3 in su, a caselle di mezzo grado
            var b = tr.Area ?? TropoLayer.Box(home);
            double step = 0.5;
            for (double la = Math.Floor((b.la1 - 8) / step) * step; la < b.la2 + 8; la += step)
                for (double lo = Math.Floor((b.lo1 - 12) / step) * step; lo < b.lo2 + 12; lo += step)
                {
                    if (la < -80 || la > 80) continue;
                    double v = tr.ExtIndex(la + step / 2, lo + step / 2, t);
                    if (double.IsNaN(v) || v < 3) continue;
                    var col = Theme.WithAlpha(TropoLayer.IndexColor(v), a * 3 / 4);
                    foreach (var off in offs) { var p = CellPoly(la, lo, step, off); if (OnScreen(p)) g.FillPolygon(p, col); }
                }
        }
        if (showOwn && tr.Own.HasData)
        {
            var o = tr.Own;
            // caselle di mezzo grado anche se la griglia è più larga: Index interpola tra i punti, come le sfumature di LIVETROPOVHF
            double step = o.Step <= 0.5 ? Math.Max(0.25, o.Step) : 0.5;
            for (double la = o.LatMin; la < o.LatMax; la += step)
                for (double lo = o.LonMin; lo < o.LonMax; lo += step)
                {
                    double db = tr.GainDb(la + step / 2, lo + step / 2, t);
                    if (double.IsNaN(db) || !(TropoLayer.GainColor(db) is uint c)) continue;
                    var col = Theme.WithAlpha(c, a);
                    foreach (var off in offs) { var p = CellPoly(la, lo, step, off); if (OnScreen(p)) g.FillPolygon(p, col); }
                }
            // bordo della zona calcolata: una mappa vuota "perché va tutto normale" si distingue da una senza dati
            var ring = SquareRing(o.LonMin, o.LatMin, o.LonMax - o.LonMin, o.LatMax - o.LatMin);
            var dense = new List<LatLon>();
            for (int i = 0; i < ring.Count - 1; i++)
                for (int k = 0; k < 8; k++)
                    dense.Add(new LatLon(ring[i].Lat + (ring[i + 1].Lat - ring[i].Lat) * k / 8, ring[i].Lon + (ring[i + 1].Lon - ring[i].Lon) * k / 8));
            dense.Add(ring[ring.Count - 1]); dense.Add(ring[0]);
            foreach (var seg in Proj.ProjectLine(dense)) foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), 0xA0555555, 1, true);
        }
    }

    void DrawTropoSpots(ICanvas g, AppState st, Theme th, List<double> offs)
    {
        foreach (var v in st.Tropo.VhfSpots(Math.Max(15, Math.Min(60, st.AgeMin))))
        {
            var col = Theme.WithAlpha(Bands.Color(v.Band), 210);
            DrawPath(g, v.TxPos, v.RxPos, col, offs);
            foreach (var off in offs)
            {
                foreach (var pos in new[] { v.TxPos, v.RxPos })
                {
                    if (!Proj.Forward(pos.Lat, pos.Lon, out var x, out var y)) continue;
                    var p = Proj.ToScreen(x + off, y);
                    if (p.X < -5 || p.Y < -5 || p.X > Proj.Width + 5 || p.Y > Proj.Height + 5) continue;
                    g.FillEllipse(p.X, p.Y, 3, 3, col);
                    g.StrokeEllipse(p.X, p.Y, 3, 3, 0xFF000000, 0.6);
                }
                if (Proj.Forward(v.TxPos.Lat, v.TxPos.Lon, out var tx, out var ty))
                {
                    var p = Proj.ToScreen(tx + off, ty);
                    Hits.Add(new HitArea { X = p.X - 5, Y = p.Y - 5, W = 10, H = 10, Text = $"{v.Tx} → {v.Rx} · {v.FreqKHz / 1000:0.000} MHz {v.Mode} · {v.Km:0} km · {v.Time:HH:mm} UTC", Call = v.Tx, Pos = v.TxPos });
                }
            }
        }
    }

    void DrawTropoLegend(ICanvas g, AppState st, Theme th, double width, double height, bool own, bool ext, bool sp, double bottom)
    {
        var tr = st.Tropo;
        var lines = new List<string>();
        string head = L.F("Tropo {0} MHz · {1:dd/MM HH}:00 UTC", TropoLayer.Bands[tr.BandIndex], tr.Time);
        double w = Math.Max(230, g.MeasureText(head, 11, true).X + 16), h = 22;
        if (own) h += 30;
        if (ext) h += 30;
        if (sp) h += 16;
        string busy = tr.Own.Busy ? tr.Own.Status : tr.ExtBusy ? L.T("Mappe Hepburn e F5LEN: lettura in corso…") : own && !tr.Own.HasData ? tr.Own.Status : ext && !tr.Ext.HasData ? tr.Ext.Status : "";
        if (busy.Length > 0) { h += 16; w = Math.Max(w, Math.Min(420, g.MeasureText(busy, 10).X + 16)); }
        double x = width - w - 10, y = height - h - 10 - bottom;
        g.FillRoundRect(x, y, w, h, 6, Theme.WithAlpha(th.Panel, 235));
        g.StrokeRoundRect(x, y, w, h, 6, th.Line, 1);
        g.DrawText(head, x + 8, y + 5, 11, th.Text, true);
        double yy = y + 22;
        if (own)
        {
            g.DrawText(L.T("Previsione propria (GFS), guadagno in dB"), x + 8, yy, 10, th.Muted); yy += 13;
            double cx = x + 8;
            foreach (var b in TropoLayer.GainBands)
            {
                g.FillRect(cx, yy, 30, 12, b.col);
                g.DrawText(b.lo.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture), cx + 2, yy, 9, 0xFF111111);
                cx += 32;
            }
            yy += 17;
        }
        if (ext)
        {
            g.DrawText(L.T("Hepburn e F5LEN, indice 0–10"), x + 8, yy, 10, th.Muted); yy += 13;
            double cx = x + 8;
            foreach (var v in new[] { 3.0, 4.0, 6.0, 7.0, 8.5 })
            {
                g.FillRect(cx, yy, 30, 12, TropoLayer.IndexColor(v));
                g.DrawText(v.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture), cx + 2, yy, 9, 0xFF111111);
                cx += 32;
            }
            yy += 17;
        }
        if (sp) { g.DrawText(L.F("Spot da 144 MHz in su (cluster): {0}", tr.VhfSpots(Math.Max(15, Math.Min(60, st.AgeMin))).Count), x + 8, yy, 10, th.Muted); yy += 16; }
        if (busy.Length > 0) g.DrawText(busy.Length > 70 ? busy.Substring(0, 70) + "…" : busy, x + 8, yy, 10, th.Muted);
    }

    // ------------------------------------------------------------------ riquadro delle statistiche (in alto a destra)

    void DrawStats(ICanvas g, AppState st, Frame f, double width)
    {
        var s = f.Stats;
        var lines = new List<(string text, uint col, bool bold, double size)>();
        void Ln(string t, uint c = 0xFF111827, bool b = false, double sz = 10.5) => lines.Add((t, c, b, sz));
        string Snr(int? v) => v.HasValue ? (v.Value > 0 ? "+" : "") + v.Value + " dB" : "—";
        void Block(string title, uint col, DirStats d, bool show)
        {
            if (!show) return;
            Ln(L.T(title), col, true, 11);
            if (d.Stations == 0) { Ln("  " + L.T("nessuna stazione"), 0xFF6D6D6D); return; }
            Ln("  " + L.F("{0} stazioni · {1} quadrati · {2} paesi", d.Stations, d.Squares, d.Countries));
            Ln("  " + L.F("più lontana: {0} {1:N0} km", d.MaxCall, d.MaxKm));
            Ln("  " + L.F("migliore: {0} {1}", d.BestCall, Snr(d.BestSnr)));
        }
        Ln(L.F("Statistiche · {0} · ultimi {1}", s.Band, st.AgeMin < 60 ? st.AgeMin + " min" : st.AgeMin / 60 + " h"), 0xFF1E293B, true, 11.5);
        Block("Mi sentono", ColHeardMe, s.HeardMe, st.LayerHeardMe);
        Block("Sento io", ColIHeard, s.IHeard, st.LayerIHeard);
        Block("Mie decodifiche (UDP)", ColDecode, s.Decodes, st.LayerDecodes);
        if (s.BySource.Count > 0) Ln(L.T("Fonti:") + " " + string.Join(", ", s.BySource.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value)), 0xFF374151);
        if (st.LayerLotw)
        {
            Ln(L.F("Quadrati · {0}", f.SquaresTitle), 0xFF1E293B, true, 11);
            if (!s.HasSquares) Ln("  " + L.T("nessun QSO (scarica da LoTW, apri un ADIF o attiva QLog)"), 0xFF6D6D6D);
            else
            {
                Ln("  " + L.F("lavorati {0} · confermati {1} ({2:0}%)", s.SqWorked, s.SqConfirmed, s.SqWorked > 0 ? 100.0 * s.SqConfirmed / s.SqWorked : 0));
                Ln("  " + L.F("LoTW {0} · solo QSL {1} · non confermati {2}", s.SqLotw, s.SqConfirmed - s.SqLotw, s.SqWorked - s.SqConfirmed));
                if (f.SquaresGrey) Ln("  " + L.F("confermati su tutte le bande 80-10 m: {0}", s.SqAllHf));
            }
        }
        Ln(L.F("Aggiornato {0:HH:mm} UTC", f.Utc), 0xFF6D6D6D, false, 9.5);
        double w = 0, h = 8;
        foreach (var l in lines) { var m = g.MeasureText(l.text, l.size, l.bold); w = Math.Max(w, m.X); h += m.Y + 1; }
        w += 16;
        double x = width - w - 10, y = 10;
        g.FillRoundRect(x, y, w, h, 6, 0xEDFFFFFF);
        g.StrokeRoundRect(x, y, w, h, 6, 0xFFC3CBD5, 1);
        double cy = y + 4;
        foreach (var l in lines)
        {
            g.DrawText(l.text, x + 8, cy, l.size, l.col, l.bold);
            cy += g.MeasureText(l.text, l.size, l.bold).Y + 1;
        }
    }

    // ------------------------------------------------------------------ raster (notte, aurora)

    void DrawRaster(ICanvas g, AppState st, Theme th, DateTime utc)
    {
        const int step = 3;
        int w = Math.Max(1, (int)Math.Ceiling(Proj.Width / step)), h = Math.Max(1, (int)Math.Ceiling(Proj.Height / step));
        var key = string.Join("|", Proj.Kind, Proj.Home.Lat, Proj.Home.Lon, Proj.ViewCx.ToString("R", CultureInfo.InvariantCulture), Proj.ViewCy.ToString("R", CultureInfo.InvariantCulture),
            Proj.Scale.ToString("R", CultureInfo.InvariantCulture), w, h, st.LayerGreyline, st.LayerAurora, st.Aurora.Version, st.AuroraAlpha, utc.ToString("yyyyMMddHHmm"), th.Key,
            st.LayerCoverage, st.Coverage?.Version ?? 0, st.CoverageAlpha);
        if (key != _rasterKey || _raster == null)
        {
            var sub = Sun.Subsolar(utc);
            var px = new uint[w * h];
            uint night = th.Night & 0x00FFFFFF;
            double aMax = st.AuroraAlpha / 100.0;
            var cov = st.LayerCoverage ? st.Coverage : null;
            double cMax = st.CoverageAlpha / 100.0;
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    Proj.ToWorld(x * step + step / 2.0, y * step + step / 2.0, out var wx, out var wy);
                    if (!Proj.Inverse(wx, wy, out var lat, out var lon)) continue;
                    double a = 0; uint col = night; double r = 0, gg = 0, b = 0;
                    if (cov != null)
                    {
                        // copertura VOACAP: colore dell'SNR previsto (come i fumetti) dove si arriva al SNR richiesto
                        var (snr, rel) = cov.At(lat, lon);
                        if (!double.IsNaN(snr) && !double.IsNaN(rel) && rel >= 0.1 && snr >= cov.ReqSnr - 3)
                        {
                            uint cc = SnrColor(snr);
                            r = (cc >> 16) & 255; gg = (cc >> 8) & 255; b = cc & 255;
                            a = cMax * Math.Min(1.0, 0.25 + 0.75 * rel);
                        }
                    }
                    if (st.LayerGreyline)
                    {
                        double el = Sun.Elevation(sub, lat, lon);
                        if (el < 0.0)
                        {
                            // la notte sopra la copertura
                            double na = 0.16 + 0.30 * Math.Min(1.0, -el / 18.0);
                            double nr = (night >> 16) & 255, ng = (night >> 8) & 255, nb = night & 255;
                            double ta = na + a * (1 - na);
                            if (ta > 0) { r = (nr * na + r * a * (1 - na)) / ta; gg = (ng * na + gg * a * (1 - na)) / ta; b = (nb * na + b * a * (1 - na)) / ta; }
                            a = ta;
                        }
                    }
                    if (st.LayerAurora && st.Aurora.Valid)
                    {
                        double v = st.Aurora.At(lat, lon);
                        if (v >= 3)
                        {
                            // verde → giallo → rosso con la probabilità
                            double t = Math.Min(1.0, (v - 3) / 60.0);
                            double ar = t < 0.5 ? 40 + 2 * t * 215 : 255, ag = t < 0.5 ? 220 : 220 - (t - 0.5) * 2 * 180, ab = 60 * (1 - t);
                            double aa = Math.Min(1.0, 0.25 + v / 70.0) * aMax;
                            // composizione "sopra" la notte
                            double na = aa + a * (1 - aa);
                            if (na > 0)
                            {
                                r = (ar * aa + r * a * (1 - aa)) / na; gg = (ag * aa + gg * a * (1 - aa)) / na; b = (ab * aa + b * a * (1 - aa)) / na;
                                a = na;
                            }
                        }
                    }
                    if (a <= 0) continue;
                    px[y * w + x] = ((uint)(a * 255) << 24) | ((uint)r << 16) | ((uint)gg << 8) | (uint)b;
                }
            });
            _raster = px; _rw = w; _rh = h; _rasterKey = key;
        }
        g.DrawImage(_raster, _rw, _rh, 0, 0, _rw * step, _rh * step);
    }

    /// <summary>Verde tratteggiato: le linee a un'ora dal terminatore sul lato del giorno.</summary>
    public const uint HourLineColor = 0xFF2E9E4F;

    void DrawTerminator(ICanvas g, Theme th, DateTime utc, List<double> offs)
    {
        var sub = Sun.Subsolar(utc);
        // linee verdi: dove il Sole tramonta fra un'ora (terminatore di fra un'ora, lato ancora in luce)
        // e dove è sorto da un'ora (terminatore di un'ora fa, lato già in luce)
        var later = utc.AddHours(1); var earlier = utc.AddHours(-1);
        SunLine(g, Sun.Subsolar(later), sub, HourLineColor, L.F("Fra 1 ora qui tramonta il sole (alle {0} UTC)", later.ToString("HH:mm", CultureInfo.InvariantCulture)), offs, true);
        SunLine(g, Sun.Subsolar(earlier), sub, HourLineColor, L.F("Qui il sole è sorto 1 ora fa (alle {0} UTC)", earlier.ToString("HH:mm", CultureInfo.InvariantCulture)), offs, true);
        // terminatore di adesso
        SunLine(g, sub, null, Theme.WithAlpha(th.Terminator, 200), L.T("Terminatore: qui il sole sorge o tramonta adesso"), offs, false);
        // punto subsolare
        foreach (var off in offs)
        {
            Proj.Forward(sub.Lat, sub.Lon, out var x, out var y);
            var p = Proj.ToScreen(x + off, y);
            g.FillEllipse(p.X, p.Y, 6, 6, 0xFFFFC107);
            g.StrokeEllipse(p.X, p.Y, 6, 6, 0xFFB26A00, 1.2);
        }
    }

    /// <summary>Il cerchio a 90° dal punto subsolare <paramref name="ring"/>; con <paramref name="dayOnly"/> se ne tiene solo la parte
    /// dove adesso c'è luce (Sole sopra l'orizzonte rispetto a <paramref name="now"/>). Passando il mouse sulla linea esce il fumetto.</summary>
    void SunLine(ICanvas g, LatLon ring, LatLon? now, uint color, string tip, List<double> offs, bool dayOnly)
    {
        var runs = new List<List<LatLon>>();
        List<LatLon> cur = null;
        bool first = false, last = false;
        for (int az = 0; az <= 360; az++)
        {
            var p = Geo.Destination(ring, az, Math.PI / 2 * Geo.EarthKm);
            bool keep = !dayOnly || now == null || Sun.Elevation(now.Value, p.Lat, p.Lon) > 0;
            if (az == 0) first = keep;
            if (az == 360) last = keep;
            if (keep) { if (cur == null) { cur = new List<LatLon>(); runs.Add(cur); } cur.Add(p); }
            else cur = null;
        }
        // il primo e l'ultimo tratto sono lo stesso pezzo di cerchio (azimut 0 = 360): si uniscono
        if (runs.Count > 1 && first && last)
        {
            runs[runs.Count - 1].AddRange(runs[0].Skip(1));
            runs.RemoveAt(0);
        }
        foreach (var run in runs)
        {
            if (run.Count < 2) continue;
            foreach (var seg in Proj.ProjectLine(run))
                foreach (var off in offs)
                {
                    var pts = Proj.ToScreen(seg, off);
                    g.DrawPolyline(pts, color, 1.6, true);
                    for (int i = 0; i < pts.Length; i += 2)
                        Hits.Add(new HitArea { X = pts[i].X - 5, Y = pts[i].Y - 5, W = 10, H = 10, Text = tip });
                }
        }
    }

    // ------------------------------------------------------------------ KC2G

    void DrawKc2g(ICanvas g, AppState st, Theme th, List<double> offs)
    {
        var k = st.Kc2g;
        int alpha = (int)(st.Kc2gAlpha / 100.0 * 255);
        foreach (var c in k.Contours)
        {
            var col = Theme.WithAlpha(c.Color, alpha);
            foreach (var line in c.Lines)
            {
                foreach (var seg in Proj.ProjectLine(line))
                {
                    foreach (var off in offs)
                    {
                        var sp = Proj.ToScreen(seg, off);
                        g.DrawPolyline(sp, col, 1.6);
                        // etichetta al centro dei tratti lunghi
                        if (sp.Length > 40)
                        {
                            var m = sp[sp.Length / 2];
                            if (m.X > 0 && m.X < Proj.Width && m.Y > 0 && m.Y < Proj.Height)
                            {
                                var sz = g.MeasureText(c.Label, 10, true);
                                g.FillRoundRect(m.X - sz.X / 2 - 3, m.Y - sz.Y / 2 - 1, sz.X + 6, sz.Y + 2, 3, Theme.WithAlpha(0xFFFFFFFF, (int)(alpha * 0.85)));
                                g.DrawText(c.Label, m.X - sz.X / 2, m.Y - sz.Y / 2, 10, Theme.WithAlpha(c.Color, Math.Max(alpha, 200)), true);
                            }
                        }
                    }
                }
            }
        }
        foreach (var s in k.Stations)
        {
            foreach (var off in offs)
            {
                Proj.Forward(s.Pos.Lat, s.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -10 || p.X > Proj.Width + 10 || p.Y < -10 || p.Y > Proj.Height + 10) continue;
                var txt = ((int)Math.Round(s.Value)).ToString(CultureInfo.InvariantCulture);
                var sz = g.MeasureText(txt, 9, true);
                double r = Math.Max(sz.X, sz.Y) / 2 + 3;
                g.FillEllipse(p.X, p.Y, r, r, Theme.WithAlpha(0xFFFFFFFF, (int)(alpha * (0.4 + 0.6 * s.Confidence))));
                g.StrokeEllipse(p.X, p.Y, r, r, Theme.WithAlpha(0xFF374151, alpha), 1);
                g.DrawText(txt, p.X - sz.X / 2, p.Y - sz.Y / 2, 9, Theme.WithAlpha(0xFF111827, Math.Max(alpha, 180)), true);
                Hits.Add(new HitArea { X = p.X - r, Y = p.Y - r, W = 2 * r, H = 2 * r, Text = L.F("KC2G ionosonda {0}: {1} {2:0.0} MHz (affidabilità {3:0.00})", s.Name, k.Metric == "fof2" ? "foF2" : "MUF(D)", s.Value, s.Confidence) });
            }
        }
    }

    // ------------------------------------------------------------------ griglia

    void DrawGrid(ICanvas g, Theme th, List<double> offs)
    {
        // campi 20°×10°; quadrati 2°×1° quando la scala lo permette
        Proj.Forward(0, 2, out var ax, out _); Proj.Forward(0, 0, out var bx, out _);
        bool squares = Proj.Kind == ProjKind.Mercator ? Math.Abs(ax - bx) * Proj.Scale > 14 : Proj.Scale > 2500;
        var colF = Theme.WithAlpha(th.MapGrid, 200);
        var colS = Theme.WithAlpha(th.MapGrid, 90);
        double lonStep = squares ? 2 : 20, latStep = squares ? 1 : 10;
        for (double lon = -180; lon <= 180; lon += lonStep)
        {
            bool field = Math.Abs(lon % 20) < 1e-9;
            var pts = new List<LatLon>();
            for (double lat = -84; lat <= 84; lat += 2) pts.Add(new LatLon(lat, lon));
            foreach (var seg in Proj.ProjectLine(pts)) foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), field ? colF : colS, field ? 0.9 : 0.5);
        }
        for (double lat = -80; lat <= 80; lat += latStep)
        {
            bool field = Math.Abs(lat % 10) < 1e-9;
            var pts = new List<LatLon>();
            for (double lon = -180; lon <= 180; lon += 2) pts.Add(new LatLon(lat, lon));
            foreach (var seg in Proj.ProjectLine(pts)) foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), field ? colF : colS, field ? 0.9 : 0.5);
        }
        // etichette dei campi
        for (int fx = 0; fx < 18; fx++)
            for (int fy = 1; fy < 17; fy++)
            {
                var lbl = new string(new[] { (char)('A' + fx), (char)('A' + fy) });
                double lon = fx * 20 - 180 + 10, lat = fy * 10 - 90 + 5;
                foreach (var off in offs)
                {
                    Proj.Forward(lat, lon, out var x, out var y);
                    var p = Proj.ToScreen(x + off, y);
                    if (p.X < 0 || p.X > Proj.Width || p.Y < 0 || p.Y > Proj.Height) continue;
                    var sz = g.MeasureText(lbl, 11, true);
                    g.DrawText(lbl, p.X - sz.X / 2, p.Y - sz.Y / 2, 11, Theme.WithAlpha(th.MapGridLabel, 150), true);
                }
            }
    }

    // [Claude] call area di tutti i prefissi (idea di IC8FAX): zone numerate (W1…W0, VE1…, JA1…, VK1…, I0…I9, EA1…, PY1…, UA1…UA0, BY1…,
    // XE1…, ZL1…, G/GM/GW/GI) con i confini interni tratteggiati, e il prefisso principale degli altri paesi DXCC (cty.dat)
    public const uint ColCallArea = 0xFFB4532A;
    static readonly HashSet<string> AreaCountries = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "United States", "Canada", "Japan", "Australia", "Brazil", "European Russia", "Asiatic Russia", "Kaliningrad", "China", "Spain",
        "Balearic Islands", "Canary Islands", "Ceuta & Melilla", "Italy", "Sardinia", "Mexico", "New Zealand", "England", "Scotland", "Wales", "Northern Ireland"
    };

    void DrawCallAreas(ICanvas g, AppState st, Theme th, List<double> offs)
    {
        var line = Theme.WithAlpha(ColCallArea, 200);
        foreach (var off in offs)
            foreach (var l in _areas)
                if (Visible(l.x0, l.y0, l.x1, l.y1, off)) g.DrawPolyline(Proj.ToScreen(l.line, off), line, 1.0, true);
        var placed = new List<(double x, double y, double w, double h)>();
        bool Free(double x, double y, double w, double h)
        {
            foreach (var r in placed) if (x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y) return false;
            return true;
        }
        void Label(string text, LatLon pos, double size, bool bold, uint col)
        {
            if (!Proj.Forward(pos.Lat, pos.Lon, out var wx, out var wy)) return;
            foreach (var off in offs)
            {
                var p = Proj.ToScreen(wx + off, wy);
                var sz = g.MeasureText(text, size, bold);
                double x = p.X - sz.X / 2, y = p.Y - sz.Y / 2;
                if (x < 0 || y < 0 || x + sz.X > Proj.Width || y + sz.Y > Proj.Height || !Free(x - 2, y - 1, sz.X + 4, sz.Y + 2)) continue;
                placed.Add((x - 2, y - 1, sz.X + 4, sz.Y + 2));
                g.FillRoundRect(x - 2, y - 1, sz.X + 4, sz.Y + 2, 3, Theme.WithAlpha(th.Page, 170));
                g.DrawText(text, x, y, size, col, bold);
            }
        }
        foreach (var a in BaseMap.CallAreaLabels) Label(a.label, a.pos, 10, true, ColCallArea);
        foreach (var e in st.Cty.Entities)
            if (e.Prefix.Length > 0 && !AreaCountries.Contains(e.Name)) Label(e.Prefix, new LatLon(e.Lat, e.Lon), 9, false, Theme.WithAlpha(th.Text, 200));
    }

    static List<LatLon> SquareRing(double lon0, double lat0, double w, double h)
    {
        var r = new List<LatLon>();
        for (int i = 0; i <= 4; i++) r.Add(new LatLon(lat0, lon0 + w * i / 4));
        for (int i = 1; i <= 2; i++) r.Add(new LatLon(lat0 + h * i / 2, lon0 + w));
        for (int i = 3; i >= 0; i--) r.Add(new LatLon(lat0 + h, lon0 + w * i / 4));
        r.Add(new LatLon(lat0 + h / 2, lon0));
        return r;
    }

    void DrawSquares(ICanvas g, AppState st, Frame f, List<double> offs)
    {
        foreach (var si in f.Squares.Values)
        {
            if (!Locator.SquareOrigin(si.Grid, out var lon0, out var lat0)) continue;
            var ring = Proj.ProjectRing(SquareRing(lon0, lat0, 2, 1));
            if (ring == null) continue;
            var col = st.Lotw.ColorOf(si, f.SquaresGrey);
            foreach (var off in offs)
            {
                var sp = Proj.ToScreen(ring, off);
                var b = Box(sp);
                if (b.Item3 < 0 || b.Item1 > Proj.Width || b.Item4 < 0 || b.Item2 > Proj.Height) continue;
                g.FillPolygon(sp, col);
                if (b.Item3 - b.Item1 > 26)
                {
                    var sz = g.MeasureText(si.Grid, 9, false);
                    if (sz.X < b.Item3 - b.Item1 - 2)
                        g.DrawText(si.Grid, (b.Item1 + b.Item3) / 2 - sz.X / 2, (b.Item2 + b.Item4) / 2 - sz.Y / 2, 9, 0xC0000000, false);
                }
                var stato = L.T(f.SquaresGrey && si.AllHf ? "confermato su tutte le bande 80-10 m" : si.Lotw ? "confermato LoTW" : si.Qsl ? "confermato con QSL" : "lavorato, non confermato");
                Hits.Add(new HitArea { X = b.Item1, Y = b.Item2, W = b.Item3 - b.Item1, H = b.Item4 - b.Item2, Text = $"LoTW {si.Grid}: {si.Qsos} QSO, {stato}" });
            }
        }
    }

    void DrawPath(ICanvas g, LatLon a, LatLon b, uint col, List<double> offs)
    {
        var pts = Geo.GreatCircle(a, b, 48);
        foreach (var seg in Proj.ProjectLine(pts))
            foreach (var off in offs) g.DrawPolyline(Proj.ToScreen(seg, off), col, 1.5);
    }

    public const uint ColSP = 0xFF7B2CBF, ColLP = 0xFFE36414;

    /// <summary>Traiettoria breve (SP, linea piena) e lunga (LP, tratteggiata) dalla stazione di casa a quella cliccata,
    /// con azimut e distanza; passando il mouse sulle linee esce il fumetto.</summary>
    void DrawSpLp(ICanvas g, AppState st, LatLon home, LatLon dx, string call, List<double> offs)
    {
        double km = Geo.DistKm(home, dx), az = Geo.Azimuth(home, dx);
        double circ = 2 * Math.PI * Geo.EarthKm, lpKm = circ - km, lpAz = (az + 180) % 360;
        string tipSp = L.F("SP (via breve) verso {0}: azimut {1:0}°, {2:N0} km", call, az, km);
        string tipLp = L.F("LP (via lunga) verso {0}: azimut {1:0}°, {2:N0} km", call, lpAz, lpKm);
        void Trace(double azim, double dist, uint col, bool dash, string tip)
        {
            int n = Math.Max(16, (int)(dist / 150));
            var pts = new List<LatLon>(n + 1);
            for (int i = 0; i <= n; i++) pts.Add(Geo.Destination(home, azim, dist * i / n));
            foreach (var seg in Proj.ProjectLine(pts))
                foreach (var off in offs)
                {
                    var sp = Proj.ToScreen(seg, off);
                    g.DrawPolyline(sp, Theme.WithAlpha(0xFFFFFFFF, 170), 4.2);
                    g.DrawPolyline(sp, col, 2.4, dash);
                    for (int i = 0; i < sp.Length; i += 2) Hits.Add(new HitArea { X = sp[i].X - 5, Y = sp[i].Y - 5, W = 10, H = 10, Text = tip });
                }
        }
        Trace(lpAz, lpKm, ColLP, true, tipLp);
        Trace(az, km, ColSP, false, tipSp);
        // etichetta vicino alla stazione
        foreach (var off in offs)
        {
            Proj.Forward(dx.Lat, dx.Lon, out var x, out var y);
            var p = Proj.ToScreen(x + off, y);
            if (p.X < 0 || p.X > Proj.Width || p.Y < 0 || p.Y > Proj.Height) continue;
            var t1 = L.F("SP {0:0}° · {1:N0} km", az, km);
            var t2 = L.F("LP {0:0}° · {1:N0} km", lpAz, lpKm);
            var s1 = g.MeasureText(t1, 10, true); var s2 = g.MeasureText(t2, 10, true);
            double w = Math.Max(s1.X, s2.X) + 10, h = s1.Y + s2.Y + 6, bx = Math.Min(p.X + 10, Proj.Width - w - 2), by = Math.Max(2, p.Y + 10);
            g.FillRoundRect(bx, by, w, h, 4, 0xEEFFFFFF);
            g.StrokeRoundRect(bx, by, w, h, 4, 0xFF9CA3AF, 1);
            g.DrawText(t1, bx + 5, by + 2, 10, ColSP, true);
            g.DrawText(t2, bx + 5, by + 3 + s1.Y, 10, ColLP, true);
        }
    }

    void DrawQLog(ICanvas g, Frame f, List<double> offs)
    {
        foreach (var q in f.QLog)
        {
            uint col = q.Lotw ? 0xFF00AF00 : q.Qsl ? 0xFF1E5AFF : 0xFFFF8C00;
            foreach (var off in offs)
            {
                Proj.Forward(q.Pos.Lat, q.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (p.X < -5 || p.X > Proj.Width + 5 || p.Y < -5 || p.Y > Proj.Height + 5) continue;
                g.FillRect(p.X - 3, p.Y - 3, 6, 6, Theme.WithAlpha(col, 210));
                g.StrokePolygon(new[] { new P2(p.X - 3, p.Y - 3), new P2(p.X + 3, p.Y - 3), new P2(p.X + 3, p.Y + 3), new P2(p.X - 3, p.Y + 3) }, 0xFF1F2937, 0.8);
                Hits.Add(new HitArea { X = p.X - 4, Y = p.Y - 4, W = 8, H = 8, Text = $"QLog {q.Call}: {q.Qsos} QSO ({q.Bands}){(q.Lotw ? ", LoTW" : q.Qsl ? ", QSL" : "")}{(q.Approx ? " — " + L.T("posizione del paese (cty.dat)") : "")}" });
            }
        }
    }

    void DrawAzimuthRing(ICanvas g, Theme th, P2 c, double rad)
    {
        // tacche ogni 10° e cardinali, distanze ogni 5000 km
        for (int az = 0; az < 360; az += 10)
        {
            double a = az * Geo.D2R;
            double l = az % 90 == 0 ? 10 : 5;
            g.DrawLine(c.X + Math.Sin(a) * rad, c.Y - Math.Cos(a) * rad, c.X + Math.Sin(a) * (rad + l), c.Y - Math.Cos(a) * (rad + l), th.MapCoast, 1);
            if (az % 30 == 0)
            {
                var t = az.ToString(CultureInfo.InvariantCulture) + "°";
                var sz = g.MeasureText(t, 10, false);
                g.DrawText(t, c.X + Math.Sin(a) * (rad + 20) - sz.X / 2, c.Y - Math.Cos(a) * (rad + 20) - sz.Y / 2, 10, th.Text, false);
            }
        }
        for (int km = 5000; km < 20000; km += 5000)
        {
            double r = km / (Math.PI * Geo.EarthKm) * rad;
            g.StrokeEllipse(c.X, c.Y, r, r, Theme.WithAlpha(th.MapGrid, 120), 0.8);
            g.DrawText(km.ToString("N0", CultureInfo.GetCultureInfo("it-IT")) + " km", c.X + 3, c.Y - r + 1, 9, Theme.WithAlpha(th.MapGridLabel, 220), false);
        }
    }

    // ------------------------------------------------------------------ fumetti

    static bool Overlaps(List<(double x, double y, double w, double h)> placed, double x, double y, double w, double h)
    {
        foreach (var r in placed) if (x < r.x + r.w && x + w > r.x && y < r.y + r.h && y + h > r.y) return true;
        return false;
    }

    /// <summary>Cerca un posto libero per un'etichetta w×h vicino al punto (sopra, sopra a destra, sopra a sinistra, a destra…).</summary>
    bool FindSpot(List<(double x, double y, double w, double h)> placed, P2 p, double w, double h, out double bx, out double by)
    {
        var cand = new[]
        {
            (p.X - w / 2, p.Y - h - 12), (p.X + 6, p.Y - h - 10), (p.X - w - 6, p.Y - h - 10), (p.X + 12, p.Y - h / 2),
            (p.X - w - 12, p.Y - h / 2), (p.X - w / 2, p.Y + 12), (p.X + 6, p.Y + 10), (p.X - w - 6, p.Y + 10),
            (p.X - w / 2, p.Y - h - 30), (p.X + 24, p.Y - h / 2), (p.X - w - 24, p.Y - h / 2), (p.X - w / 2, p.Y + 30),
        };
        foreach (var c in cand)
        {
            if (c.Item1 < 2 || c.Item2 < 2 || c.Item1 + w > Proj.Width - 2 || c.Item2 + h > Proj.Height - 2) continue;
            if (!Overlaps(placed, c.Item1, c.Item2, w, h)) { bx = c.Item1; by = c.Item2; return true; }
        }
        bx = by = 0;
        return false;
    }

    static P2 Nearest(double x, double y, double w, double h, P2 p)
    {
        double cx = Math.Max(x, Math.Min(x + w, p.X)), cy = Math.Max(y, Math.Min(y + h, p.Y));
        return new P2(cx, cy);
    }

    /// <summary>Indicatore della banda: pallino con anello bianco, così si stacca dal colore dell'SNR sotto.</summary>
    static void BandDot(ICanvas g, AppState st, string band, double x, double y, double r = 4)
    {
        if (!st.ShowBandColors || string.IsNullOrEmpty(band)) return;
        g.FillEllipse(x, y, r + 1.4, r + 1.4, 0xFFFFFFFF);
        g.FillEllipse(x, y, r, r, Bands.Color(band));
        g.StrokeEllipse(x, y, r + 1.4, r + 1.4, 0xFF374151, 0.7);
    }

    void DrawSpots(ICanvas g, AppState st, Frame f, List<SpotItem> spots, List<double> offs, List<(double x, double y, double w, double h)> placed)
    {
        // prima tutti i punti, poi i fumetti sopra
        var todo = new List<(SpotItem s, P2 p)>();
        foreach (var s in spots)
            foreach (var off in offs)
            {
                Proj.Forward(s.Pos.Lat, s.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (Proj.Kind == ProjKind.Azimuthal && Math.Sqrt(x * x + y * y) > 1.0001) continue;
                if (p.X < -5 || p.X > Proj.Width + 5 || p.Y < -5 || p.Y > Proj.Height + 5) continue;
                var border = s.Dir == SpotDir.HeardMe ? ColHeardMe : ColIHeard;
                g.FillEllipse(p.X, p.Y, 3.5, 3.5, SnrScale.Color(s.Snr, s.Source, s.Mode));
                g.StrokeEllipse(p.X, p.Y, 3.5, 3.5, border, 1.4);
                todo.Add((s, p));
            }
        foreach (var t in todo)
        {
            var s = t.s; var p = t.p;
            var border = s.Dir == SpotDir.HeardMe ? ColHeardMe : ColIHeard;
            var fill = SnrScale.Color(s.Snr, s.Source, s.Mode);
            var fg = Lum(fill) > 150 ? 0xFF111827 : 0xFFFFFFFF;
            var snr = SnrScale.Text(s.Snr) + (s.Snr.HasValue ? " dB" : "");
            var call = s.Other;
            var sz1 = g.MeasureText(snr, 12, true);
            var sz2 = st.BubbleCalls ? g.MeasureText(call, 9, false) : new P2(0, 0);
            double w = Math.Max(sz1.X, sz2.X) + 10, h = sz1.Y + (st.BubbleCalls ? sz2.Y : 0) + 5;
            var tip = $"{L.T(s.Dir == SpotDir.HeardMe ? "Mi sente" : "Sento")} {call} — {SnrScale.Text(s.Snr)} dB · {s.Band} {s.Mode} {s.FreqKHz:0.0} kHz · {s.Source} · {s.Time:HH:mm} UTC · {s.Km:N0} km, az {s.Az:0}°" +
                      (s.PosApprox ? " · " + L.T("posizione del paese (cty.dat)") : s.PosSource == "call3" ? " · " + L.T("posizione da CALL3.TXT") : "") + (s.OtherGrid != "" ? " · " + s.OtherGrid : "");
            var g4 = Grid4(s.OtherGrid, s.Pos, s.PosApprox);
            bool isNew = NewSquare(st, f, call, g4, out var blink);
            if (isNew) tip += " · ★ " + L.F("quadrato nuovo {0}", g4);
            tip += " · " + L.T("doppio clic: chiama la stazione");
            if (!FindSpot(placed, p, w, h, out var bx, out var by))
            {
                BandDot(g, st, s.Band, p.X + 4, p.Y - 4, 2.2);
                Hits.Add(new HitArea { X = p.X - 5, Y = p.Y - 5, W = 10, H = 10, Text = tip, Call = call, Grid = g4, Pos = s.Pos });
                continue;
            }
            placed.Add((bx, by, w, h));
            if (blink && BlinkOn)
            {
                g.FillRoundRect(bx - 4, by - 4, w + 8, h + 8, 7, Theme.WithAlpha(ColNewSquare, 90));
                g.StrokeRoundRect(bx - 4, by - 4, w + 8, h + 8, 7, ColNewSquare, 3);
            }
            // coda del fumetto: triangolo dal bordo più vicino al punto
            var n = Nearest(bx, by, w, h, p);
            double dx = p.X - n.X, dy = p.Y - n.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 1)
            {
                double ux = -dy / len * 4, uy = dx / len * 4;
                double ix = n.X - dx / len * 3, iy = n.Y - dy / len * 3;
                var tri = new[] { new P2(ix + ux, iy + uy), new P2(p.X, p.Y), new P2(ix - ux, iy - uy) };
                g.FillPolygon(tri, border);
            }
            g.FillRoundRect(bx, by, w, h, 4, fill);
            g.StrokeRoundRect(bx, by, w, h, 4, border, 1.8, s.PosApprox);
            g.DrawText(snr, bx + (w - sz1.X) / 2, by + 2, 12, fg, true);
            if (st.BubbleCalls) g.DrawText(call, bx + (w - sz2.X) / 2, by + 2 + sz1.Y - 1, 9, fg, false);
            BandDot(g, st, s.Band, bx + 1, by + 1);
            Hits.Add(new HitArea { X = bx, Y = by, W = w, H = h, Text = tip, Call = call, Grid = g4, Pos = s.Pos });
            Hits.Add(new HitArea { X = p.X - 5, Y = p.Y - 5, W = 10, H = 10, Text = tip, Call = call, Grid = g4, Pos = s.Pos });
        }
    }

    /// <summary>Le mie decodifiche: nuvoletta ovale con le bollicine (forma diversa dai fumetti degli spot).</summary>
    void DrawDecodes(ICanvas g, AppState st, Frame f, List<double> offs, List<(double x, double y, double w, double h)> placed)
    {
        foreach (var d in f.Decodes.OrderByDescending(x => x.Snr))
            foreach (var off in offs)
            {
                Proj.Forward(d.Pos.Lat, d.Pos.Lon, out var x, out var y);
                var p = Proj.ToScreen(x + off, y);
                if (Proj.Kind == ProjKind.Azimuthal && Math.Sqrt(x * x + y * y) > 1.0001) continue;
                if (p.X < -5 || p.X > Proj.Width + 5 || p.Y < -5 || p.Y > Proj.Height + 5) continue;
                var fill = SnrScale.Color(d.Snr, "UDP", d.Mode);
                var fg = Lum(fill) > 150 ? 0xFF111827 : 0xFFFFFFFF;
                // rombo sul punto
                g.FillPolygon(new[] { new P2(p.X, p.Y - 5), new P2(p.X + 5, p.Y), new P2(p.X, p.Y + 5), new P2(p.X - 5, p.Y) }, fill);
                g.StrokePolygon(new[] { new P2(p.X, p.Y - 5), new P2(p.X + 5, p.Y), new P2(p.X, p.Y + 5), new P2(p.X - 5, p.Y) }, ColDecode, 1.4);
                var snr = SnrScale.Text(d.Snr);
                var sz1 = g.MeasureText(snr, 12, true);
                var sz2 = st.BubbleCalls ? g.MeasureText(d.Call, 9, false) : new P2(0, 0);
                double w = Math.Max(sz1.X, sz2.X) + 22, h = sz1.Y + (st.BubbleCalls ? sz2.Y : 0) + 8;
                var tip = $"{L.T("Mia decodifica")} {d.Call} — {snr} dB · {d.Band} {d.Mode} · {d.Time:HH:mm} UTC · {d.Km:N0} km, az {d.Az:0}° · \"{d.Message}\"" + (d.PosApprox ? " · " + L.T("posizione del paese (cty.dat)") : "");
                var g4 = Grid4(d.Grid, d.Pos, d.PosApprox);
                bool isNew = NewSquare(st, f, d.Call, g4, out var blink);
                if (isNew) tip += " · ★ " + L.F("quadrato nuovo {0}", g4);
                tip += " · " + L.T("doppio clic: chiama la stazione");
                if (!FindSpot(placed, p, w, h + 8, out var bx, out var by))
                {
                    BandDot(g, st, d.Band, p.X + 5, p.Y - 5, 2.2);
                    Hits.Add(new HitArea { X = p.X - 6, Y = p.Y - 6, W = 12, H = 12, Text = tip, Call = d.Call, Grid = g4, Pos = d.Pos });
                    continue;
                }
                placed.Add((bx, by, w, h + 8));
                // la nuvoletta sta nella parte del riquadro lontana dal punto, le bollicine verso il punto
                bool above = by + (h + 8) / 2 < p.Y;
                double ey = above ? by : by + 8;
                var n = Nearest(bx, ey, w, h, p);
                for (int i = 1; i <= 2; i++)
                {
                    double t = i / 3.0;
                    double cx = p.X + (n.X - p.X) * t, cy = p.Y + (n.Y - p.Y) * t;
                    double r = 1.6 + i * 1.2;
                    g.FillEllipse(cx, cy, r, r, fill);
                    g.StrokeEllipse(cx, cy, r, r, ColDecode, 1.2);
                }
                if (blink && BlinkOn)
                {
                    g.FillEllipse(bx + w / 2, ey + h / 2, w / 2 + 5, h / 2 + 5, Theme.WithAlpha(ColNewSquare, 90));
                    g.StrokeEllipse(bx + w / 2, ey + h / 2, w / 2 + 5, h / 2 + 5, ColNewSquare, 3);
                }
                g.FillEllipse(bx + w / 2, ey + h / 2, w / 2, h / 2, fill);
                g.StrokeEllipse(bx + w / 2, ey + h / 2, w / 2, h / 2, ColDecode, 1.8);
                g.DrawText(snr, bx + (w - sz1.X) / 2, ey + 4, 12, fg, true);
                if (st.BubbleCalls) g.DrawText(d.Call, bx + (w - sz2.X) / 2, ey + 3 + sz1.Y, 9, fg, false);
                BandDot(g, st, d.Band, bx + w * 0.146, ey + h * 0.146);
                Hits.Add(new HitArea { X = bx, Y = ey, W = w, H = h, Text = tip, Call = d.Call, Grid = g4, Pos = d.Pos });
                Hits.Add(new HitArea { X = p.X - 6, Y = p.Y - 6, W = 12, H = 12, Text = tip, Call = d.Call, Grid = g4, Pos = d.Pos });
            }
    }

    // ------------------------------------------------------------------ legenda

    /// <summary>Colore dell'SNR come nei fumetti e nella legenda.</summary>
    public static uint SnrColor(double snr) =>
        snr >= 0 ? 0xFFD62839 : snr >= -6 ? 0xFFF08A3C : snr >= -12 ? 0xFFE8D24A : snr >= -17 ? 0xFF5BC07A : snr >= -21 ? 0xFF27A08A : 0xFF3B82C4;

    void DrawLegend(ICanvas g, AppState st, Theme th, double width, double height)
    {
        var items = new List<(uint col, string txt)>
        {
            (0xFFD62839, "≥ 0"), (0xFFF08A3C, "-1…-6"), (0xFFE8D24A, "-7…-12"), (0xFF5BC07A, "-13…-17"), (0xFF27A08A, "-18…-21"), (0xFF3B82C4, "< -21"),
        };
        double x = 10, y = height - 10;
        var cv = st.LayerCoverage ? st.Coverage : null;
        // bande presenti sulla mappa, quando si vedono tutte
        var bands = new List<string>();
        if (st.ShowBandColors)
        {
            var fr = st.Current;
            IEnumerable<string> bb = Enumerable.Empty<string>();
            if (st.LayerHeardMe) bb = bb.Concat(fr.HeardMe.Select(s => s.Band));
            if (st.LayerIHeard) bb = bb.Concat(fr.IHeard.Select(s => s.Band));
            if (st.LayerDecodes) bb = bb.Concat(fr.Decodes.Select(d => d.Band));
            bands = bb.Where(b => !string.IsNullOrEmpty(b)).Distinct().OrderBy(Bands.Order).ToList();
        }
        double boxH = (bands.Count > 0 ? 16 : 0) + 16 + 16 + 18 + (st.LayerLotw ? 16 : 0) + (st.LayerCoverage ? 16 : 0);
        double boxW = 8;
        foreach (var it in items) boxW += 14 + g.MeasureText(it.txt, 10, false).X + 8;
        boxW = Math.Max(boxW, 330);
        double bandW = 8;
        foreach (var b in bands) bandW += 13 + g.MeasureText(b, 10, false).X + 8;
        boxW = Math.Max(boxW, bandW);
        string covText = "";
        if (st.LayerCoverage)
        {
            covText = cv == null ? L.T("Copertura VOACAP: calcolo in corso…")
                : L.F("Copertura VOACAP {0}, {1:00} UTC, {2} {3:0} W, SSN {4:0}: SNR previsto dove si arriva a {5} dB", cv.Band, cv.Hour, cv.Mode, cv.PowerW, cv.Ssn,
                      (cv.ReqSnr >= 0 ? "+" : "") + cv.ReqSnr.ToString("0", CultureInfo.InvariantCulture))
                  + (st.CoverageBusy ? " · " + L.T("aggiornamento…") : "");
            boxW = Math.Max(boxW, g.MeasureText(covText, 10, false).X + 14);
        }
        y -= boxH;
        g.FillRoundRect(x, y, boxW, boxH, 5, 0xE6FFFFFF);
        g.StrokeRoundRect(x, y, boxW, boxH, 5, 0xFFC3CBD5, 1);
        g.DrawText(L.T("SNR dB (RBN CW: dB sul rumore)"), x + 6, y + 2, 10, 0xFF374151, true);
        double cx = x + 6;
        foreach (var it in items)
        {
            g.FillRoundRect(cx, y + 19, 11, 11, 2, it.col);
            g.DrawText(it.txt, cx + 14, y + 18, 10, 0xFF111827, false);
            cx += 14 + g.MeasureText(it.txt, 10, false).X + 8;
        }
        cx = x + 6;
        double ly = y + 34;
        void Item(uint border, string t, bool cloud)
        {
            if (cloud) { g.FillEllipse(cx + 7, ly + 6, 7, 5, 0xFFFFFFFF); g.StrokeEllipse(cx + 7, ly + 6, 7, 5, border, 1.6); }
            else { g.FillRoundRect(cx, ly + 1, 14, 10, 2, 0xFFFFFFFF); g.StrokeRoundRect(cx, ly + 1, 14, 10, 2, border, 1.6); }
            t = L.T(t);
            g.DrawText(t, cx + 18, ly - 1, 10, 0xFF111827, false);
            cx += 18 + g.MeasureText(t, 10, false).X + 12;
        }
        if (st.LayerHeardMe) Item(ColHeardMe, "mi sentono", false);
        if (st.LayerIHeard) Item(ColIHeard, "sento io", false);
        if (st.LayerDecodes) Item(ColDecode, "mie decodifiche (UDP)", true);
        if (bands.Count > 0)
        {
            ly += 16; cx = x + 6;
            foreach (var b in bands)
            {
                BandDot(g, st, b, cx + 5, ly + 6);
                g.DrawText(b, cx + 13, ly - 1, 10, 0xFF111827, false);
                cx += 13 + g.MeasureText(b, 10, false).X + 8;
            }
        }
        if (st.LayerLotw)
        {
            ly += 16; cx = x + 6;
            void Sq(uint col, string t) { t = L.T(t); g.FillRect(cx, ly + 1, 12, 10, col | 0x60000000); g.DrawText(t, cx + 16, ly - 1, 10, 0xFF111827, false); cx += 16 + g.MeasureText(t, 10, false).X + 10; }
            Sq(LotwLog.ColWorked, "lavorato"); Sq(LotwLog.ColLotw, "LoTW"); Sq(LotwLog.ColQsl, "QSL");
            if (st.Current.SquaresGrey) Sq(LotwLog.ColAllHf, "tutte 80-10 m");
        }
        if (st.LayerCoverage)
        {
            ly += 16;
            g.DrawText(covText, x + 6, ly - 1, 10, 0xFF111827, false);
        }
    }
}
