// Le antenne di VOACAP dentro YA-GT: i file di itshfbc/antennas di voacapl (cartelle default e samples: cortine CCIR, rombiche,
// log-periodiche, verticali, dipoli, Yagi e le altre antenne ITSA-1 e ITS-78) calcolati con le routine d'antenna di voacapl
// stesso (tools/antenne-voacap, workflow "Antenne di VOACAP") per ogni MHz da 2 a 30, ogni 10 gradi di azimut e ogni grado di
// elevazione. La risorsa YaGt.Assets.voacap-antenne.gz contiene le tabelle (formato in tools/antenne-voacap/genera.py).
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace YaGt.Core.Prop;

public sealed class VoaLibAntenna
{
    public string Name = "", Description = "";
    public int Type;
    public readonly float[] Eff = new float[30];
    /// <summary>Guadagni in decimi di dB: [frequenza 1..30 MHz][azimut 0..350 a passi di 10][elevazione 0..90].</summary>
    public short[] G = new short[30 * 36 * 91];
    public double MaxGain;

    public double Gain(double freqMHz, double elevDeg, double offDeg)
    {
        double f = Math.Max(1, Math.Min(30, freqMHz)) - 1;
        int f0 = Math.Min(28, (int)Math.Floor(f)); double tf = Math.Min(1, f - f0);
        double a = ((offDeg % 360) + 360) % 360 / 10.0;
        int a0 = (int)Math.Floor(a) % 36, a1 = (a0 + 1) % 36; double ta = a - Math.Floor(a);
        double e = Math.Max(0, Math.Min(90, elevDeg));
        int e0 = Math.Min(89, (int)Math.Floor(e)); double te = e - e0;
        double V(int fi, int ai, int ei) => G[(fi * 36 + ai) * 91 + ei] / 10.0;
        double AtF(int fi)
        {
            double v0 = V(fi, a0, e0) * (1 - te) + V(fi, a0, e0 + 1) * te;
            double v1 = V(fi, a1, e0) * (1 - te) + V(fi, a1, e0 + 1) * te;
            return v0 * (1 - ta) + v1 * ta;
        }
        return AtF(f0) * (1 - tf) + AtF(f0 + 1) * tf;
    }

    public override string ToString() => Name + " — " + Description;
}

/// <summary>Un'antenna della raccolta come antenna del motore VOACAP (rotativa o con la sua direzione fissa).</summary>
public sealed class VoaLibUse : IVoaAntenna
{
    readonly VoaLibAntenna _a;
    public bool Rotating = true;
    public double BearingDeg;
    public VoaLibUse(VoaLibAntenna a) { _a = a; }
    public VoaLibAntenna Antenna => _a;

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        double off = Rotating ? 0 : azimuthRad * 180 / Math.PI - BearingDeg;
        return Math.Max(-40, _a.Gain(freqMHz, elevRad * 180 / Math.PI, off));
    }
}

public static class VoaLibrary
{
    static List<VoaLibAntenna> _all;
    static readonly object Lock = new object();

    public static IReadOnlyList<VoaLibAntenna> All
    {
        get
        {
            lock (Lock)
            {
                if (_all != null) return _all;
                _all = new List<VoaLibAntenna>();
                try { Load(_all); } catch (Exception ex) { ErrorLog.Write("antenne di VOACAP", ex); }
                return _all;
            }
        }
    }

    public static VoaLibAntenna Find(string name) =>
        string.IsNullOrWhiteSpace(name) ? null : All.FirstOrDefault(a => string.Equals(a.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    static void Load(List<VoaLibAntenna> list)
    {
        var asm = typeof(VoaLibrary).GetTypeInfo().Assembly;
        using (var s = asm.GetManifestResourceStream("YaGt.Assets.voacap-antenne.gz"))
        {
            if (s == null) return;
            using (var gz = new GZipStream(s, CompressionMode.Decompress))
            using (var ms = new MemoryStream())
            {
                gz.CopyTo(ms);
                var b = ms.ToArray();
                int p = 0;
                if (b.Length < 12 || Encoding.ASCII.GetString(b, 0, 8) != "YAGTANT1") return;
                p = 8;
                int I() { int v = BitConverter.ToInt32(b, p); p += 4; return v; }
                string S() { int n = I(); var r = Encoding.UTF8.GetString(b, p, n); p += n; return r; }
                int count = I();
                for (int k = 0; k < count; k++)
                {
                    var a = new VoaLibAntenna { Name = S(), Description = S(), Type = I() };
                    int mx = short.MinValue;
                    for (int f = 0; f < 30; f++)
                    {
                        a.Eff[f] = BitConverter.ToSingle(b, p); p += 4;
                        int baseIdx = f * 36 * 91;
                        for (int i = 0; i < 36 * 91; i++)
                        {
                            short v = BitConverter.ToInt16(b, p); p += 2;
                            a.G[baseIdx + i] = v;
                            if (v > mx) mx = v;
                        }
                    }
                    a.MaxGain = mx / 10.0;
                    list.Add(a);
                }
            }
        }
    }
}
