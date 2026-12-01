// Port di DVOACAP (VE3NEA, MIT): FrMaps.pas, mappe di Fourier dei coefficienti CCIR.
// I coefficienti (Coeff01..12.dat e FOF2CCIR01..12.dat di DVOACAP) sono incorporati come risorsa
// "YaGt.Assets.voacap.bin.gz": per ogni mese 38480 byte di Coeff seguiti da 7904 byte di FOF2CCIR.
using System.IO.Compression;
using System.Reflection;

namespace YaGt.Core.Prop;

using static V;

public enum FixedMapKind { Noise1 = 0, Noise2, Noise3, Noise4, Noise5, Noise6, LandMass, YmF2 }
public enum VarMapKind { EsU = 0, EsM, EsL, F2, Fm3, Er }

public class FourierMaps
{
    const int CoeffSize = 38480, Fof2Size = 7904;
    static byte[] allData;
    static readonly object dataLock = new object();

    readonly int[,] IKIM = new int[6, 10];
    readonly double[,,] SYS = new double[6, 16, 9];
    readonly double[,,] F2D = new double[6, 6, 16];
    readonly double[,,] PERR = new double[6, 4, 9];
    readonly double[] ANEW = new double[3], BNEW = new double[3], ACHI = new double[2], BCHI = new double[2];
    readonly double[,,] XPMAP = new double[2, 16, 29];
    readonly double[,,] XFM3CF = new double[2, 49, 9];
    readonly double[,,] XESMCF = new double[2, 61, 7];
    readonly double[,,] XESLCF = new double[2, 55, 5];
    readonly double[,,] XESUCF = new double[2, 55, 5];
    readonly double[,,] XERCOF = new double[2, 22, 9];
    readonly double[,,] XF2COF = new double[2, 76, 13];
    // coefficienti fissi: P[kind,16,29], ABP[kind,2]
    readonly double[,,] P = new double[8, 16, 29];
    readonly double[,] ABP = new double[8, 2];
    readonly double[][,] COFION = new double[6][,];
    readonly double[][] CoefV = new double[6][];
    public readonly double[,,] DUD = new double[5, 12, 5];
    public readonly double[,,] FAM = new double[12, 2, 7];

    public int Month { get; private set; }
    public double Ssn { get; private set; } = double.NaN;
    public double UtcTime { get; private set; } = double.NaN;

    public void SetMonthSsnUtc(int month, double ssn, double utc)
    {
        if (Month != month) { LoadCoeff(month); InterpolateInSsn(ssn); InterpolateInUtc(utc); }
        else if (ssn != Ssn) { InterpolateInSsn(ssn); InterpolateInUtc(utc); }
        else if (utc != UtcTime) InterpolateInUtc(utc);
    }

    static byte[] Data()
    {
        lock (dataLock)
        {
            if (allData != null) return allData;
            var asm = typeof(FourierMaps).GetTypeInfo().Assembly;
            using (var s = asm.GetManifestResourceStream("YaGt.Assets.voacap.bin.gz"))
            using (var gz = new GZipStream(s, CompressionMode.Decompress))
            using (var ms = new MemoryStream())
            {
                gz.CopyTo(ms);
                allData = ms.ToArray();
            }
            return allData;
        }
    }

    sealed class Reader
    {
        readonly byte[] b; int pos;
        public Reader(byte[] b, int pos) { this.b = b; this.pos = pos; }
        public int Pos => pos;
        public double F() { double v = BitConverter.ToSingle(b, pos); pos += 4; return v; }
        public int I() { int v = BitConverter.ToInt32(b, pos); pos += 4; return v; }
        public void Fill(double[] a) { for (int i = 0; i < a.Length; i++) a[i] = F(); }
        public void Fill(double[,] a) { for (int i = 0; i < a.GetLength(0); i++) for (int j = 0; j < a.GetLength(1); j++) a[i, j] = F(); }
        public void Fill(double[,,] a)
        {
            for (int i = 0; i < a.GetLength(0); i++) for (int j = 0; j < a.GetLength(1); j++)
                    for (int k = 0; k < a.GetLength(2); k++) a[i, j, k] = F();
        }
    }

    void LoadCoeff(int month)
    {
        Month = month;
        var d = Data();
        int start = (month - 1) * (CoeffSize + Fof2Size);
        var r = new Reader(d, start);
        for (int i = 0; i < 6; i++) for (int j = 0; j < 10; j++) IKIM[i, j] = r.I();
        r.Fill(DUD); r.Fill(FAM); r.Fill(SYS);
        // FAKP[0..5,16,29] -> P[0..5]
        for (int k = 0; k < 6; k++) for (int i = 0; i < 16; i++) for (int j = 0; j < 29; j++) P[k, i, j] = r.F();
        // FAKABP[0..5,2] -> ABP[0..5]
        for (int k = 0; k < 6; k++) for (int j = 0; j < 2; j++) ABP[k, j] = r.F();
        r.Fill(XFM3CF); r.Fill(ANEW); r.Fill(BNEW); r.Fill(ACHI); r.Fill(BCHI);
        // FAKMAP -> P[LandMass]
        for (int i = 0; i < 16; i++) for (int j = 0; j < 29; j++) P[(int)FixedMapKind.LandMass, i, j] = r.F();
        // ABMAP[0..2,2] -> ABP[LandMass], ABP[YmF2], (scarto)
        for (int k = 0; k < 3; k++) for (int j = 0; j < 2; j++)
            {
                double v = r.F();
                if (k < 2) ABP[6 + k, j] = v;
            }
        r.Fill(F2D); r.Fill(PERR); r.Fill(XESMCF); r.Fill(XPMAP); r.Fill(XESLCF); r.Fill(XESUCF); r.Fill(XERCOF);
        if (r.Pos != start + CoeffSize) throw new InvalidDataException("VOACAP coeff");
        r.Fill(XF2COF);
        if (r.Pos != start + CoeffSize + Fof2Size) throw new InvalidDataException("VOACAP foF2");
    }

    static double[,] Mix(double[,,] x, double r)
    {
        int n = x.GetLength(1), m = x.GetLength(2);
        var a = new double[n, m];
        for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) a[i, j] = x[0, i, j] * (1 - r) + x[1, i, j] * r;
        return a;
    }

    void InterpolateInSsn(double ssn)
    {
        Ssn = ssn;
        double r100 = ssn / 100, r125 = (ssn - 25) / 100, r150 = (ssn - 10) / 140;
        COFION[(int)VarMapKind.F2] = Mix(XF2COF, r100);
        COFION[(int)VarMapKind.EsM] = Mix(XESMCF, r150);
        var hm = Mix(XPMAP, r125);
        for (int i = 0; i < 16; i++) for (int j = 0; j < 29; j++) P[(int)FixedMapKind.YmF2, i, j] = hm[i, j];
        // XESLCF is Hi and XESUCF is Lo, this is a bug in the input data
        COFION[(int)VarMapKind.EsL] = Mix(XESUCF, r150);
        COFION[(int)VarMapKind.EsU] = Mix(XESLCF, r150);
        COFION[(int)VarMapKind.Fm3] = Mix(XFM3CF, r100);
        COFION[(int)VarMapKind.Er] = Mix(XERCOF, r150);
    }

    void InterpolateInUtc(double utc)
    {
        UtcTime = utc;
        SinCos((utc - 0.5) * TWO_PI, 7, out var sn, out var cs);
        for (int m = 0; m < 6; m++)
        {
            var c = COFION[m];
            int n = c.GetLength(0);
            var v = new double[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = c[i, 0];
                for (int j = 1; j <= IKIM[m, 9]; j++) v[i] += sn[j] * c[i, 2 * j - 1] + cs[j] * c[i, 2 * j];
            }
            CoefV[m] = v;
        }
    }

    public double ComputeFixedMap(FixedMapKind kind, double lat, double eastLon)
    {
        int k = (int)kind;
        double result = ABP[k, 0] + ABP[k, 1] * (lat + HALF_PI);
        int lm, ln;
        if (kind == FixedMapKind.YmF2) { lm = 15; ln = 10; } else { lm = 29; ln = 15; }
        SinCos(0.5 * eastLon, ln + 1, out var wn, out _);
        SinCos(lat + HALF_PI, lm + 1, out var wm, out _);
        for (int m = 0; m < lm; m++)
        {
            double r = 0;
            for (int n = 0; n < ln; n++) r += wn[n + 1] * P[k, n, m];
            result += wm[m + 1] * (r + P[k, 15, m]);
        }
        return result;
    }

    /// <summary>Lat è la latitudine o il dip magnetico, a seconda della mappa; gob = cos(latitudine).</summary>
    public double ComputeVarMap(VarMapKind kind, double lat, double eastLon, double gob)
    {
        int k = (int)kind;
        var cv = CoefV[k];
        var g = new double[cv.Length];
        double sx = Math.Sin(lat), cx = gob;
        g[1] = sx;
        int lastI = IKIM[k, 0];
        for (int i = 2; i <= lastI; i++) g[i] = g[i - 1] * sx;
        double powerCx = cx;
        for (int pwrC = 1; pwrC <= 8; pwrC++)
        {
            int i = lastI + 1;
            lastI = IKIM[k, pwrC];
            if (i >= lastI) break;
            g[i] = powerCx * Math.Cos(pwrC * eastLon);
            g[i + 1] = powerCx * Math.Sin(pwrC * eastLon);
            i += 2;
            while (i < lastI)
            {
                g[i] = sx * g[i - 2];
                g[i + 1] = sx * g[i - 1];
                i += 2;
            }
            powerCx *= cx;
        }
        double result = cv[0];
        for (int i = 1; i <= lastI; i++) result += g[i] * cv[i];
        return result;
    }

    public double ComputeZenMax(double magDip) =>
        RinD * (ACHI[0] + BCHI[0] * Ssn + (ACHI[1] + BCHI[1] * Ssn) * Math.Cos(magDip));

    public double ComputeFoF1(double zenAngle)
    {
        double c = Math.Cos(zenAngle);
        return (ANEW[0] + BNEW[0] * Ssn) + (ANEW[1] + BNEW[1] * Ssn) * c + (ANEW[2] + BNEW[2] * Ssn) * c * c;
    }

    public double ComputeF2Deviation(double muf, double lat, double localTime, bool above)
    {
        int t = (int)(localTime * 6 + 0.55);
        if (t >= 6) t = 0;
        int l = (int)(8.5 - Math.Abs(lat) * 0.1 / RinD);
        if (l < 0) l = 0; else if (l > 7) l = 7;
        if (!above) l += 8;
        int s = Ssn <= 50 ? 0 : Ssn <= 100 ? 1 : 2;
        if (lat <= 0) s += 3;
        return Math.Max(0.001, Math.Abs((1 - F2D[t, s, l]) * muf) * (1 / NORM_DECILE));
    }

    public Distribution ComputeExcessiveSystemLoss(double magLat, double localTime, bool over2500km)
    {
        int nn = over2500km ? 3 : 0, nd = magLat < 0 ? 3 : 0;
        int hour = (int)Math.Round(localTime * 24);
        int lj = (int)Math.Floor(hour / 3.0 - 0.33);
        if (lj < 0) lj = 7;
        if (magLat < 0) lj += 8;
        int ld = (int)Math.Floor(hour / 6.0 - 0.33);
        if (ld < 0) ld = 3;
        int kj = (int)Math.Round((Math.Abs(magLat * DinR) - 40) / 5);
        kj = Math.Max(0, Math.Min(8, kj));
        Distribution r;
        r.Value.Mdn = SYS[nn + 1, lj, kj];
        r.Value.Hi = SYS[nn + 2, lj, kj] / NORM_DECILE;
        r.Value.Lo = SYS[nn, lj, kj] / NORM_DECILE;
        r.Error.Mdn = PERR[nd, ld, kj];
        r.Error.Hi = PERR[nd + 1, ld, kj];
        r.Error.Lo = PERR[nd + 2, ld, kj];
        return r;
    }

    public double ComputeFam(int i1, int i2, double u)
    {
        double r = FAM[i1, i2, 0];
        for (int i = 1; i < 7; i++) r = u * r + FAM[i1, i2, i];
        return r;
    }

    public double ComputeDud(int i1, int i2, double u)
    {
        double r = DUD[i1, i2, 0];
        for (int i = 1; i < 5; i++) r = u * r + DUD[i1, i2, i];
        return r;
    }
}
