// Port in C# di DVOACAP (VE3NEA, licenza MIT, https://github.com/VE3NEA/DVOACAP),
// motore di previsione HF che riproduce gli algoritmi di VOACAP. Unità VoaTypes.pas, SinCos.pas, Sun.pas.
// I commenti in inglese sono quelli originali; la logica è tradotta riga per riga, compresi i difetti noti
// dell'originale (segnalati con "come in DVOACAP"), così i risultati restano confrontabili.
namespace YaGt.Core.Prop;

public struct GeoPoint
{
    public double Lat, Lon; // radianti
    public GeoPoint(double lat, double lon) { Lat = lat; Lon = lon; }
    public static GeoPoint FromDeg(double lat, double lon) => new GeoPoint(lat * V.RinD, lon * V.RinD);
}

public struct LayerInfo { public double Fo, Hm, Ym; }

public enum IonoLayer { E = 0, F1 = 1, F2 = 2 }

public enum PredMethod { Short, Long, Smooth }

public class ControlPoint
{
    public GeoPoint Loc;
    public double EastLon, DistanceRad, LocalTime, ZenAngle, ZenMax;
    public double MagLat, GyroFreq, MagDip, GndSig, GndEps;
    public LayerInfo E, F1, F2, Es;
    public double EsFo_Lo, EsFo_Hi, Absorp, F2M3, HpF2, Rat;
}

public struct TripleValue { public double Mdn, Lo, Hi; }

public struct Distribution { public TripleValue Value, Error; }

public struct Reflection
{
    public double Elevation;  // rad
    public double TrueHeight; // km
    public double VirtHeight; // km
    public double VertFreq;   // MHz
    public double DevLoss;
}

public struct MufInfo
{
    public Reflection Ref;
    public int HopCount;
    public double Fot, Hpf, Muf, SigLo, SigHi;
}

public struct SignalInfo
{
    public double Delay_ms, TxGain_dB, RxGain_dB, MufDay, TotalLoss_dB, Power10, Power90;
    public double Field_dBuV, Power_dBW, Snr_dB, Snr10, Snr90, Reliability;
}

public struct ModeInfo
{
    public Reflection Ref;
    public SignalInfo Sig;
    public double HopDist;
    public int HopCnt;
    public IonoLayer Layer;
    public double FreeSpaceLoss, AbsorptionLoss, Obscuration, DeviationTerm, GroundLoss;
}

public class VoaParams
{
    public double Ssn = 100;
    public int Month = 1;
    public GeoPoint TxLoc;
    public double TxPower = 1500;          // W
    public double MinAngle = 3 * V.RinD;
    public double ManMadeNoiseAt3MHz = 145;
    public bool LongPath;
    public double RequiredSnr = 73;        // dB in 1 Hz
    public double RequiredReliability = 0.9;
    public double MultipathPowerTolerance = 3;
    public double MaxTolerableDelay = 0.1;
    public VoaParams Clone() => (VoaParams)MemberwiseClone();
}

public struct Prediction
{
    public PredMethod Method;
    public IonoLayer ModeT, ModeR;
    public int HopCnt;
    public double TxElevation, RxElevation; // rad
    public double VirtHeight;               // km
    public SignalInfo Sig;
    public double Noise_dBW, RequiredPower, MultiPathProb, ServiceProb, SnrXX;
}

/// <summary>Costanti e funzioni di VoaTypes.pas.</summary>
public static class V
{
    public const double TWO_PI = 2 * Math.PI;
    public const double HALF_PI = Math.PI / 2;
    public const double RinD = Math.PI / 180;
    public const double DinR = 180 / Math.PI;
    public const double EarthR = 6370;
    public const double VofL = 299.79246;
    public const double DBinNP = 4.34294;
    public const double NPinDB = 1 / DBinNP;
    public const double MIN_RXTX_DIST = 0.03 * RinD;
    public const double MIN_RXTX_DIST2 = 0.000001;
    public const double MAX_NON_POLE_LAT = 89.9 * RinD;
    public const double MIN_NON_POLE_COSLAT = 1e-7;
    public const double MAX_ELEV_ANGLE = 89.99 * RinD;
    public const double JUST_BELOW_MAX_ELEV = 89.9 * RinD;
    public const double Rad_1000Km = 1000 / EarthR;
    public const double Rad_2000Km = 2000 / EarthR;
    public const double Rad_2000Km_01 = 2000.01 / EarthR;
    public const double Rad_2500Km = 2500 / EarthR;
    public const double Rad_4000Km = 4000 / EarthR;
    public const double Rad_7000Km = 7000 / EarthR;
    public const double Rad_10000Km = 10000 / EarthR;

    public static readonly double[] TME = { 0, 0.1257, 0.2533, 0.3853, 0.5244, 0.6745, 0.8416, 1.0364, 1.2815, 1.6449 };
    public const double NORM_DECILE = 1.28;

    // ANG(40), indice 1..40 (lo 0 non si usa)
    public static readonly double[] Angles = MakeAngles();
    static double[] MakeAngles()
    {
        double[] d = { 0, 0.5, 1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38, 40,
                       42, 44, 46, 48, 50, 52, 54, 56, 60, 65, 70, 75, 80, 85 };
        var a = new double[41];
        for (int i = 0; i < d.Length; i++) a[i + 1] = d[i] * RinD;
        a[40] = MAX_ELEV_ANGLE;
        return a;
    }

    public const double TWDIV = 0.5;
    public static readonly double[] XT = {
        0.0387724175, 0.1160840707, 0.1926975807, 0.2681521850, 0.3419940908, 0.4137792043, 0.4830758017,
        0.5494671251, 0.6125538897, 0.6719566846, 0.7273182552, 0.7783056514, 0.8246122308, 0.8659595032,
        0.9020988070, 0.9328128083, 0.9579168192, 0.9772599500, 0.9907262387, 0.9982377097 };
    public static readonly double[] WT = {
        0.0775059480, 0.0770398182, 0.0761103619, 0.0747231691, 0.0728865824, 0.0706116474, 0.0679120458,
        0.0648040135, 0.0613062425, 0.0574397691, 0.0532278470, 0.0486958076, 0.0438709082, 0.0387821680,
        0.0334601953, 0.0279370070, 0.0222458492, 0.0164210584, 0.0104982845, 0.0045212771 };

    public const double HTLOSS = 88.0, XNUZ = 63.07, HNU = 4.39;

    /// <summary>Sign di VoaTypes: 1 anche per lo zero.</summary>
    public static double Sgn1(double x) => x >= 0 ? 1 : -1;
    /// <summary>Sign della unit Math di Delphi: 0 per lo zero (usata in PathGeom).</summary>
    public static double Sgn0(double x) => x > 0 ? 1 : x < 0 ? -1 : 0;
    public static double Sqr(double x) => x * x;
    public static double ToDb(double x) => 10 * Math.Log10(x);
    public static double FromDb(double x) => x > 375 ? 3e37 : Math.Pow(10, 0.1 * x);
    public static double Frac(double x) => x - Math.Truncate(x);
    public static double Max3(double a, double b, double c) => Math.Max(a, Math.Max(b, c));

    public static double CumulativeNormal(double x)
    {
        double y = Math.Min(5, Math.Abs(x));
        double r = 1 + y * (0.196854 + y * (0.115194 + y * (0.000344 + y * 0.019527)));
        r = r * r * r * r;
        r = 0.5 * (1 / r);
        if (x > 0) r = 1 - r;
        return r;
    }

    public static string LayerName(IonoLayer l) => l == IonoLayer.E ? "E" : l == IonoLayer.F1 ? "F1" : "F2";

    /// <summary>MakeSinCosArray di SinCos.pas: [i] = sin/cos(i*x).</summary>
    public static void SinCos(double x, int len, out double[] sn, out double[] cs)
    {
        sn = new double[len]; cs = new double[len];
        sn[0] = 0; cs[0] = 1;
        sn[1] = Math.Sin(x); cs[1] = Math.Cos(x);
        for (int i = 2; i < len; i++)
        {
            sn[i] = sn[1] * cs[i - 1] + cs[1] * sn[i - 1];
            cs[i] = cs[1] * cs[i - 1] - sn[1] * sn[i - 1];
        }
    }

    // ---------------- Sun.pas ----------------
    static readonly double[,] SunLat = {
        { -23.05, -17.31 }, { -17.30, -7.89 }, { -7.88, 4.21 }, { 4.26, 14.8 }, { 14.84, 21.93 }, { 21.93, 23.45 },
        { 23.15, 18.23 }, { 18.20, 8.68 }, { 8.55, -2.86 }, { -2.90, -14.16 }, { -14.20, -21.68 }, { -21.66, -23.45 } };

    /// <summary>Angolo zenitale del Sole; utc in frazione di giorno.</summary>
    public static double ZenithAngle(GeoPoint p, double utc, int month)
    {
        double sunLon = Math.PI - utc * TWO_PI;
        double a = SunLat[month - 1, 0] * RinD, b = SunLat[month - 1, 1] * RinD;
        double sunLat = Math.Abs(p.Lat - a) > Math.Abs(p.Lat - b) ? a : b;
        double r = Math.Sin(p.Lat) * Math.Sin(sunLat) + Math.Cos(p.Lat) * Math.Cos(sunLat) * Math.Cos(p.Lon - sunLon);
        if (r > 1) r = 1; else if (r < -1) r = -1;
        return Math.Acos(r);
    }

    /// <summary>Ora locale in frazione di giorno (VOACAP usa 1..24 h: lo zero diventa 1).</summary>
    public static double LocalTime(double utc, double lon)
    {
        double r = Frac(utc + 1 + lon / TWO_PI);
        if (r < 1e-4) r = 1;
        return r;
    }
}
