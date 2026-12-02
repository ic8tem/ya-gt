// Lettura dei file d'antenna nel formato VOACAP (cartella itshfbc/antennas, anche quelli di HamCAP e di voacapl),
// secondo readant.for e antcalc.for di VOACAP:
//   riga 1   descrizione
//   riga 2   N = numero di righe di parametri; poi N righe: [1] guadagno da aggiungere (dBi), [2] tipo, [3] ...
//   tipo 11  91 guadagni (dBi) per elevazione 0..90°, formato libero
//   tipo 13  360 azimut (0..359° rispetto alla direzione del lobo) × 91 elevazioni, formato (9x,10f7.3)
//   tipo 14  30 frequenze (1..30 MHz): numero, efficienza (f6.1) e 91 elevazioni dalla colonna 10, formato (2x,f6.1,(t10,10f7.3))
// Gli altri tipi (formule CCIR, IONCAP, HFMUFES) non si leggono: si usa l'antenna isotropa.
using System.Globalization;

namespace YaGt.Core.Prop;

public sealed class VoaAntennaFile : IVoaAntenna
{
    public string Description = "";
    public int Type;
    public double ExtraGain;
    /// <summary>Tipo 13: direzione del lobo principale (gradi). Se Rotating, il lobo punta sempre la stazione.</summary>
    public double BearingDeg;
    public bool Rotating = true;
    double[] _t11;           // [91]
    double[][] _t13;         // [360][91]
    double[][] _t14;         // [30][91], indice = MHz-1

    public double MaxGain
    {
        get
        {
            double m = double.MinValue;
            void Scan(double[] a) { foreach (var v in a) m = Math.Max(m, v); }
            if (_t11 != null) Scan(_t11);
            if (_t13 != null) foreach (var r in _t13) Scan(r);
            if (_t14 != null) foreach (var r in _t14) Scan(r);
            return m == double.MinValue ? 0 : m + ExtraGain;
        }
    }

    static double Num(string s)
    {
        s = (s ?? "").Trim();
        if (s.Length == 0) return 0;
        return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    static double FirstNum(string line)
    {
        var t = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return t.Length == 0 ? 0 : Num(t[0]);
    }

    /// <summary>Campi Fortran f7.3 a partire dalla colonna "col" (1 = prima colonna).</summary>
    static IEnumerable<double> Fixed(string line, int col, int count)
    {
        for (int k = 0; k < count; k++)
        {
            int start = col - 1 + 7 * k;
            if (start >= line.Length) yield break;
            yield return Num(line.Substring(start, Math.Min(7, line.Length - start)));
        }
    }

    public static VoaAntennaFile Load(string path)
    {
        var lines = File.ReadAllLines(path).Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count < 4) throw new InvalidDataException(L.T("file d'antenna troppo corto"));
        var a = new VoaAntennaFile { Description = lines[0].Trim() };
        int i = 1;
        int n = (int)FirstNum(lines[i++]);
        var parm = new double[Math.Max(n, 3)];
        for (int k = 0; k < n; k++) parm[k] = FirstNum(lines[i++]);
        a.ExtraGain = parm[0];
        a.Type = (int)Math.Round(parm[1]);
        if (a.Type == 11)
        {
            var vals = new List<double>();
            while (vals.Count < 91 && i < lines.Count)
                foreach (var tok in lines[i++].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) vals.Add(Num(tok));
            if (vals.Count < 91) throw new InvalidDataException(L.T("tabella d'antenna incompleta"));
            a._t11 = vals.Take(91).ToArray();
        }
        else if (a.Type == 13)
        {
            a._t13 = new double[360][];
            for (int az = 0; az < 360; az++)
            {
                var g = new List<double>();
                while (g.Count < 91)
                {
                    if (i >= lines.Count) throw new InvalidDataException(L.T("tabella d'antenna incompleta"));
                    g.AddRange(Fixed(lines[i++], 10, Math.Min(10, 91 - g.Count)));
                }
                a._t13[az] = g.ToArray();
            }
        }
        else if (a.Type == 14)
        {
            a._t14 = new double[30][];
            for (int f = 0; f < 30; f++)
            {
                if (i >= lines.Count) throw new InvalidDataException(L.T("tabella d'antenna incompleta"));
                // riga della frequenza (come readant.for di voacapl, formato (2x,f6.1,(t10,10f7.3))): numero della frequenza,
                // efficienza nelle colonne 3-8, poi i 91 guadagni dalla colonna 10 (verificato su samples/sample.14 di voacapl)
                var g = new List<double>();
                g.AddRange(Fixed(lines[i++], 10, 10));
                while (g.Count < 91)
                {
                    if (i >= lines.Count) throw new InvalidDataException(L.T("tabella d'antenna incompleta"));
                    g.AddRange(Fixed(lines[i++], 10, Math.Min(10, 91 - g.Count)));
                }
                a._t14[f] = g.ToArray();
            }
        }
        else throw new InvalidDataException(L.F("tipo d'antenna {0} non gestito (solo 11, 13 e 14)", a.Type));
        return a;
    }

    static double AtElev(double[] g, double elevDeg)
    {
        if (elevDeg <= 0) return g[0];
        if (elevDeg >= 90) return g[90];
        int k = (int)elevDeg;
        double f = elevDeg - k;
        return g[k] + (g[k + 1] - g[k]) * f;
    }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        double el = elevRad * 180 / Math.PI;
        if (_t11 != null) return AtElev(_t11, el) + ExtraGain;
        if (_t14 != null)
        {
            double f = Math.Max(1, Math.Min(30, freqMHz));
            int k = Math.Min(28, (int)f - 1);
            double fr = f - (k + 1);
            double g1 = AtElev(_t14[k], el), g2 = AtElev(_t14[k + 1], el);
            return g1 + (g2 - g1) * fr + ExtraGain;
        }
        if (_t13 != null)
        {
            double off = Rotating ? 0 : azimuthRad * 180 / Math.PI - BearingDeg;
            off = ((off % 360) + 360) % 360;
            int ia = (int)off, ib = (ia + 1) % 360;
            double fr = off - ia;
            double g1 = AtElev(_t13[ia], el), g2 = AtElev(_t13[ib], el);
            return g1 + (g2 - g1) * fr + ExtraGain;
        }
        return 0;
    }
}
