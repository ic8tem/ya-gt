// Antenne pronte di YA-GT: dipolo, V invertita, verticali, Yagi, Moxon, quad e delta loop.
// Ogni antenna è un insieme di fili divisi in segmenti con la loro corrente (in lunghezze d'onda). Il campo lontano è la
// somma dei segmenti; sul suolo piatto si aggiunge l'immagine pesata con i coefficienti di Fresnel (orizzontale e verticale)
// del suolo scelto, normalizzando la potenza con l'immagine sul suolo perfetto (cosi' contano altezza e accoppiamento col suolo).
// Le correnti delle Yagi vengono dal metodo delle impedenze mutue (induced EMF, correnti sinusoidali): progetti ottimizzati
// con quel metodo per il massimo guadagno con buon rapporto avanti/indietro; i valori sono scritti qui sotto.
// Moxon, quad e delta sono modelli semplificati (correnti a onda stazionaria, la Moxon con lo zero all'indietro).
using System.Numerics;

namespace YaGt.Core.Prop;

public static class AntModels
{
    public const int Iso = 0, Dipole = 1, InvV = 2, Vert14 = 3, Vert58 = 4, Yagi2 = 5, Yagi6 = 9, Moxon = 10, Quad = 11, Delta = 12, File = 13, VoaLib = 14;
    public static readonly string[] Names =
    {
        "Isotropa", "Dipolo", "V invertita", "Verticale λ/4", "Verticale 5/8 λ", "Yagi 2 el.", "Yagi 3 el.", "Yagi 4 el.",
        "Yagi 5 el.", "Yagi 6 el.", "Moxon", "Quad (1 el.)", "Delta loop", "File VOACAP", "Antenna di VOACAP",
    };
    public static readonly string[] GroundNames = { "Mare", "Suolo buono", "Suolo medio", "Suolo scarso" };
    public static readonly double[] GroundEps = { 81, 20, 13, 5 };
    public static readonly double[] GroundSigma = { 5, 0.03, 0.005, 0.001 };
    /// <summary>Perdite nel suolo della verticale a terra con i radiali (dB), per tipo di suolo.</summary>
    static readonly double[] VertLossDb = { 0, 0.5, 1, 2 };

    public static bool IsVertical(int m) => m == Vert14 || m == Vert58;
    /// <summary>Antenna a polarizzazione orizzontale (vale per il calcolo del terreno reale).</summary>
    public static bool IsHorizontal(int m) => m >= Dipole && m <= Delta && !IsVertical(m);
    public static bool IsModel(int m) => m >= Dipole && m <= Delta;

    const double K = 2 * Math.PI;

    public struct Seg { public double X, Y, Z, Ux, Uy, Uz, Len; public Complex I; }

    // Yagi ottimizzate col metodo delle impedenze mutue (raggio 0,0005 λ): semilunghezze, posizioni sul boom, correnti
    // riferite all'elemento alimentato (il secondo). Guadagni in spazio libero: 6,6 / 8,4 / 9,6 / 10,7 / 12,0 dBi.
    static readonly double[][] YH =
    {
        new[] { 0.2491, 0.2400 },
        new[] { 0.2506, 0.2400, 0.2321 },
        new[] { 0.2503, 0.2400, 0.2352, 0.2200 },
        new[] { 0.2472, 0.2400, 0.2355, 0.2290, 0.2190 },
        new[] { 0.2497, 0.2400, 0.2355, 0.2252, 0.2307, 0.2288 },
    };
    static readonly double[][] YX =
    {
        new[] { -0.0750, 0.0750 },
        new[] { -0.1833, 0.0167, 0.1667 },
        new[] { -0.2725, -0.0925, 0.0575, 0.3075 },
        new[] { -0.3720, -0.1920, -0.0420, 0.1780, 0.4280 },
        new[] { -0.4783, -0.2983, -0.1483, 0.0517, 0.3017, 0.5717 },
    };
    static readonly double[][] YIR =
    {
        new[] { -0.56763, 1.0 },
        new[] { -0.21851, 1.0, -0.66416 },
        new[] { -0.23280, 1.0, -0.75391, -0.14255 },
        new[] { -0.32380, 1.0, -0.62912, -0.32268, 0.32832 },
        new[] { -0.26760, 1.0, -0.76705, -0.22728, 0.56529, -0.21752 },
    };
    static readonly double[][] YII =
    {
        new[] { 0.40319, 0.0 },
        new[] { 0.17093, 0.0, -0.42432 },
        new[] { 0.20507, 0.0, -0.56814, 0.36933 },
        new[] { 0.19033, 0.0, -0.55148, 0.44689, 0.11456 },
        new[] { 0.10965, 0.0, -0.32179, 0.17594, 0.21433, -0.38103 },
    };

    /// <summary>Filo da p0 a p1 diviso in segmenti di al massimo 0,02 λ; cur(s) = corrente a distanza s (λ) da p0.</summary>
    static void Wire(List<Seg> l, double x0, double y0, double z0, double x1, double y1, double z1, Func<double, Complex> cur)
    {
        double dx = x1 - x0, dy = y1 - y0, dz = z1 - z0, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (len < 1e-9) return;
        int n = Math.Max(2, (int)Math.Ceiling(len / 0.02));
        double sl = len / n;
        for (int i = 0; i < n; i++)
        {
            double t = (i + 0.5) / n;
            l.Add(new Seg { X = x0 + dx * t, Y = y0 + dy * t, Z = z0 + dz * t, Ux = dx / len, Uy = dy / len, Uz = dz / len, Len = sl, I = cur(len * t) });
        }
    }

    /// <summary>Elemento orizzontale lungo y, centrato in (x, 0, z), semilunghezza h, corrente sinusoidale di valore massimo im.</summary>
    static void Element(List<Seg> l, double x, double z, double h, Complex im)
    {
        Wire(l, x, -h, z, x, h, z, s => im * Math.Sin(K * (h - Math.Abs(s - h))));
    }

    static readonly Dictionary<string, Seg[]> _geom = new Dictionary<string, Seg[]>();

    /// <summary>
    /// Segmenti dell'antenna (lunghezze in λ). hL = altezza in λ del centro (dipolo, Yagi, Moxon, loop), del vertice (V invertita)
    /// o della base (verticali). x = direzione del lobo, z = in alto, suolo a z = 0.
    /// </summary>
    public static Seg[] Geometry(int m, double hL)
    {
        string key = m + "|" + Math.Round(hL, 4);
        lock (_geom) if (_geom.TryGetValue(key, out var g)) return g;
        var l = new List<Seg>();
        switch (m)
        {
            case Dipole:
                Element(l, 0, Math.Max(0.005, hL), 0.24, 1);
                break;
            case InvV:
            {
                double z = Math.Max(0.01, hL), arm = 0.245;
                // bracci a 30 gradi sotto l'orizzontale (angolo al vertice 120), meno se le punte toccherebbero terra
                double slope = Math.Min(30 * Math.PI / 180, Math.Asin(Math.Max(0, Math.Min(1, (z - 0.005) / arm))));
                double cy = arm * Math.Cos(slope), cz = arm * Math.Sin(slope);
                Wire(l, 0, 0, z, 0, cy, z - cz, s => Math.Sin(K * (arm - s)));
                Wire(l, 0, 0, z, 0, -cy, z - cz, s => -Math.Sin(K * (arm - s)));   // stessa corrente, verso opposto sul filo
                break;
            }
            case Vert14:
            case Vert58:
            {
                double hh = m == Vert14 ? 0.25 : 0.625, z = Math.Max(0, hL);
                Wire(l, 0, 0, z, 0, 0, z + hh, s => Math.Sin(K * (hh - s)));
                break;
            }
            case Moxon:
            {
                // misure tipiche di una Moxon (MoxGen, filo sottile): A larghezza, B coda dell'alimentato, D coda del riflettore, E profondità
                double A = 0.3637, B = 0.0499, D = 0.0713, E = 0.1274, z = Math.Max(0.005, hL);
                double xd = E / 2, xr = -E / 2, ld = A / 2 + B, lr = A / 2 + D;
                var dr = new List<Seg>(); var rf = new List<Seg>();
                foreach (int sg in new[] { 1, -1 })
                {
                    Wire(dr, xd, 0, z, xd, sg * A / 2, z, s => sg * Math.Sin(K * (ld - s)));
                    Wire(dr, xd, sg * A / 2, z, xd - B, sg * A / 2, z, s => sg * Math.Sin(K * (ld - A / 2 - s)));
                    Wire(rf, xr, 0, z, xr, sg * A / 2, z, s => sg * Math.Sin(K * (lr - s)));
                    Wire(rf, xr, sg * A / 2, z, xr + D, sg * A / 2, z, s => sg * Math.Sin(K * (lr - A / 2 - s)));
                }
                // corrente del riflettore scelta per lo zero all'indietro (a 30 dB circa, come una Moxon accordata)
                Far(dr.ToArray(), 0, Math.PI, out _, out var ed);
                Far(rf.ToArray(), 0, Math.PI, out _, out var er);
                var c = er.Magnitude < 1e-12 ? Complex.Zero : -ed / er * 0.97;
                l.AddRange(dr);
                foreach (var sgm in rf) { var q = sgm; q.I *= c; l.Add(q); }
                break;
            }
            case Quad:
            case Delta:
            {
                // loop verticale nel piano y-z, alimentato al centro del lato basso: corrente a onda stazionaria cos(2π s / P)
                double[][] pts;
                if (m == Quad)
                {
                    double a = 0.255 / 2;
                    pts = new[] { new[] { 0.0, -a }, new[] { a, -a }, new[] { a, a }, new[] { -a, a }, new[] { -a, -a }, new[] { 0.0, -a } };
                }
                else
                {
                    double side = 1.02 / 3, ht = side * Math.Sqrt(3) / 2, zb = -ht / 3, za = 2 * ht / 3;
                    pts = new[] { new[] { 0.0, zb }, new[] { side / 2, zb }, new[] { 0.0, za }, new[] { -side / 2, zb }, new[] { 0.0, zb } };
                }
                double low = pts.Min(p => p[1]);
                double z = Math.Max(hL, -low + 0.005);
                double per = 0;
                for (int i = 0; i + 1 < pts.Length; i++) per += Math.Sqrt(Math.Pow(pts[i + 1][0] - pts[i][0], 2) + Math.Pow(pts[i + 1][1] - pts[i][1], 2));
                double s0 = 0;
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    double len = Math.Sqrt(Math.Pow(pts[i + 1][0] - pts[i][0], 2) + Math.Pow(pts[i + 1][1] - pts[i][1], 2));
                    double off = s0;
                    Wire(l, 0, pts[i][0], z + pts[i][1], 0, pts[i + 1][0], z + pts[i + 1][1], s => Math.Cos(K * (off + s) / per));
                    s0 += len;
                }
                break;
            }
            default:
                if (m >= Yagi2 && m <= Yagi6)
                {
                    int n = m - Yagi2;
                    double z = Math.Max(0.005, hL);
                    for (int i = 0; i < YH[n].Length; i++) Element(l, YX[n][i], z, YH[n][i], new Complex(YIR[n][i], YII[n][i]));
                }
                break;
        }
        var arr = l.ToArray();
        lock (_geom) { if (_geom.Count > 400) _geom.Clear(); _geom[key] = arr; }
        return arr;
    }

    /// <summary>Campo lontano (componenti θ e φ, senza costanti) nella direzione di elevazione el e azimut az (radianti, az rispetto al lobo).</summary>
    public static void Far(Seg[] segs, double el, double az, out Complex eth, out Complex eph, bool image = false)
    {
        double ce = Math.Cos(el), se = Math.Sin(el), ca = Math.Cos(az), sa = Math.Sin(az);
        double rx = ce * ca, ry = ce * sa, rz = se;
        double thx = se * ca, thy = se * sa, thz = -ce, phx = -sa, phy = ca;
        double tr = 0, ti = 0, pr = 0, pi = 0;
        foreach (var s in segs)
        {
            double z = image ? -s.Z : s.Z, ux = image ? -s.Ux : s.Ux, uy = image ? -s.Uy : s.Uy, uz = s.Uz;
            double ph = K * (rx * s.X + ry * s.Y + rz * z);
            double c = Math.Cos(ph) * s.Len, sn = Math.Sin(ph) * s.Len;
            double er = s.I.Real * c - s.I.Imaginary * sn, ei = s.I.Real * sn + s.I.Imaginary * c;
            double ft = ux * thx + uy * thy + uz * thz, fp = ux * phx + uy * phy;
            tr += er * ft; ti += ei * ft; pr += er * fp; pi += ei * fp;
        }
        eth = new Complex(tr, ti); eph = new Complex(pr, pi);
    }

    static readonly Dictionary<string, double> _norm = new Dictionary<string, double>();

    /// <summary>Potenza irradiata / 4π: sul suolo perfetto (semisfera, con l'immagine) oppure in spazio libero (sfera intera).</summary>
    static double Norm(int m, double hL, bool pec)
    {
        string key = m + "|" + Math.Round(hL, 4) + "|" + pec;
        lock (_norm) if (_norm.TryGetValue(key, out var v)) return v;
        var segs = Geometry(m, hL);
        const int ne = 60, na = 120;
        double de = (pec ? Math.PI / 2 : Math.PI) / ne, da = 2 * Math.PI / na, sum = 0;
        for (int i = 0; i < ne; i++)
        {
            double el = (pec ? 0 : -Math.PI / 2) + (i + 0.5) * de, w = Math.Cos(el) * de * da;
            for (int j = 0; j < na; j++)
            {
                double az = j * da;
                Far(segs, el, az, out var t, out var p);
                if (pec)
                {
                    Far(segs, el, az, out var ti, out var pi, true);
                    t += ti; p += pi;
                }
                sum += (t.Real * t.Real + t.Imaginary * t.Imaginary + p.Real * p.Real + p.Imaginary * p.Imaginary) * w;
            }
        }
        double res = sum / (4 * Math.PI);
        lock (_norm) { if (_norm.Count > 400) _norm.Clear(); _norm[key] = res; }
        return res;
    }

    static void Fresnel(double el, int ground, double fMHz, out Complex rh, out Complex rv)
    {
        double lam = 299.792458 / fMHz;
        var ec = new Complex(GroundEps[ground], -60 * GroundSigma[ground] * lam);
        double s = Math.Sin(el), c = Math.Cos(el);
        var root = Complex.Sqrt(ec - c * c);
        rh = (s - root) / (s + root);
        rv = (ec * s - root) / (ec * s + root);
    }

    /// <summary>Guadagno (dBi) sul suolo piatto: elevazione e azimut (rispetto al lobo) in gradi.</summary>
    public static double GainDb(int m, double fMHz, double heightM, int ground, double elDeg, double offDeg)
    {
        if (!IsModel(m)) return 0;
        ground = Math.Max(0, Math.Min(GroundNames.Length - 1, ground));
        double lam = 299.792458 / fMHz, hL = Math.Max(0, heightM) / lam;
        var segs = Geometry(m, hL);
        double el = Math.Max(0.05, Math.Min(90, elDeg)) * Math.PI / 180, az = offDeg * Math.PI / 180;
        Far(segs, el, az, out var t, out var p);
        Far(segs, el, az, out var ti, out var pi, true);
        Fresnel(el, ground, fMHz, out var rh, out var rv);
        t += rv * ti; p -= rh * pi;
        double u = t.Real * t.Real + t.Imaginary * t.Imaginary + p.Real * p.Real + p.Imaginary * p.Imaginary;
        double g = u / Norm(m, hL, true);
        double db = g > 1e-6 ? 10 * Math.Log10(g) : -60;
        if (IsVertical(m)) db -= heightM <= 1 ? VertLossDb[ground] : 0.5;
        return Math.Max(-40, db);
    }

    /// <summary>
    /// Campo orizzontale (φ) in spazio libero, normalizzato al guadagno, nel piano verticale che passa per l'azimut off (gradi);
    /// el in gradi da -180 a 180 (oltre 90 = all'indietro). La fase è riferita al centro dell'antenna: per il calcolo del terreno.
    /// </summary>
    public static Func<double, Complex> FreeField(int m, double fMHz, double heightM, double offDeg)
    {
        double lam = 299.792458 / fMHz, hL = Math.Max(0, heightM) / lam;
        var src = Geometry(m, hL);
        double z0 = Math.Max(0.005, hL);
        var segs = src.Select(s => { var q = s; q.Z -= z0; return q; }).ToArray();
        double norm = Math.Sqrt(Norm(m, hL, false));
        // tabella a passi di 0,25 gradi da -180 a 180
        var tab = new Complex[1441];
        double az = offDeg * Math.PI / 180;
        for (int i = 0; i < tab.Length; i++)
        {
            double el = (-180 + i * 0.25) * Math.PI / 180;
            Far(segs, el, az, out _, out var p);
            tab[i] = p / norm;
        }
        return elDeg =>
        {
            double e = elDeg;
            while (e > 180) e -= 360;
            while (e < -180) e += 360;
            double x = (e + 180) * 4;
            int i = Math.Min(1439, Math.Max(0, (int)x));
            double f = x - i;
            return tab[i] + (tab[i + 1] - tab[i]) * f;
        };
    }

    public static string Describe(int m, double heightM)
    {
        if (m == Iso) return L.T("isotropa (0 dBi)");
        if (m == File) return L.T("file VOACAP");
        if (m == VoaLib) return L.T("antenna di VOACAP");
        return IsVertical(m) && heightM <= 1 ? L.F("{0} a terra", L.T(Names[m])) : L.F("{0} a {1:0} m", L.T(Names[m]), heightM);
    }
}

/// <summary>Antenna pronta sul suolo piatto, come antenna del motore VOACAP (guadagni memorizzati per frequenza e azimut).</summary>
public sealed class ModelAntenna : IVoaAntenna
{
    public readonly int Model, Ground;
    public readonly double HeightM;
    public bool Rotating = true;
    public double BearingDeg;
    readonly Dictionary<string, double[]> _cache = new Dictionary<string, double[]>();

    public ModelAntenna(int model, double heightM, int ground) { Model = model; HeightM = heightM; Ground = ground; }

    /// <summary>Guadagni per elevazione 0..90 a passi di 0,25 gradi, verso l'azimut off (gradi interi).</summary>
    public double[] Pattern(double freqMHz, int off)
    {
        string key = freqMHz.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "|" + off;
        lock (_cache) if (_cache.TryGetValue(key, out var r)) return r;
        var g = new double[361];
        for (int q = 0; q <= 360; q++) g[q] = AntModels.GainDb(Model, freqMHz, HeightM, Ground, q * 0.25, off);
        lock (_cache) { if (_cache.Count > 2000) _cache.Clear(); _cache[key] = g; }
        return g;
    }

    public int Off(double azimuthRad)
    {
        double off = Rotating ? 0 : azimuthRad * 180 / Math.PI - BearingDeg;
        return (int)Math.Round(((off % 360) + 360) % 360) % 360;
    }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        var g = Pattern(freqMHz, Off(azimuthRad));
        double x = Math.Max(0, Math.Min(90, elevRad * 180 / Math.PI)) * 4;
        int i = Math.Min(359, (int)x);
        return g[i] + (g[i + 1] - g[i]) * (x - i);
    }

    /// <summary>Primo lobo (elevazione, guadagno) verso l'azimut dato, come per il terreno: primo massimo entro 3 dB dal massimo.</summary>
    public (double El, double Gain) FirstLobe(double freqMHz, double azimuthRad)
    {
        var g = Pattern(freqMHz, Off(azimuthRad));
        double gmax = g.Max();
        for (int q = 1; q < 360; q++)
            if (g[q] >= g[q - 1] && g[q] > g[q + 1] && g[q] >= gmax - 3) return (q * 0.25, g[q]);
        int b = Array.IndexOf(g, gmax);
        return (b * 0.25, gmax);
    }
}

/// <summary>Un'antenna per banda: per ogni frequenza si usa quella della banda più vicina.</summary>
public sealed class BandAntenna : IVoaAntenna
{
    public readonly IVoaAntenna[] Bands;
    public BandAntenna(IVoaAntenna[] bands) { Bands = bands; }

    public IVoaAntenna For(double freqMHz)
    {
        int best = 0; double bd = double.MaxValue;
        for (int b = 0; b < PropTable.BandMHz.Length; b++)
        {
            double d = Math.Abs(Math.Log(freqMHz / PropTable.BandMHz[b]));
            if (d < bd) { bd = d; best = b; }
        }
        return Bands[best] ?? IsotropicAntenna.Instance;
    }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad) => For(freqMHz).GainDb(freqMHz, elevRad, azimuthRad);
}
