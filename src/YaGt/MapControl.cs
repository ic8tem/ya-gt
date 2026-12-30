using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace YaGt.Core.Gui;

/// <summary>La mappa: rotella = zoom sul punto, trascinamento = spostamento, doppio clic = vista intera.</summary>
public sealed class MapControl : Control
{
    public readonly MapRenderer Renderer = new MapRenderer();
    public AppState State;
    public Theme MapTheme = YaGt.Core.Theme.Get("chiaro");
    /// <summary>Testo dell'elemento sotto il mouse ("" se niente).</summary>
    public event Action<string> HoverChanged;

    Point _last;
    bool _drag;
    string _hover = "";

    /// <summary>Esito della richiesta di chiamata (doppio clic su un fumetto), da mostrare nella barra in basso.</summary>
    public event Action<string> CallRequested;
    /// <summary>[Claude] Mappa della linguetta Tropo: clic su un punto (corrispondente) e sulla barra dell'andamento (ore).</summary>
    public event Action<LatLon> PointClicked;
    public event Action<int> TimelineClicked;
    readonly Avalonia.Threading.DispatcherTimer _blink;

    public MapControl()
    {
        ClipToBounds = true;
        Focusable = true;
        // i fumetti dei quadrati nuovi lampeggiano: si ridisegna ogni mezzo secondo solo se ce n'è qualcuno
        _blink = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _blink.Tick += (_, _) => { if (Renderer.Blinking) InvalidateVisual(); };
        _blink.Start();
    }

    HitArea CallHit(double x, double y)
    {
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Call != "" && Renderer.Hits[i].Contains(x, y)) return Renderer.Hits[i];
        return null;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (State == null) return;
        try
        {
            Renderer.Render(new AvaloniaCanvas(context), State, MapTheme, Bounds.Width, Bounds.Height);
        }
        catch (Exception ex) { ErrorLog.Write("disegno della mappa", ex); }
    }

    public void ResetView()
    {
        Renderer.Proj.Width = Bounds.Width; Renderer.Proj.Height = Bounds.Height;
        if (Renderer.TropoMap != null) Renderer.RequestTropoFit(); else Renderer.Proj.Fit();
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var p = Renderer.Proj;
        bool first = p.Width < 10 || e.PreviousSize.Width < 10;
        p.Width = e.NewSize.Width; p.Height = e.NewSize.Height;
        if (first) p.Fit(); else p.Clamp();
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var pt = e.GetPosition(this);
        Renderer.Proj.ZoomAt(pt.X, pt.Y, e.Delta.Y > 0 ? 1.25 : 0.8);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.ClickCount == 2)
        {
            var pt = e.GetPosition(this);
            var h = State != null ? CallHit(pt.X, pt.Y) : null;
            if (h != null) CallRequested?.Invoke(State.RequestCall(h.Call, h.Grid)); else ResetView();
            return;
        }
        _last = e.GetPosition(this);
        _down = _last;
        _drag = true;
        e.Pointer.Capture(this);
    }

    Point _down;

    /// <summary>Clic senza trascinare: sul fumetto sceglie la stazione per la traiettoria SP/LP, fuori la toglie.</summary>
    void Select(double x, double y)
    {
        if (State == null) return;
        if (Renderer.TropoMap != null)
        {
            var hrs = Renderer.TimelineHours(x, y);
            if (hrs.HasValue) { TimelineClicked?.Invoke(hrs.Value); return; }
            if (WorldAt(x, y, out var ll)) PointClicked?.Invoke(ll);
            return;
        }
        HitArea h = null;
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Pos.HasValue && Renderer.Hits[i].Contains(x, y)) { h = Renderer.Hits[i]; break; }
        State.SelCall = h?.Call ?? ""; State.SelPos = h?.Pos;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var up = e.GetPosition(this);
        if (_drag && Math.Abs(up.X - _down.X) < 4 && Math.Abs(up.Y - _down.Y) < 4 && e.InitialPressMouseButton == MouseButton.Left) Select(up.X, up.Y);
        _drag = false;
        e.Pointer.Capture(null);
    }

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

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pt = e.GetPosition(this);
        if (_drag)
        {
            Renderer.Proj.Pan(pt.X - _last.X, pt.Y - _last.Y);
            _last = pt;
            InvalidateVisual();
            return;
        }
        string text = "";
        for (int i = Renderer.Hits.Count - 1; i >= 0; i--)
            if (Renderer.Hits[i].Contains(pt.X, pt.Y)) { text = Renderer.Hits[i].Text; break; }
        if (text == "" && State != null && Renderer.TropoMap != null && WorldAt(pt.X, pt.Y, out var tl))
            text = Renderer.TropoPointText(State, tl.Lat, tl.Lon);
        else if (text == "" && State != null)
        {
            var p = Renderer.Proj;
            p.ToWorld(pt.X, pt.Y, out var wx, out var wy);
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
            ToolTip.SetTip(this, text.Length > 0 && Renderer.Hits.Any(h => h.Text == text) ? text : null);
            ToolTip.SetIsOpen(this, text.Length > 0 && Renderer.Hits.Any(h => h.Text == text));
            HoverChanged?.Invoke(text);
        }
    }
}
