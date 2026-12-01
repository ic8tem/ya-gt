// Port di DVOACAP (VE3NEA, MIT): LayrParm.pas e IonoProf.pas.
namespace YaGt.Core.Prop;

using static V;

public static class LayerParams
{
    static double ComputeF2Retardation(ControlPoint pnt)
    {
        const double DELZ = 2 * RinD, XF1 = 1.1;
        double fc = 0.834 * pnt.F2.Fo;
        double fec = Math.Max(1.1, fc / pnt.E.Fo);
        double result = fec * Math.Log((fec + 1) / (fec - 1));
        result = (result - 2) * pnt.E.Ym;
        if (pnt.F1.Fo > 0)
        {
            fec = Math.Max(XF1, fc / pnt.F1.Fo);
            fec = fec * Math.Log((fec + 1) / (fec - 1));
            double zn = pnt.ZenMax - DELZ, rft;
            if (pnt.ZenAngle <= zn)
                rft = 0.5 * pnt.F1.Ym * (fec - 2);
            else
            {
                double sz = (pnt.ZenAngle - zn) / DELZ;
                double hn = 165 + 0.6428 / RinD * zn;
                double yn = hn * pnt.F1.Ym / pnt.F1.Hm;
                rft = 0.5 * yn * (fec - 2) * (1 - sz);
                double hm = pnt.HpF2 - result;
                double ym = hm / pnt.Rat;
                double dH = (hm - ym) - (hn - yn);
                if (dH > 0)
                {
                    dH *= (1 - sz);
                    pnt.F1.Hm = (hm - ym) - dH + pnt.F1.Ym;
                    if (pnt.F1.Fo > fc)
                    {
                        double y1Max = yn + (ym - yn) * (pnt.F1.Fo / pnt.F2.Fo - 0.834) / 0.166;
                        pnt.F1.Ym = yn + (y1Max - yn) * sz;
                        pnt.F1.Hm = (hm - ym) - dH + pnt.F1.Ym;
                    }
                }
            }
            result += rft;
        }
        return result;
    }

    public static void ComputeIonoParams(ControlPoint pnt, FourierMaps map)
    {
        const double PSC4 = 0.7, BETAE = 5.5, BETAF1 = 4.0;
        double cosLat = Math.Cos(pnt.Loc.Lat);
        // E layer
        double v = map.ComputeVarMap(VarMapKind.Er, pnt.Loc.Lat, pnt.EastLon, cosLat);
        if (v < 0.36) v = 0.36 * Math.Sqrt(1 + 0.0098 * map.Ssn);
        pnt.E.Fo = v; pnt.E.Hm = 110; pnt.E.Ym = 110 / BETAE;
        pnt.Absorp = -0.04 * Math.Exp(-2.937 + 0.8445 * pnt.E.Fo);
        // F1 layer
        pnt.ZenMax = map.ComputeZenMax(pnt.MagDip);
        if (pnt.ZenAngle <= pnt.ZenMax)
        {
            pnt.F1.Fo = map.ComputeFoF1(pnt.ZenAngle);
            pnt.F1.Hm = 165 + 0.6428 / RinD * pnt.ZenAngle;
            pnt.F1.Ym = pnt.F1.Hm / BETAF1;
        }
        else pnt.F1.Fo = 0;
        // F2 layer
        double gm = Math.Abs(pnt.MagLat) - 0.25 * Math.PI;
        double z = pnt.ZenAngle * Sgn1(pnt.LocalTime - 0.5) + Math.PI;
        pnt.Rat = Math.Max(2, map.ComputeFixedMap(FixedMapKind.YmF2, gm, z));
        pnt.F2M3 = map.ComputeVarMap(VarMapKind.Fm3, pnt.MagDip, pnt.EastLon, cosLat);
        pnt.HpF2 = 1490 / pnt.F2M3 - 176;
        pnt.F2.Fo = map.ComputeVarMap(VarMapKind.F2, pnt.MagDip, pnt.EastLon, cosLat);
        pnt.F2.Fo += 0.5 * pnt.GyroFreq;
        pnt.F1.Fo = Math.Min(pnt.F1.Fo, pnt.F2.Fo - 0.2);
        pnt.F2.Hm = pnt.HpF2 - ComputeF2Retardation(pnt);
        pnt.F2.Ym = pnt.F2.Hm / pnt.Rat;
        // Es layer (non usato nei calcoli, come in DVOACAP)
        pnt.Es.Fo = map.ComputeVarMap(VarMapKind.EsM, pnt.MagDip, pnt.EastLon, cosLat) * PSC4;
        pnt.EsFo_Lo = map.ComputeVarMap(VarMapKind.EsL, pnt.MagDip, pnt.EastLon, cosLat) * PSC4;
        pnt.EsFo_Hi = map.ComputeVarMap(VarMapKind.EsU, pnt.MagDip, pnt.EastLon, cosLat) * PSC4;
        pnt.Es.Hm = 110;
    }
}

/// <summary>Profilo di densità elettronica e ionogramma di un punto di controllo.</summary>
public class IonoProfile
{
    public const double HmD = 70, HmE = 110, YmE = 20;
    public const double BotE = HmE - 0.85 * YmE, TopE = HmE + YmE;
    public const double Fnx = 1 - 0.85 * 0.85;
    public static readonly double Alp = 2 * (HmE - BotE) / (Fnx * YmE * YmE);

    double FcE, FcV_bot, FcV_top, FcF1, FcF2;
    double BotV, TopV, BotF1, TopF1, BotF2, SlopeV, SlopeF1;
    bool LinearF1;
    double FMhz = double.NaN, FTrueH;
    double[] DensTrueHeight, ElDensity;

    public double Lat, MagLat, LocalTimeE, LocalTimeF2;
    public LayerInfo E, F1, F2;
    public double[] IgramVertFreq, IgramTrueHeight, IgramVirtHeight, DevLoss;
    public int[,] ObliqueFreq;
    public double AbsorptionIndex, GyroFreq;
    public Distribution ExcessiveSystemLoss;

    public LayerInfo Layer(IonoLayer l) => l == IonoLayer.E ? E : l == IonoLayer.F1 ? F1 : F2;

    // ---------- helper ----------
    public static int GetIndexOf(double value, double[] arr)
    {
        int high = arr.Length - 1;
        if (value <= arr[1]) return 1;
        for (int f = 1; f <= high - 1; f++)
        {
            if (arr[f] == value) return f;
            if (Sgn1(value - arr[f]) != Sgn1(value - arr[f + 1])) return f;
        }
        return high;
    }

    public static double InterpolateTable(double x, double[] arrX, double[] arrY)
    {
        if (x <= arrX[1]) return arrY[1];
        int idx = GetIndexOf(x, arrX);
        if (idx == arrX.Length - 1 || x == arrX[idx]) return arrY[idx];
        double r = (x - arrX[idx]) / (arrX[idx + 1] - arrX[idx]);
        return arrY[idx] * (1 - r) + arrY[idx + 1] * r;
    }

    static void Interpolate(int startH, int endH, double[] arr)
    {
        double dif = (arr[endH] - arr[startH]) / (endH - startH);
        for (int h = startH + 1; h <= endH - 1; h++) arr[h] = arr[h - 1] + dif;
    }

    public static double CorrToMartynsTheorem(Reflection r)
    {
        double dH = (r.VirtHeight - r.TrueHeight) / EarthR;
        return dH * (r.TrueHeight + 2 * (EarthR + r.TrueHeight) * dH);
    }

    // ---------- electron density profile ----------
    public void ComputeElDensityProfile()
    {
        if (DensTrueHeight != null) return;
        DensTrueHeight = new double[51];
        ElDensity = new double[51];
        AnalyzeLayers();
        PopulateTrueHeightArray();
        PopulateElectronDensityArray();
    }

    void AnalyzeLayers()
    {
        const double XLow = 0.8516;
        double xUp = 0.98 * E.Fo / F2.Fo;
        BotV = HmE + YmE * Math.Sqrt(1 - XLow * XLow);
        BotF2 = F2.Hm - F2.Ym;
        FcE = Sqr(E.Fo);
        FcF2 = Sqr(F2.Fo);
        TopV = BotF2 + F2.Ym * (1 - Math.Sqrt(1 - xUp * xUp));
        FcV_top = xUp * xUp * FcF2;
        FcV_bot = XLow * XLow * FcE;
        SlopeV = TopV > BotV ? (FcV_top - FcV_bot) / (TopV - BotV) : 0;
        if (F1.Fo <= 0) return;
        FcF1 = Sqr(F1.Fo);
        BotF1 = F1.Hm - F1.Ym;
        TopF1 = F1.Hm + F1.Ym;
        double htw = BotF2 + F2.Ym * (1 - Math.Sqrt(1 - FcF1 / FcF2));
        if (htw > F1.Hm + 0.001)
        {
            LinearF1 = false;
            F1.Ym = Math.Min(F1.Ym, F1.Hm - HmE + 1);
            return;
        }
        double ys = Math.Max(1, htw - BotF1);
        SlopeF1 = FcF1 / ys;
        F1.Hm = htw;
        F1.Ym = ys;
        if (BotF2 < BotF1)
        {
            LinearF1 = false;
            F1.Ym = F1.Hm - Math.Max(BotF2, HmE - 1);
            return;
        }
        LinearF1 = true;
        double yb = Math.Max(0.17, 1 - Sqr(E.Fo / F1.Fo));
        yb = (F1.Hm - HmE) / yb;
        if (ys >= yb)
        {
            ys = yb;
            F1.Ym = ys;
            SlopeF1 = FcF1 / ys;
            BotF1 = HmE;
        }
        TopF1 = htw;
    }

    void PopulateTrueHeightArray()
    {
        var a = DensTrueHeight;
        double dif = Math.Max(0, 0.25 * (BotE - HmD));
        a[1] = HmD;
        a[2] = a[1] + dif;
        a[4] = BotE - Math.Min(1, dif);
        a[3] = 0.5 * (a[2] + a[4]);
        a[5] = BotE;
        a[11] = HmE;
        Interpolate(5, 11, a);
        a[17] = HmE + YmE;
        Interpolate(11, 17, a);
        a[11] = 0.5 * (a[10] + a[12]);
        a[50] = F2.Hm;
        if (F1.Fo == 0 || (F2.Hm - F2.Ym) <= (F1.Hm - F1.Ym + 0.00001))
        {
            a[18] = F2.Hm - F2.Ym;
            Interpolate(18, 50, a);
        }
        else
        {
            a[18] = Math.Max(a[17] + 1, F1.Hm - F1.Ym);
            a[28] = F1.Hm;
            Interpolate(18, 28, a);
            Interpolate(28, 50, a);
        }
    }

    void PopulateElectronDensityArray()
    {
        double fsq = Fnx * Math.Exp(-Alp * (BotE - HmD));
        BotF1 = F1.Fo > 0 ? Math.Max(HmE, F1.Hm - F1.Ym) : 0;
        for (int h = 1; h <= 50; h++)
        {
            double height = DensTrueHeight[h];
            double fnD = 0, fnE = 0, fnVal = 0, fnF1 = 0, fnF2 = 0;
            if (height > BotV && height < TopV) fnVal = FcV_top + SlopeV * (height - TopV);
            if (height < BotE) fnD = FcE * fsq * Math.Exp(Alp * (height - HmD));
            else if (height <= TopE) fnE = FcE * (1 - Sqr((height - HmE) / YmE));
            if (F1.Fo > 0 && height >= BotF1 && height <= TopF1)
                fnF1 = LinearF1 ? SlopeF1 * (height - (F1.Hm - F1.Ym)) : FcF1 * (1 - Sqr((height - F1.Hm) / F1.Ym));
            if (height >= BotF2) fnF2 = FcF2 * (1 - Sqr((height - F2.Hm) / F2.Ym));
            ElDensity[h] = Math.Max(Math.Max(Math.Max(fnD, fnE), Math.Max(fnVal, fnF1)), fnF2);
        }
    }

    double DensityToHeight(double dens)
    {
        if (dens <= ElDensity[1]) return DensTrueHeight[1];
        for (int h = 2; h <= 50; h++)
            if (dens <= ElDensity[h])
            {
                double r = (dens - ElDensity[h - 1]) / (ElDensity[h] - ElDensity[h - 1]);
                return DensTrueHeight[h - 1] * (1 - r) + DensTrueHeight[h] * r;
            }
        return DensTrueHeight[50];
    }

    double HeightToDensity(double height)
    {
        if (height <= DensTrueHeight[1]) return ElDensity[1];
        if (height >= DensTrueHeight[50]) return ElDensity[50];
        for (int h = 2; h <= 50; h++)
            if (height <= DensTrueHeight[h])
            {
                double r = (height - DensTrueHeight[h - 1]) / (DensTrueHeight[h] - DensTrueHeight[h - 1]);
                return ElDensity[h - 1] * (1 - r) + ElDensity[h] * r;
            }
        return ElDensity[1];
    }

    public double GetTrueHeight(double mhz)
    {
        FMhz = mhz;
        FTrueH = DensityToHeight(mhz * mhz);
        return FTrueH;
    }

    public double GetVirtualHeightGauss(double mhz)
    {
        if (mhz != FMhz) GetTrueHeight(mhz);
        double ht = FTrueH - DensTrueHeight[1];
        double dens = mhz * mhz, result = 0;
        for (int i = 0; i < XT.Length; i++)
        {
            double ymup = DensTrueHeight[1] + ht * (1 - TWDIV * (1 - XT[i]));
            ymup = Math.Min(0.9999, HeightToDensity(ymup) / dens);
            ymup = 1 / Math.Sqrt(1 - ymup);
            double zmup = DensTrueHeight[1] + ht * (1 - TWDIV * (1 + XT[i]));
            zmup = Math.Min(0.9999, HeightToDensity(zmup) / dens);
            zmup = 1 / Math.Sqrt(1 - zmup);
            result += WT[i] * (ymup + zmup);
        }
        return DensTrueHeight[1] + ht * TWDIV * result;
    }

    // ---------- ionogram ----------
    public void ComputeIonogram()
    {
        if (IgramTrueHeight != null) return;
        if (DensTrueHeight == null) ComputeElDensityProfile();
        IgramTrueHeight = new double[31];
        IgramVirtHeight = new double[31];
        var f = IgramVertFreq = new double[31];
        f[1] = 0.01;
        f[4] = E.Fo * Math.Sqrt(Fnx);
        Interpolate(1, 4, f);
        f[9] = 0.957 * E.Fo;
        f[10] = 0.99 * E.Fo;
        Interpolate(4, 9, f);
        f[11] = 1.05 * E.Fo;
        f[30] = 0.99 * F2.Fo;
        f[29] = 0.98 * F2.Fo;
        f[28] = 0.96 * F2.Fo;
        f[27] = 0.92 * F2.Fo;
        if (F1.Fo > 0)
        {
            f[20] = 0.99 * F1.Fo;
            Interpolate(11, 20, f);
            f[21] = 1.01 * F1.Fo;
            Interpolate(21, 27, f);
        }
        else Interpolate(11, 27, f);
        for (int i = 1; i <= 30; i++)
        {
            IgramTrueHeight[i] = GetTrueHeight(f[i]);
            IgramVirtHeight[i] = GetVirtualHeightGauss(f[i]);
        }
    }

    public void ComputeObliqueFreqs(int angleCount)
    {
        if (ObliqueFreq != null) return;
        ObliqueFreq = new int[angleCount + 1, IgramTrueHeight.Length];
        for (int a = 1; a <= angleCount; a++)
        {
            double rCosA = EarthR * Math.Cos(Angles[a]);
            for (int h = 1; h < IgramTrueHeight.Length; h++)
                ObliqueFreq[a, h] = (int)(1000 * IgramVertFreq[h] / Math.Sqrt(1 - Sqr(rCosA / (EarthR + IgramTrueHeight[h]))));
        }
    }

    public int AngleCountHigh => ObliqueFreq.GetLength(0) - 1;

    // variabili condivise con ComputeExp (nell'originale è una funzione annidata che modifica Cf)
    double devHm, devHz, devCf, devA;
    double ComputeExp(int h, double ym, double mx = 0.05)
    {
        devCf = -2 * (IgramTrueHeight[h] - devHz) / ym;
        devCf = Math.Max(-10, devCf);
        devCf = devA * Math.Exp(devCf);
        if (mx > 0) devCf = Math.Max(mx, devCf);
        return Math.Max(0, devCf * (IgramVirtHeight[h] - IgramTrueHeight[h] - devHm));
    }

    public void ComputeDeviativeLoss(MufInfo[] mufs)
    {
        if (DevLoss != null) return;
        DevLoss = new double[31];
        var mE = mufs[(int)IonoLayer.E];
        var mF1 = mufs[(int)IonoLayer.F1];
        var mF2 = mufs[(int)IonoLayer.F2];
        devA = 0.2;
        devHz = HmE - YmE;
        devHm = mE.Ref.VirtHeight - mE.Ref.TrueHeight;
        for (int h = 1; h <= 10; h++)
            if (IgramTrueHeight[h] > mE.Ref.TrueHeight) DevLoss[h] = ComputeExp(h, YmE, 0);
        if (F1.Fo > 0)
        {
            devA = devCf;
            devHz = IgramTrueHeight[11];
            devHm = IgramVirtHeight[13] - IgramTrueHeight[13];
            for (int h = 11; h <= 12; h++) DevLoss[h] = ComputeExp(h, F1.Ym);
            DevLoss[13] = 0;
            devA = 0.1;
            devHm = mF1.Ref.VirtHeight - mF1.Ref.TrueHeight;
            for (int h = 14; h <= 20; h++)
                if (IgramTrueHeight[h] > mF1.Ref.TrueHeight) DevLoss[h] = ComputeExp(h, F1.Ym);
            devA = devCf;
            devHz = IgramTrueHeight[21];
            devHm = IgramVirtHeight[23] - IgramTrueHeight[23];
            for (int h = 21; h <= 22; h++) DevLoss[h] = ComputeExp(h, F2.Ym);
            DevLoss[23] = 0;
            devA = 0.1;
            devHm = mF2.Ref.VirtHeight - mF2.Ref.TrueHeight;
            for (int h = 24; h <= 30; h++)
                if (IgramTrueHeight[h] > mF2.Ref.TrueHeight) DevLoss[h] = ComputeExp(h, F2.Ym);
        }
        else
        {
            devA = devCf;
            devHz = IgramTrueHeight[11];
            devHm = IgramVirtHeight[13] - IgramTrueHeight[13];
            for (int h = 11; h <= 12; h++) DevLoss[h] = ComputeExp(h, F2.Ym);
            DevLoss[13] = 0;
            devA = 0.1;
            devHm = mF2.Ref.VirtHeight - mF2.Ref.TrueHeight;
            for (int h = 14; h <= 30; h++)
                if (IgramTrueHeight[h] > mF2.Ref.TrueHeight) DevLoss[h] = ComputeExp(h, F2.Ym, 0.5);
        }
    }

    /// <summary>Angoli di penetrazione per E, F1, F2.</summary>
    public double[] ComputePenetrationAngles(double mhz)
    {
        var r = new double[3];
        double frat = Sqr(IgramVertFreq[10] / mhz);
        double Elev(double height)
        {
            double x = (EarthR + height) * Math.Sqrt(1 - frat) / EarthR;
            return x > 0.999999 ? 0 : Math.Acos(x);
        }
        if (frat < 0.9999) r[0] = Elev(IgramTrueHeight[10]);
        else { r[0] = JUST_BELOW_MAX_ELEV; r[1] = HALF_PI; r[2] = HALF_PI; return r; }
        if (F1.Fo > 0)
        {
            frat = Sqr(IgramVertFreq[20] / mhz);
            if (frat < 0.9999) r[1] = Elev(IgramTrueHeight[20]);
            else { r[1] = 89.9 * RinD; r[2] = 90 * RinD; return r; }
        }
        else r[1] = r[0];
        if (mhz <= IgramVertFreq[30] + 0.0001) { r[2] = MAX_NON_POLE_LAT; return r; }
        double xm28 = (EarthR + IgramTrueHeight[28]) * Math.Sqrt(1 - Sqr(IgramVertFreq[28] / mhz));
        double xm29 = (EarthR + IgramTrueHeight[29]) * Math.Sqrt(1 - Sqr(IgramVertFreq[29] / mhz));
        double xm30 = (EarthR + IgramTrueHeight[30]) * Math.Sqrt(1 - Sqr(IgramVertFreq[30] / mhz));
        double xm;
        if (xm30 >= xm29) xm = xm28 > xm30 ? xm28 : xm30;
        else xm = xm29 >= xm28 ? xm29 : xm28;
        xm /= EarthR;
        r[2] = xm > 0.999999 ? 0 : Math.Acos(xm);
        return r;
    }

    public void PopulateModeInfo(ref ModeInfo mode, int idx, double frac = 0)
    {
        if (frac == 0)
        {
            mode.Ref.TrueHeight = IgramTrueHeight[idx];
            mode.Ref.VirtHeight = IgramVirtHeight[idx];
            mode.Ref.VertFreq = IgramVertFreq[idx];
            mode.Ref.DevLoss = DevLoss[idx];
        }
        else
        {
            mode.Ref.TrueHeight = IgramTrueHeight[idx] * (1 - frac) + IgramTrueHeight[idx + 1] * frac;
            mode.Ref.VirtHeight = IgramVirtHeight[idx] * (1 - frac) + IgramVirtHeight[idx + 1] * frac;
            mode.Ref.VertFreq = IgramVertFreq[idx] * (1 - frac) + IgramVertFreq[idx + 1] * frac;
            mode.Ref.DevLoss = DevLoss[idx] * (1 - frac) + DevLoss[idx + 1] * frac;
        }
    }
}
