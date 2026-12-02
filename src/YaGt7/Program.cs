using System.Drawing;
using System.Net;
using System.Windows.Forms;

namespace YaGt.Core.Win7;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) ErrorLog.Fatal(ex); };
        TaskScheduler.UnobservedTaskException += (_, e) => { ErrorLog.Write("attività", e.Exception); e.SetObserved(); };
        Application.ThreadException += (_, e) => ErrorLog.Write("finestra", e.Exception);
        // Windows 7: TLS 1.2 va chiesto esplicitamente (LoTW, NOAA, KC2G, PSKReporter usano HTTPS)
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var st = new AppState();
            W.SetFactor(st.UiFactor);
            bool skip = Environment.GetEnvironmentVariable("YAGT_SKIPSTART") == "1" && st.MyCall != "" && Locator.IsValid6(st.MyLoc);
            if (!skip)
                using (var f = new StartForm(st))
                    if (f.ShowDialog() != DialogResult.OK) return;
            using (var m = new MainForm(st)) Application.Run(m);
            st.Shutdown();
        }
        catch (Exception ex) { ErrorLog.Fatal(ex); }
    }
}

/// <summary>Colori e aiuti per le finestre WinForms (tema di YA-NEC).</summary>
public static class W
{
    public static Theme Th = Theme.Get("chiaro");
    public static Color C(uint c) => Color.FromArgb(unchecked((int)c));
    // ---------------- carattere Inter (come YA-NEC), incluso nel programma, e grandezza dell'interfaccia ----------------
    static readonly System.Drawing.Text.PrivateFontCollection _pfc = new System.Drawing.Text.PrivateFontCollection();
    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

    /// <summary>Inter (SIL OFL), caricato dalle risorse; se non si carica, Segoe UI.</summary>
    public static readonly FontFamily Family = LoadInter();

    static FontFamily LoadInter()
    {
        try
        {
            var asm = typeof(W).Assembly;
            foreach (var n in new[] { "YaGt.Fonts.Inter-Regular.ttf", "YaGt.Fonts.Inter-Bold.ttf" })
                using (var st = asm.GetManifestResourceStream(n))
                {
                    if (st == null) continue;
                    var b = new byte[st.Length];
                    int r = 0; while (r < b.Length) { int k = st.Read(b, r, b.Length - r); if (k <= 0) break; r += k; }
                    // la memoria resta assegnata per tutta la vita del programma (GDI+ e GDI la leggono da li')
                    IntPtr p = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(b.Length);
                    System.Runtime.InteropServices.Marshal.Copy(b, 0, p, b.Length);
                    _pfc.AddMemoryFont(p, b.Length);
                    uint cnt = 0;
                    AddFontMemResourceEx(p, (uint)b.Length, IntPtr.Zero, ref cnt);   // per le scritte dei controlli (GDI)
                }
            var f = _pfc.Families.FirstOrDefault(x => x.Name == "Inter");
            if (f != null) return f;
        }
        catch { }
        return new FontFamily("Segoe UI");
    }

    /// <summary>Fattore dei caratteri: 8/9 (Inter 8 al posto di Segoe UI 9) per la grandezza scelta (80-150%).</summary>
    public static double Factor = 8.0 / 9.0;

    /// <summary>Carattere Inter; size e' la grandezza "storica" in Segoe UI, ridotta e scalata da Factor.</summary>
    public static Font MakeFont(double size, FontStyle style = FontStyle.Regular) => new Font(Family, (float)Math.Max(5, size * Factor), style);

    public static Font Ui { get; private set; } = MakeFont(9);
    public static Font UiBold { get; private set; } = MakeFont(9, FontStyle.Bold);

    public static void SetFactor(double f)
    {
        Factor = f;
        Ui = MakeFont(9); UiBold = MakeFont(9, FontStyle.Bold);
        Theme.TextScale = f;
    }

    public static Icon AppIcon()
    {
        try
        {
            var asm = typeof(W).Assembly;
            var n = asm.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith("ya-gt.ico", StringComparison.OrdinalIgnoreCase));
            if (n == null) return null;
            using (var s = asm.GetManifestResourceStream(n)) return new Icon(s);
        }
        catch { return null; }
    }

    public static Image Logo()
    {
        try
        {
            var asm = typeof(W).Assembly;
            var n = asm.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith("ya-gt-256.png", StringComparison.OrdinalIgnoreCase));
            if (n == null) return null;
            using (var s = asm.GetManifestResourceStream(n)) return new Bitmap(Image.FromStream(s));
        }
        catch { return null; }
    }

    public static Label Label(string t, bool bold = false, uint? color = null, int width = 0)
    {
        var l = new Label { Text = t, AutoSize = width == 0, Font = bold ? UiBold : Ui, ForeColor = C(color ?? Th.Text), Margin = new Padding(3, 6, 3, 3) };
        if (width > 0) { l.Width = width; l.Height = 32; }
        return l;
    }

    public static Button Button(string t, Action click, bool accent = false)
    {
        var b = new Button { Text = t, AutoSize = true, Font = Ui, FlatStyle = FlatStyle.Flat, BackColor = C(accent ? Th.Accent : 0xFFFFFFFF), ForeColor = C(accent ? Th.AccentFg : Th.Text), Margin = new Padding(3, 2, 3, 2), Padding = new Padding(6, 1, 6, 1) };
        b.FlatAppearance.BorderColor = C(Th.Line);
        b.Click += (_, _) => click();
        return b;
    }

    public static CheckBox Check(string t, bool value, Action<bool> changed, ToolTip tip = null, string tipText = null)
    {
        var c = new CheckBox { Text = t, Checked = value, AutoSize = true, Font = Ui, ForeColor = C(Th.Text), Margin = new Padding(3, 1, 3, 1) };
        c.CheckedChanged += (_, _) => changed(c.Checked);
        if (tip != null && tipText != null) tip.SetToolTip(c, L.T(tipText));
        return c;
    }

    public static ComboBox Combo(IEnumerable<string> items, int selected, Action<int> changed, int width)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Ui, Width = width, Margin = new Padding(3, 3, 3, 3) };
        foreach (var i in items) c.Items.Add(L.T(i));
        if (c.Items.Count > 0) c.SelectedIndex = Math.Max(0, Math.Min(c.Items.Count - 1, selected));
        c.SelectedIndexChanged += (_, _) => { if (c.SelectedIndex >= 0) changed(c.SelectedIndex); };
        GuardWheel(c);
        return c;
    }

    /// <summary>
    /// Base comune IC8TEM (V6): in Windows la rotella va al campo che ha il fuoco anche se il mouse è altrove; così scorrendo un
    /// pannello si cambierebbe una tendina o un cursore per sbaglio. Qui la rotella cambia il campo solo col mouse sopra (dopo
    /// averlo cliccato); altrimenti fa scorrere il pannello sotto il mouse.
    /// </summary>
    public static void GuardWheel(Control c)
    {
        c.MouseWheel += (_, e) =>
        {
            if (c is ComboBox cb && cb.DroppedDown) return;
            if (c.ClientRectangle.Contains(c.PointToClient(Cursor.Position))) return;
            if (e is HandledMouseEventArgs h) h.Handled = true;
            // scorre il pannello che sta sotto il mouse
            var p = c.FindForm()?.GetChildAtPoint(c.FindForm().PointToClient(Cursor.Position));
            Control under = p;
            while (under != null)
            {
                var deeper = under.GetChildAtPoint(under.PointToClient(Cursor.Position));
                if (deeper == null) break;
                under = deeper;
            }
            for (var x = under; x != null; x = x.Parent)
                if (x is ScrollableControl sc && sc.AutoScroll && sc.VerticalScroll.Visible)
                {
                    int v = sc.VerticalScroll.Value - Math.Sign(e.Delta) * Math.Max(20, sc.VerticalScroll.SmallChange * 3);
                    sc.AutoScrollPosition = new Point(-sc.AutoScrollPosition.X, Math.Max(0, v));
                    break;
                }
        };
    }

    /// <summary>Traduce i testi fissi di una finestra appena costruita (titolo, scritte, pulsanti, caselle): la chiave è la frase italiana.</summary>
    public static void Translate(Control root)
    {
        if (L.Code == "it" || root == null) return;
        root.Text = L.T(root.Text);
        foreach (Control c in root.Controls) if (!(c is TextBox) && !(c is ComboBox)) Translate(c);
    }

    public static void Open(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }
}
