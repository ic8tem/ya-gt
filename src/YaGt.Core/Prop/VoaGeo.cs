// Port di DVOACAP (VE3NEA, MIT): MagFld.pas e PathGeom.pas.
namespace YaGt.Core.Prop;

using static V;

/// <summary>Campo geomagnetico (modello a 6 armoniche di VOACAP, 300 km di quota).</summary>
public class GeoMagneticField
{
    static readonly GeoPoint MagPole = new GeoPoint(79.5 * RinD, -69.0 * RinD);
    readonly double MSin = Math.Sin(MagPole.Lat), MCos = Math.Cos(MagPole.Lat);
    readonly double[,] P = new double[7, 7], DP = new double[7, 7];
    double X, Y, Z;

    static readonly double[,] CT = {
        { 0, 0, 0, 0, 0, 0, 0 }, { 0, 0, 0, 0, 0, 0, 0 }, { 0.33333333, 0, 0, 0, 0, 0, 0 },
        { 0.26666667, 0.2, 0, 0, 0, 0, 0 }, { 0.25714286, 0.22857142, 0.14285714, 0, 0, 0, 0 },
        { 0.25396825, 0.23809523, 0.19047619, 0.11111111, 0, 0, 0 },
        { 0.25252525, 0.24242424, 0.21212121, 0.16161616, 0.09090909, 0, 0 } };
    static readonly double[,] G = {
        { 0, 0, 0, 0, 0, 0, 0 }, { 0.304112, 0.021474, 0, 0, 0, 0, 0 }, { 0.024035, -0.051253, -0.013381, 0, 0, 0, 0 },
        { -0.031518, 0.062130, -0.024898, -0.006496, 0, 0, 0 }, { -0.041794, -0.045298, -0.021795, 0.007008, -0.002044, 0, 0 },
        { 0.016256, -0.034407, -0.019447, -0.000608, 0.002775, 0.000697, 0 },
        { -0.019523, -0.004853, 0.003212, 0.021413, 0.001051, 0.000227, 0.001115 } };
    static readonly double[,] H = {
        { 0, 0, 0, 0, 0, 0, 0 }, { 0, -0.057989, 0, 0, 0, 0, 0 }, { 0, 0.033124, -0.001579, 0, 0, 0, 0 },
        { 0, 0.014870, -0.004075, 0.00021, 0, 0, 0 }, { 0, -0.011825, 0.010006, 0.00043, 0.001385, 0, 0 },
        { 0, -0.000796, -0.002, 0.004597, 0.002421, -0.001218, 0 },
        { 0, -0.005758, -0.008735, -0.003406, -0.000118, -0.001116, -0.000325 } };

    public void Compute(ControlPoint pnt)
    {
        ComputeXYZ(pnt);
        double mag2 = Math.Sqrt(Sqr(X) + Sqr(Y));
        double mag3 = Math.Sqrt(Sqr(X) + Sqr(Y) + Sqr(Z));
        double q = MSin * Math.Sin(pnt.Loc.Lat) + MCos * Math.Cos(pnt.Loc.Lat) * Math.Cos(pnt.Loc.Lon - MagPole.Lon);
        if (Math.Abs(q) > 1) q = Sgn1(q);
        pnt.MagLat = HALF_PI - Math.Acos(q);
        pnt.GyroFreq = 2.8 * mag3;
        double gob = Math.Max(0.000001, Math.Cos(pnt.Loc.Lat));
        pnt.MagDip = Math.Atan(Math.Atan(-Z / mag2) / Math.Sqrt(gob));
    }

    void ComputeXYZ(ControlPoint pnt)
    {
        const double R = 6371200, Height = 300000, AR = R / (R + Height);
        double lat, lon;
        if (pnt.Loc.Lat > MAX_NON_POLE_LAT) { lat = MAX_NON_POLE_LAT; lon = 0; }
        else if (pnt.Loc.Lat < -MAX_NON_POLE_LAT) { lat = -MAX_NON_POLE_LAT; lon = 0; }
        else { lat = pnt.Loc.Lat; lon = pnt.EastLon; }

        double c = Math.Sin(lat), s = Math.Cos(lat);
        SinCos(lon, 7, out var wsn, out var wcs);
        double pwrAR = Sqr(AR);
        P[0, 0] = 1; DP[0, 0] = 0;
        X = Y = Z = 0;
        for (int n = 1; n <= 6; n++)
        {
            double sumZ = 0, sumY = 0, sumX = 0;
            for (int m = 0; m <= n; m++)
            {
                if (m == n)
                {
                    P[n, n] = s * P[n - 1, n - 1];
                    DP[n, n] = s * DP[n - 1, n - 1] + c * P[n - 1, n - 1];
                }
                else if (n == 1)
                {
                    P[1, 0] = c;
                    DP[1, 0] = -s;
                }
                else
                {
                    P[n, m] = c * P[n - 1, m] - CT[n, m] * P[n - 2, m];
                    DP[n, m] = c * DP[n - 1, m] - s * P[n - 1, m] - CT[n, m] * DP[n - 2, m];
                }
                double temp = G[n, m] * wcs[m] + H[n, m] * wsn[m];
                sumZ += P[n, m] * temp;
                sumY += DP[n, m] * temp;
                sumX += m * P[n, m] * (-G[n, m] * wsn[m] + H[n, m] * wcs[m]);
            }
            pwrAR *= AR;
            Z -= pwrAR * (n + 1) * sumZ;
            Y -= pwrAR * sumY;
            X += pwrAR * sumX;
        }
        X /= s;
    }
}

/// <summary>Geometria del percorso su cerchio massimo (via corta o lunga).</summary>
public class PathGeometry
{
    GeoPoint tx, rx;
    double dLon;
    public bool LongPath;
    public GeoPoint Tx => tx;
    public GeoPoint Rx => rx;
    public double AzimTR { get; private set; }
    public double AzimRT { get; private set; }
    public double Dist { get; private set; }

    static double Clamp1(double q) => Math.Abs(q) > 1 ? Sgn0(q) : q;

    public void SetTxRx(GeoPoint aTx, GeoPoint aRx)
    {
        tx = aTx; rx = aRx;
        if (Math.Max(Math.Abs(rx.Lat - tx.Lat), Math.Abs(rx.Lon - tx.Lon)) <= MIN_RXTX_DIST)
            rx.Lat = rx.Lat - Sgn0(rx.Lat) * MIN_RXTX_DIST;
        if (Math.Abs(rx.Lat) > MAX_NON_POLE_LAT) rx.Lon = 0;
        if (Math.Abs(tx.Lat) > MAX_NON_POLE_LAT) tx.Lon = 0;

        dLon = tx.Lon - rx.Lon;
        if (Math.Abs(dLon) > Math.PI) dLon -= Sgn0(dLon) * TWO_PI;
        if (LongPath) dLon -= Sgn0(dLon) * TWO_PI;

        double q = Math.Sin(tx.Lat) * Math.Sin(rx.Lat) + Math.Cos(tx.Lat) * Math.Cos(rx.Lat) * Math.Cos(dLon);
        q = Clamp1(q);
        Dist = Math.Max(MIN_RXTX_DIST2, Math.Acos(q));
        if (LongPath) Dist = TWO_PI - Dist;

        double az;
        if (Math.Cos(tx.Lat) <= MIN_NON_POLE_COSLAT) az = tx.Lat <= 0 ? 0 : Math.PI;
        else az = Math.Acos(Clamp1((Math.Sin(rx.Lat) - Math.Sin(tx.Lat) * Math.Cos(Dist)) / (Math.Cos(tx.Lat) * Math.Sin(Dist))));
        if (dLon > 0) az = TWO_PI - az;
        AzimTR = az;

        if (Math.Cos(rx.Lat) <= MIN_NON_POLE_COSLAT) az = rx.Lat <= 0 ? 0 : Math.PI;
        else az = Math.Acos(Clamp1((Math.Sin(tx.Lat) - Math.Sin(rx.Lat) * Math.Cos(Dist)) / (Math.Cos(rx.Lat) * Math.Sin(Dist))));
        if (dLon < 0) az = TWO_PI - az;
        AzimRT = az;
    }

    public GeoPoint GetPointAtDist(double aDist)
    {
        GeoPoint r;
        if (Math.Cos(tx.Lat) < MIN_NON_POLE_COSLAT)
        {
            r.Lat = tx.Lat - Sgn0(tx.Lat) * Math.Abs(aDist);
            if (Math.Abs(r.Lat) > HALF_PI) r.Lat = Sgn0(r.Lat) * HALF_PI;
            r.Lon = rx.Lon;
            return r;
        }
        double q = Clamp1(Math.Cos(aDist) * Math.Sin(tx.Lat) + Math.Sin(aDist) * Math.Cos(tx.Lat) * Math.Cos(AzimTR));
        r.Lat = HALF_PI - Math.Acos(q);
        if (Math.Cos(r.Lat) <= MIN_NON_POLE_COSLAT) { r.Lon = tx.Lon; return r; }
        q = Clamp1((Math.Cos(aDist) - Math.Sin(r.Lat) * Math.Sin(tx.Lat)) / (Math.Cos(r.Lat) * Math.Cos(tx.Lat)));
        r.Lon = Math.Acos(q);
        if (aDist > Math.PI) r.Lon = TWO_PI - r.Lon;
        r.Lon = tx.Lon - Sgn0(dLon) * Math.Abs(r.Lon);
        if (Math.Abs(r.Lon) > Math.PI) r.Lon -= Sgn0(r.Lon) * TWO_PI;
        return r;
    }

    public int HopCount(double elev, double height) => 1 + (int)(Dist / HopDistance(elev, height));

    public static double HopDistance(double elev, double height)
    {
        double r = Math.Cos(elev) * EarthR / (EarthR + height);
        return 2 * (Math.Acos(r) - elev);
    }

    public static double HopLength3D(double elev, double hopDist, double virtHeight) =>
        2 * (virtHeight + EarthR * (1 - Math.Cos(0.5 * hopDist))) / Math.Sin(0.5 * hopDist + elev);

    public static double CalcElevationAngle(double hopDist, double height)
    {
        double half = 0.5 * hopDist;
        return Math.Atan((Math.Cos(half) - EarthR / (EarthR + height)) / Math.Sin(half));
    }

    public static double SinOfIncidence(double elev, double height) => EarthR * Math.Cos(elev) / (EarthR + height);

    public static double CosOfIncidence(double elev, double height)
    {
        double s = SinOfIncidence(elev, height);
        return Math.Sqrt(Math.Max(1e-6, 1 - s * s));
    }
}
