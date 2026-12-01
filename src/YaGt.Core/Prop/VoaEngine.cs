// Port di DVOACAP (VE3NEA, MIT): AntGain.pas e VoaCapEng.pas.
// Differenza voluta rispetto all'originale: nel modello "via lunga" (oltre 7000 km) DVOACAP calcola la
// perdita prima di assegnare i guadagni d'antenna, che così vengono ignorati; qui i guadagni (Tx all'angolo
// di partenza, Rx all'angolo d'arrivo) entrano nella perdita. Con l'antenna isotropa i risultati non cambiano.
namespace YaGt.Core.Prop;

using static V;

/// <summary>Guadagno d'antenna in dBi; angoli in radianti, frequenza in MHz.</summary>
public interface IVoaAntenna
{
    double GainDb(double freqMHz, double elevRad, double azimuthRad);
}

public sealed class IsotropicAntenna : IVoaAntenna
{
    public static readonly IsotropicAntenna Instance = new IsotropicAntenna();
    public double GainDb(double freqMHz, double elevRad, double azimuthRad) => 0;
}

/// <summary>Antenne della stazione, scelte per frequenza; se nessuna copre la frequenza, isotropa.</summary>
public class AntennaFarm
{
    public readonly List<(double LowMHz, double HighMHz, IVoaAntenna Ant)> Ants = new List<(double, double, IVoaAntenna)>();
    public IVoaAntenna Current { get; private set; } = IsotropicAntenna.Instance;
    public double Azimuth;  // rad
    public double Freq;

    public void Select(double freq)
    {
        Freq = freq;
        foreach (var a in Ants)
            if (freq >= a.LowMHz && freq <= a.HighMHz) { Current = a.Ant; return; }
        Current = IsotropicAntenna.Instance;
    }

    public double GainDb(double elev) => Current.GainDb(Freq, elev, Azimuth);
}

public class VoacapEngine
{
    readonly GeoMagneticField mag = new GeoMagneticField();
    readonly FourierMaps map = new FourierMaps();
    readonly NoiseModel noise = new NoiseModel();
    Reflectrix refl;
    double absorptionIndex, adjDELoss, adjCCIR252_A, adjCCIR252_B, adjSignal10, adjSignal90, adjAuroral;
    double freq;
    IonoProfile currProf;
    ControlPoint[] ctrlPts;
    IonoProfile[] profiles;
    ModeInfo[] modes;
    Distribution avgLoss;
    int bestMode;
    double txPowerDbw;

    public readonly PathGeometry Path = new PathGeometry();
    public readonly CircuitMuf MufCalc = new CircuitMuf();
    public readonly AntennaFarm TxAnts = new AntennaFarm(), RxAnts = new AntennaFarm();
    public VoaParams Pm = new VoaParams();
    public GeoPoint RxLoc;
    public double UtcTime;   // frazione di giorno
    public double[] Freqs;
    public Prediction[] Results;
    public NoiseModel Noise => noise;

    public VoacapEngine()
    {
        noise.Map = map;
        MufCalc.Path = Path;
        MufCalc.Map = map;
        MufCalc.MinAngle = Pm.MinAngle;
    }

    public void Predict()
    {
        txPowerDbw = ToDb(Pm.TxPower);
        MufCalc.MinAngle = Pm.MinAngle;
        Results = new Prediction[Freqs.Length];
        map.SetMonthSsnUtc(Pm.Month, Pm.Ssn, UtcTime);
        Path.LongPath = Pm.LongPath;
        Path.SetTxRx(Pm.TxLoc, RxLoc);
        RxLoc = Path.Rx;
        Pm.TxLoc = Path.Tx;
        TxAnts.Azimuth = Path.AzimTR;
        RxAnts.Azimuth = Path.AzimRT;
        ComputeControlPoints();
        foreach (var p in ctrlPts) ComputeGeoParams(p);
        foreach (var p in ctrlPts) LayerParams.ComputeIonoParams(p, map);
        noise.ManMadeNoiseAt3MHz = Pm.ManMadeNoiseAt3MHz;
        noise.ComputeNoiseAt1Mhz(RxLoc, LocalTime(UtcTime, RxLoc.Lon));
        CreateIonoProfiles();
        MufCalc.ComputeCircuitMuf(profiles);
        if (Freqs[Freqs.Length - 1] == 0) Freqs[Freqs.Length - 1] = MufCalc.Muf;
        currProf = CircuitMuf.SelectProfile(profiles);
        currProf.ComputeIonogram();
        currProf.ComputeObliqueFreqs(GetAngleCount());
        currProf.ComputeDeviativeLoss(MufCalc.Info);
        AdjustSignalDistributionTables(currProf);
        if (Path.Dist >= Rad_7000Km)
        {
            foreach (var p in new[] { profiles[0], profiles[profiles.Length - 1] })
            {
                p.ComputeIonogram();
                p.ComputeObliqueFreqs(GetAngleCount());
                p.ComputeDeviativeLoss(MufCalc.Info);
            }
        }
        for (int f = 0; f < Freqs.Length; f++)
        {
            freq = Freqs[f];
            TxAnts.Select(freq);
            RxAnts.Select(freq);
            noise.ComputeDistribution(freq, profiles[profiles.Length - 1].F2.Fo);
            refl = new Reflectrix(Pm.MinAngle, freq, currProf);
            Results[f] = EvaluateShortModel();
            if (Path.Dist >= Rad_7000Km) Results[f] = CombineShortAndLong(Results[f], EvaluateLongModel());
        }
    }

    void ComputeControlPoints()
    {
        double d = Path.Dist;
        if (d <= Rad_2000Km_01)
            ctrlPts = new[] { Cp(0.5 * d) };
        else if (d <= Rad_4000Km)
            ctrlPts = new[] { Cp(Rad_1000Km), Cp(0.5 * d), Cp(d - Rad_1000Km) };
        else
            ctrlPts = new[] { Cp(Rad_1000Km), Cp(Rad_2000Km), Cp(0.5 * d), Cp(d - Rad_2000Km), Cp(d - Rad_1000Km) };
    }

    ControlPoint Cp(double dist) => new ControlPoint { Loc = Path.GetPointAtDist(dist) };

    /// <summary>Punti di controllo dell'ultima previsione (posizione, foF2, ecc.).</summary>
    public ControlPoint[] ControlPoints => ctrlPts;

    void ComputeGeoParams(ControlPoint p)
    {
        p.EastLon = p.Loc.Lon >= 0 ? p.Loc.Lon : TWO_PI + p.Loc.Lon;
        mag.Compute(p);
        if (map.ComputeFixedMap(FixedMapKind.LandMass, p.Loc.Lat, p.EastLon) >= 0) { p.GndSig = 0.001; p.GndEps = 4; }
        else { p.GndSig = 5; p.GndEps = 80; }
        p.ZenAngle = ZenithAngle(p.Loc, UtcTime, Pm.Month);
        p.LocalTime = LocalTime(UtcTime, p.Loc.Lon);
    }

    static void Fill(IonoProfile pr, ControlPoint e, ControlPoint f2, double lat)
    {
        pr.E = e.E; pr.F1 = e.F1; pr.F2 = f2.F2;
        pr.Lat = lat; pr.MagLat = e.MagLat;
        pr.LocalTimeE = e.LocalTime; pr.LocalTimeF2 = f2.LocalTime;
        pr.GyroFreq = e.GyroFreq;
    }

    void CreateIonoProfiles()
    {
        int n = 1 + (ctrlPts.Length >> 1);
        profiles = new IonoProfile[n];
        for (int i = 0; i < n; i++) profiles[i] = new IonoProfile();
        var c = ctrlPts;
        switch (n)
        {
            case 1: Fill(profiles[0], c[0], c[0], c[0].Loc.Lat); break;
            case 2:
                Fill(profiles[0], c[0], c[1], c[1].Loc.Lat);
                Fill(profiles[1], c[2], c[1], c[1].Loc.Lat);
                break;
            case 3:
                Fill(profiles[0], c[0], c[1], c[1].Loc.Lat);
                Fill(profiles[1], c[2], c[2], c[2].Loc.Lat);
                Fill(profiles[2], c[4], c[3], c[3].Loc.Lat);
                break;
        }
        foreach (var p in profiles)
        {
            if (p.F1.Fo > 0)
            {
                if (p.F1.Fo <= p.E.Fo + 0.2) p.F1.Fo = 0;
                else if (p.F2.Fo <= p.F1.Fo + 0.2) p.F1.Fo = 0;
                else p.F1.Hm = Math.Min(p.F1.Hm, p.F2.Hm);
            }
            p.F2.Ym = Math.Min(p.F2.Ym, p.F2.Hm - p.E.Hm - 2);
        }
    }

    void StoreFoundModes(ModeInfo[] found)
    {
        int old = modes.Length;
        Array.Resize(ref modes, old + found.Length);
        Array.Copy(found, 0, modes, old, found.Length);
    }

    int GetAngleCount()
    {
        int[] NANGX = { 40, 34, 29, 24, 19, 14, 12, 9 };
        int r = Math.Min(7, (int)(Path.Dist / Rad_2000Km));
        r = NANGX[r];
        if (Pm.MinAngle > 0 && Angles[r] < Pm.MinAngle + 10 * RinD)
            for (int i = 1; i <= 40; i++)
                if (Angles[i] >= Pm.MinAngle + 8.5 * RinD) { r = i; break; }
        return r;
    }

    void AdjustSignalDistributionTables(IonoProfile prof)
    {
        absorptionIndex = 0;
        double avgFoE = 0, avgMagLat = 0;
        avgLoss = new Distribution();
        foreach (var p in profiles)
        {
            avgFoE += p.E.Fo;
            avgMagLat += Math.Abs(p.MagLat);
            p.AbsorptionIndex = Math.Max(0.1, -0.04 + Math.Exp(-2.937 + 0.8445 * p.E.Fo));
            absorptionIndex += p.AbsorptionIndex;
            p.ExcessiveSystemLoss = map.ComputeExcessiveSystemLoss(p.MagLat, p.LocalTimeE, Path.Dist > Rad_2500Km);
            var x = p.ExcessiveSystemLoss;
            avgLoss.Value.Mdn += x.Value.Mdn;
            avgLoss.Value.Lo += x.Value.Lo;
            avgLoss.Value.Hi += x.Value.Hi;
            avgLoss.Error.Mdn += x.Error.Mdn;
            avgLoss.Error.Lo = avgLoss.Error.Hi + x.Error.Lo; // come in DVOACAP
            avgLoss.Error.Hi += x.Error.Hi;
        }
        int n = profiles.Length;
        avgFoE /= n; avgMagLat /= n; absorptionIndex /= n;
        avgLoss.Value.Mdn /= n; avgLoss.Value.Lo /= n; avgLoss.Value.Hi /= n;
        avgLoss.Error.Mdn /= n; avgLoss.Error.Lo /= n; avgLoss.Error.Hi /= n;

        adjDELoss = IonoProfile.InterpolateTable(90, prof.IgramTrueHeight, prof.IgramVertFreq) / prof.E.Fo;
        if (avgFoE > 2) { adjCCIR252_A = 1.359; adjCCIR252_B = 8.617; }
        else if (avgFoE > 0.5) { adjCCIR252_A = 1.359 * (avgFoE - 0.5) / 1.5; adjCCIR252_B = 8.617 * (avgFoE - 0.5) / 1.5; }
        else { adjCCIR252_A = 0; adjCCIR252_B = 0; }

        var f2 = MufCalc.Info[2];
        double ftab;
        if (avgMagLat <= 40 * RinD) ftab = f2.Fot;
        else if (avgMagLat <= 50 * RinD) ftab = f2.Fot - (avgMagLat - 40 * RinD) * (f2.Fot - 10) / (10 * RinD);
        else ftab = 10;
        double eslsm = 0, pes = 0;
        double pf2 = Math.Max(0.1, CircuitMuf.CalcMufProb(ftab, f2.Muf, f2.Muf, f2.SigLo, f2.SigHi));
        double f2lsm = -ToDb(pf2);
        adjAuroral = Math.Max(0, avgLoss.Value.Mdn - eslsm - f2lsm);
        pf2 = Math.Max(0.1, CircuitMuf.CalcMufProb(ftab, f2.Hpf, f2.Hpf, f2.SigLo, f2.SigHi));
        adjSignal90 = Math.Max(0.5, NORM_DECILE * avgLoss.Value.Lo - ToDb(1 - pes) - eslsm - ToDb(pf2) - f2lsm);
        pf2 = Math.Max(0.1, CircuitMuf.CalcMufProb(ftab, f2.Fot, f2.Fot, f2.SigLo, f2.SigHi));
        adjSignal10 = Math.Max(1, NORM_DECILE * avgLoss.Value.Hi + ToDb(1 - pes) + eslsm + ToDb(pf2) + f2lsm);
    }

    double GroundReflectionLoss(int idx, double elev, double f)
    {
        if (elev < 1e-8) return 6;
        var c = ctrlPts[idx];
        double x = 18000 * c.GndSig / f;
        double t = Math.Cos(elev), q = Math.Sin(elev);
        double r = q * q, s = r * r;
        double ert = c.GndEps - t * t;
        double rho = Math.Sqrt(ert * ert + x * x);
        double a = -Math.Atan(x / ert);
        double u = c.GndEps * c.GndEps + x * x;
        double v = Math.Sqrt(u);
        double asxv = Math.Asin(x / v);
        double cv = Math.Sqrt(rho * rho + u * u * s - 2 * rho * u * r * Math.Cos(a + 2 * asxv)) /
                    (rho + u * r + 2 * Math.Sqrt(rho) * v * q * Math.Cos(0.5 * a + asxv));
        double ch = Math.Sqrt(rho * rho + s - 2 * rho * r * Math.Cos(a)) /
                    (rho + r + 2 * Math.Sqrt(rho) * q * Math.Cos(0.5 * a));
        return Math.Abs(4.3429 * Math.Log(0.5 * (ch * ch + cv * cv)));
    }

    void ComputeSignal(ref ModeInfo m)
    {
        var mi = MufCalc.Info[(int)m.Layer];
        double ac = 677.2 * absorptionIndex;
        double bc = Math.Pow(freq + currProf.GyroFreq, 1.98);
        int hopCnt = (int)(Path.Dist / m.HopDist + 0.01);
        int hopCnt2 = Math.Min(2, hopCnt);
        double pathLen = hopCnt * PathGeometry.HopLength3D(m.Ref.Elevation, m.HopDist, m.Ref.VirtHeight);
        m.Sig.Delay_ms = pathLen / VofL;
        m.FreeSpaceLoss = 32.45 + 2 * ToDb(pathLen * freq);
        double nSqr, hEff, adx;
        if (m.Ref.VertFreq <= currProf.E.Fo)
        {
            nSqr = m.Ref.TrueHeight >= HTLOSS ? 10.2 : XNUZ * Math.Exp(-2 * (1 + 3 * (m.Ref.TrueHeight - 70) / 18) / HNU);
            hEff = Math.Min(100, m.Ref.TrueHeight);
            adx = adjCCIR252_A + adjCCIR252_B * Math.Log(Math.Max(m.Ref.VertFreq / currProf.E.Fo, adjDELoss));
        }
        else { nSqr = 10.2; hEff = 100; adx = 0; }
        m.AbsorptionLoss = ac / (bc + nSqr) / PathGeometry.CosOfIncidence(m.Ref.Elevation, hEff);
        m.GroundLoss = 0;
        for (int p = 0; p < ctrlPts.Length; p++) m.GroundLoss += GroundReflectionLoss(p, m.Ref.Elevation, freq);
        m.GroundLoss /= ctrlPts.Length;
        m.DeviationTerm = m.Ref.DevLoss / (bc + nSqr) * (Math.Pow(m.Ref.VertFreq + currProf.GyroFreq, 1.98) + nSqr) /
                          PathGeometry.CosOfIncidence(m.Ref.Elevation, m.Ref.VirtHeight) + adx;
        m.Obscuration = 0;
        double obscur10 = 0, obscur90 = 0;
        m.Sig.TxGain_dB = TxAnts.GainDb(m.Ref.Elevation);
        m.Sig.RxGain_dB = RxAnts.GainDb(m.Ref.Elevation);
        m.Sig.TotalLoss_dB = m.FreeSpaceLoss + hopCnt * (m.AbsorptionLoss + m.DeviationTerm) + m.GroundLoss * (hopCnt - 1) +
                             hopCnt2 * m.Obscuration + adjAuroral - m.Sig.RxGain_dB - m.Sig.TxGain_dB;
        double modeMufElev = PathGeometry.CalcElevationAngle(m.HopDist, mi.Ref.VirtHeight);
        double modeMuf = mi.Ref.VertFreq / PathGeometry.CosOfIncidence(modeMufElev, mi.Ref.TrueHeight);
        m.Sig.MufDay = CircuitMuf.CalcMufProb(freq, modeMuf, mi.Muf, mi.SigLo, mi.SigHi);
        if (m.Sig.MufDay < 1e-4) m.Sig.TotalLoss_dB -= Math.Max(-24, 8 * Math.Log10(m.Sig.MufDay) + 32);
        double sec = 1 / PathGeometry.CosOfIncidence(m.Ref.Elevation, m.Ref.TrueHeight);
        double xmuf = mi.Ref.VertFreq * sec;
        double xls = CircuitMuf.CalcMufProb(freq, xmuf, mi.Muf, mi.SigLo, mi.SigHi);
        xls = -ToDb(Math.Max(1e-6, xls)) * sec;
        m.Sig.TotalLoss_dB += hopCnt * xls;
        double cpr = mi.Ref.VertFreq / mi.Muf;
        double xlsLo = CircuitMuf.CalcMufProb(freq, mi.Fot * sec * cpr, mi.Fot, mi.SigLo, mi.SigHi);
        xlsLo = -ToDb(Math.Max(1e-6, xlsLo)) * sec;
        double xlsHi = CircuitMuf.CalcMufProb(freq, mi.Hpf * sec * cpr, mi.Hpf, mi.SigLo, mi.SigHi);
        xlsHi = -ToDb(Math.Max(1e-6, xlsHi)) * sec;
        m.Sig.Power10 = Math.Min(25, adjSignal10 + hopCnt2 * (obscur10 - m.Obscuration) + hopCnt * (xlsLo - xls));
        m.Sig.Power90 = Math.Min(25, adjSignal90 + hopCnt2 * (m.Obscuration - obscur90) + hopCnt * (xls - xlsHi));
        m.Sig.Field_dBuV = 107.2 + txPowerDbw + 2 * ToDb(freq) - m.Sig.TotalLoss_dB - m.Sig.RxGain_dB;
        m.Sig.Power_dBW = txPowerDbw - m.Sig.TotalLoss_dB;
        m.Sig.Snr_dB = m.Sig.Power_dBW - noise.Combined;
    }

    Prediction EvaluateShortModel()
    {
        modes = new ModeInfo[0];
        int minHops = Math.Min(MufCalc.Info[0].HopCount, MufCalc.Info[2].HopCount);
        if (currProf.F1.Fo > 0) minHops = Math.Min(minHops, MufCalc.Info[1].HopCount);
        int hopsB, hopsE;
        if (refl.MaxDistance <= 0) { hopsB = minHops; hopsE = minHops; }
        else
        {
            hopsB = (int)(Path.Dist / refl.MaxDistance) + 1;
            hopsB = Math.Max(minHops, hopsB);
            int maxHops = (int)(Path.Dist / refl.SkipDistance);
            maxHops = Math.Max(hopsB, maxHops);
            hopsE = Math.Min(maxHops, hopsB + 2);
            if (hopsB > minHops) hopsB = Math.Max(minHops, hopsE - 2);
        }
        for (int h = hopsB; h <= hopsE; h++)
        {
            refl.FindModes(Path.Dist / h, h);
            refl.AddOverTheMufAndVertModes(Path.Dist / h, h, MufCalc);
            StoreFoundModes(refl.Modes);
        }
        for (int m = 0; m < modes.Length; m++) ComputeSignal(ref modes[m]);
        var r = AnalyzeReliability();
        r.ServiceProb = CalcServiceProb();
        r.MultiPathProb = CalcMultiPathProb();
        r.Method = PredMethod.Short;
        r.ModeR = r.ModeT;
        r.RxElevation = r.TxElevation;
        return r;
    }

    Prediction EvaluateLongModel()
    {
        var txRefl = profiles[0] == currProf ? refl : new Reflectrix(Pm.MinAngle, freq, profiles[0]);
        var last = profiles[profiles.Length - 1];
        var rxRefl = last == currProf ? refl : new Reflectrix(Pm.MinAngle, freq, last);
        return DoEvaluateLongModel(txRefl, rxRefl);
    }

    Prediction CombineShortAndLong(Prediction s, Prediction l)
    {
        double sp10 = s.Sig.Power_dBW - Math.Abs(s.Sig.Power10);
        double lp10 = l.Sig.Power_dBW - Math.Abs(l.Sig.Power10);
        if (Path.Dist < Rad_7000Km) return s;
        if (sp10 > lp10) return s;
        if (Path.Dist >= Rad_10000Km) return l;
        var r = l;
        r.Method = PredMethod.Smooth;
        double k = (Path.Dist - Rad_7000Km) / (Rad_10000Km - Rad_7000Km);
        double pwr = sp10 + ToDb(k * (FromDb(lp10 - sp10) - 1) + 1);
        r.Sig.Power_dBW = pwr + l.Sig.Power10;
        r.Sig.TotalLoss_dB = txPowerDbw - r.Sig.Power_dBW;
        r.Sig.Snr_dB = r.Sig.Power_dBW - noise.Combined;
        r.Sig.Field_dBuV = 107.2 + txPowerDbw + 2 * ToDb(freq) - r.Sig.TotalLoss_dB - r.Sig.RxGain_dB;
        CalcReliability(ref r.Sig, true);
        r.RequiredPower = CalcRequiredPower(r.Sig);
        r.SnrXX = Pm.RequiredSnr - r.RequiredPower;
        modes = new ModeInfo[1];
        modes[0].Ref.VirtHeight = r.VirtHeight;
        modes[0].Sig = r.Sig;
        r.ServiceProb = CalcServiceProb();
        return r;
    }

    void CalcReliability(ref SignalInfo sig, bool clamp = false)
    {
        sig.Snr10 = Math.Sqrt(Sqr(noise.CombinedNoise.Value.Hi) + Sqr(sig.Power10));
        sig.Snr90 = Math.Sqrt(Sqr(noise.CombinedNoise.Value.Lo) + Sqr(sig.Power90));
        if (clamp)
        {
            sig.Snr10 = Math.Max(0.2, sig.Snr10);
            sig.Snr90 = Math.Min(30, sig.Snr90);
        }
        double z = Pm.RequiredSnr - sig.Snr_dB;
        z = z <= 0 ? z / (sig.Snr10 / NORM_DECILE) : z / (sig.Snr90 / NORM_DECILE);
        sig.Reliability = 1 - CumulativeNormal(z);
    }

    int FindBestMode()
    {
        int b = 0;
        for (int m = 1; m < modes.Length; m++)
        {
            ref var x = ref modes[m];
            ref var r = ref modes[b];
            if (x.Sig.Reliability > r.Sig.Reliability + 0.05) b = m;
            else if (x.Sig.Reliability < r.Sig.Reliability - 0.05) continue;
            else if (x.HopCnt < r.HopCnt) b = m;
            else if (x.HopCnt > r.HopCnt) continue;
            else if (x.Sig.Snr_dB > r.Sig.Snr_dB) b = m;
        }
        return b;
    }

    Prediction AnalyzeReliability()
    {
        var r = new Prediction();
        if (modes.Length == 0) return r;
        for (int m = 0; m < modes.Length; m++)
            if (modes[m].Ref.VirtHeight <= 70) modes[m].Sig.Reliability = 0.001;
            else CalcReliability(ref modes[m].Sig);
        bestMode = FindBestMode();
        var b = modes[bestMode];
        r.TxElevation = b.Ref.Elevation;
        r.VirtHeight = b.Ref.VirtHeight;
        r.HopCnt = b.HopCnt;
        r.Sig = b.Sig;
        r.Noise_dBW = noise.CombinedNoise.Value.Mdn;
        r.ModeT = b.Layer;
        if (modes.Length > 1)
        {
            CalcSumOfModes(ref r);
            r.Sig.Snr_dB = b.Sig.Snr_dB + r.Sig.Power_dBW - b.Sig.Power_dBW;
            CalcReliability(ref r.Sig, true);
        }
        r.RequiredPower = CalcRequiredPower(r.Sig);
        r.SnrXX = Pm.RequiredSnr - r.RequiredPower;
        return r;
    }

    int TmeIdx() => Math.Min(TME.Length - 1, Math.Abs((int)Math.Round(Pm.RequiredReliability * 100) - 50) / 5);

    double CalcRequiredPower(SignalInfo s)
    {
        int idx = TmeIdx();
        return Pm.RequiredReliability < 0.5
            ? Pm.RequiredSnr - s.Snr_dB - TME[idx] / TME[8] * s.Snr90
            : Pm.RequiredSnr - s.Snr_dB + TME[idx] / TME[8] * s.Snr10;
    }

    void CalcSumOfModes(ref Prediction res)
    {
        double maxPwr = -1000, maxLo = -1000, maxHi = -1000, maxFld = -1000;
        foreach (var m in modes)
        {
            maxPwr = Math.Max(maxPwr, m.Sig.Power_dBW);
            maxLo = Math.Max(maxLo, m.Sig.Power_dBW - m.Sig.Power10);
            maxHi = Math.Max(maxHi, m.Sig.Power_dBW + m.Sig.Power90);
            maxFld = Math.Max(maxFld, m.Sig.Field_dBuV);
        }
        double sLo = 0, s = 0, sHi = 0, sFld = 0, x;
        foreach (var m in modes)
        {
            var g = m.Sig;
            x = g.Power_dBW - g.Power10 - maxLo; if (x > -100) sLo += FromDb(x);
            x = g.Power_dBW - maxPwr; if (x > -100) s += FromDb(x);
            x = g.Power_dBW + g.Power90 - maxHi; if (x > -100) sHi += FromDb(x);
            x = g.Field_dBuV - maxFld; if (x > -100) sFld += FromDb(x);
        }
        res.Sig.Power_dBW = s > 0 ? maxPwr + ToDb(s) : -500;
        res.Sig.Power10 = sLo > 0 ? Math.Abs(res.Sig.Power_dBW - ToDb(sLo) - maxLo) : 0;
        res.Sig.Power10 = Math.Max(0.2, Math.Min(30, res.Sig.Power10));
        res.Sig.Power90 = sHi > 0 ? Math.Abs(maxHi + ToDb(sHi) - res.Sig.Power_dBW) : 0;
        res.Sig.Power90 = Math.Max(0.2, Math.Min(30, res.Sig.Power90));
        res.Sig.Field_dBuV = sFld > 0 ? maxFld + ToDb(sFld) : -500;
    }

    /// <summary>Nome del modo come in VOACAP: "2F2" (via corta) o "F2F2" (modello lungo).</summary>
    public string GetModeName(Prediction p) =>
        Path.Dist < Rad_7000Km ? p.HopCnt + LayerName(p.ModeT) : LayerName(p.ModeT) + LayerName(p.ModeR);

    double CalcServiceProb()
    {
        const double DR = 2;
        double result = 0.001;
        int idx = TmeIdx();
        double tmx = TME[idx], noisePwr, signalErr, noiseErr, sgn;
        var cn = noise.CombinedNoise;
        if (Pm.RequiredReliability >= 0.5)
        {
            noisePwr = tmx * cn.Value.Hi / NORM_DECILE;
            signalErr = tmx * avgLoss.Error.Hi;
            noiseErr = tmx * cn.Error.Hi / NORM_DECILE;
            sgn = -1;
        }
        else
        {
            noisePwr = tmx * cn.Value.Lo / NORM_DECILE;
            signalErr = tmx * avgLoss.Error.Lo;
            noiseErr = tmx * cn.Error.Lo / NORM_DECILE;
            sgn = 1;
        }
        foreach (var m in modes)
            if (m.Ref.VirtHeight > 70)
            {
                double signalPwr = Pm.RequiredReliability >= 0.5 ? TME[idx] * m.Sig.Power10 / NORM_DECILE : TME[idx] * m.Sig.Power90 / NORM_DECILE;
                double p50 = Math.Sqrt(Sqr(signalPwr) + Sqr(noisePwr));
                double p10 = p50 + Math.Sqrt(Sqr(cn.Error.Mdn) + Sqr(avgLoss.Error.Mdn) + Sqr(noiseErr) + Sqr(signalErr) + Sqr(DR));
                p50 = m.Sig.Snr_dB + sgn * p50;
                double z = (Pm.RequiredSnr - p50) / p10;
                result = Math.Max(result, 1 - CumulativeNormal(z));
            }
        return result;
    }

    double CalcMultiPathProb()
    {
        double result = 0.001;
        if (Path.Dist > Rad_7000Km || modes.Length == 0) return result;
        var b = modes[bestMode];
        double limit = b.Sig.Power_dBW - Pm.MultipathPowerTolerance;
        foreach (var m in modes)
            if (Math.Abs(m.Sig.Delay_ms - b.Sig.Delay_ms) > Pm.MaxTolerableDelay && m.Sig.Power_dBW > limit)
                result = Math.Max(result, m.Sig.Reliability);
        return result;
    }

    TripleValue CalcDeciles(double f, IonoLayer layer)
    {
        var mi = MufCalc.Info[(int)layer];
        double lMuf = -ToDb(CircuitMuf.CalcMufProb(f, mi.Muf, mi.Muf, mi.SigLo, mi.SigHi));
        double lFot = -ToDb(CircuitMuf.CalcMufProb(f, mi.Fot, mi.Fot, mi.SigLo, mi.SigHi));
        double lHpf = -ToDb(CircuitMuf.CalcMufProb(f, mi.Hpf, mi.Hpf, mi.SigLo, mi.SigHi));
        double cs = mi.Ref.VertFreq / mi.Muf;
        TripleValue r = new TripleValue();
        r.Lo = (lFot - lMuf) / cs;
        r.Hi = (lMuf - lHpf) / cs;
        return r;
    }

    Prediction DoEvaluateLongModel(Reflectrix txRefl, Reflectrix rxRefl)
    {
        modes = new ModeInfo[1];
        ref var md = ref modes[0];
        var txModes = ListModes(txRefl);
        var rxModes = ListModes(rxRefl);
        var bt = txModes[SelectOptimumAngle(txModes, TxAnts)];
        var br = rxModes[SelectOptimumAngle(rxModes, RxAnts)];
        double avgElev = 0.5 * (bt.Ref.Elevation + br.Ref.Elevation);
        md.Ref.VirtHeight = 0.5 * (bt.Ref.VirtHeight + br.Ref.VirtHeight);
        double hopDist = PathGeometry.HopDistance(avgElev, md.Ref.VirtHeight);
        double ramp = PathGeometry.HopLength3D(avgElev, hopDist, md.Ref.VirtHeight);
        double pathLen = ramp + (EarthR + md.Ref.VirtHeight) * Math.Max(0.001, Path.Dist - hopDist);
        double conv = pathLen / EarthR * Math.Cos(avgElev) / Math.Max(0.000001, Math.Abs(Math.Sin(Path.Dist)));
        conv = Math.Min(15, ToDb(conv));
        md.FreeSpaceLoss = 36.58 + 2 * ToDb(0.6214 * pathLen * freq) - conv;
        double distI = Path.Dist - 0.5 * (bt.HopDist + br.HopDist);
        double distM = CalcMModeDistance(distI, freq);
        double distF = Math.Max(0, distI - distM);
        double lossM = distM * EarthR * GetAbsPerKm(freq, avgElev, md.Ref.VirtHeight, distM, 0.1);
        double lossF = distF * EarthR * GetAbsPerKm(freq, avgElev, md.Ref.VirtHeight, distF, absorptionIndex);
        double txEnd = 0.5 * (bt.AbsorptionLoss + bt.DeviationTerm);
        double rxEnd = 0.5 * (br.AbsorptionLoss + br.DeviationTerm);
        md.GroundLoss = 0.5 * (bt.GroundLoss + br.GroundLoss);
        double hopCnt = Math.Max(1, distF / (0.5 * (bt.HopDist + br.HopDist)));
        md.Sig.TxGain_dB = TxAnts.GainDb(bt.Ref.Elevation);
        md.Sig.RxGain_dB = RxAnts.GainDb(br.Ref.Elevation);
        md.Sig.TotalLoss_dB = md.FreeSpaceLoss + txEnd + lossM + lossF + rxEnd + (hopCnt - 1) * md.GroundLoss + adjAuroral
                              - md.Sig.TxGain_dB - md.Sig.RxGain_dB;
        hopCnt = Math.Max(1, Path.Dist / (bt.HopDist + br.HopDist));
        md.HopCnt = (int)hopCnt;
        md.Sig.Delay_ms = pathLen / VofL;
        md.Ref.Elevation = bt.Ref.Elevation;
        md.AbsorptionLoss = 0.5 * (bt.AbsorptionLoss + br.AbsorptionLoss);
        md.Obscuration = 0.5 * (bt.Obscuration + br.Obscuration);
        md.DeviationTerm = 0.5 * (bt.DeviationTerm + br.DeviationTerm);
        md.Sig.Power_dBW = txPowerDbw - md.Sig.TotalLoss_dB;
        md.Sig.Field_dBuV = 107.2 + md.Sig.Power_dBW + 2 * ToDb(freq) - md.Sig.RxGain_dB;
        md.Sig.Snr_dB = md.Sig.Power_dBW - noise.Combined;
        var dec = CalcDeciles(freq, bt.Layer);
        if (br.Layer != bt.Layer)
        {
            var d2 = CalcDeciles(freq, br.Layer);
            dec.Lo = 0.5 * (dec.Lo + d2.Lo);
            dec.Hi = 0.5 * (dec.Hi + d2.Hi);
        }
        md.Sig.Power10 = Math.Min(25, adjSignal10 + hopCnt * dec.Lo);
        md.Sig.Power90 = Math.Min(25, adjSignal90 + hopCnt * dec.Hi);
        md.Sig.MufDay = Math.Min(bt.Sig.MufDay, br.Sig.MufDay);
        var r = AnalyzeReliability();
        r.ServiceProb = CalcServiceProb();
        r.Method = PredMethod.Long;
        r.ModeT = bt.Layer;
        r.ModeR = br.Layer;
        r.RxElevation = br.Ref.Elevation;
        return r;
    }

    double GetAbsPerKm(double f, double elev, double virtHeight, double distance, double absIndex)
    {
        if (distance <= 0 || virtHeight <= 70) return 1000;
        double ac = 677.2 * absIndex;
        double bc = Math.Pow(f + profiles[1].GyroFreq, 1.98);
        double r = ac / (bc + 10.2) / PathGeometry.CosOfIncidence(elev, 100);
        double hopCnt = distance / PathGeometry.HopDistance(elev, virtHeight);
        return r * hopCnt / (distance * EarthR);
    }

    const double GMIN = 3, DELOPT = 3 * RinD, YMIN = 0.1;

    double CalcMModeDistance(double ionoDist, double f)
    {
        var pf = new double[3];
        for (int i = 0; i < 3; i++) pf[i] = profiles[i].E.Fo / PathGeometry.CosOfIncidence(DELOPT, profiles[i].E.Hm);
        double fp1 = Math.Max(pf[0], pf[2]), fp2 = pf[1], fp3 = Math.Min(pf[0], pf[2]);
        if (fp1 >= fp2) return 0;
        if (f >= fp2 + 0.001) return 0;
        if (f <= fp1 - 0.001) return 0;
        double r = 0.5 * ionoDist * (fp2 - f) * (1 / (fp2 - fp1) + 1 / (fp2 - fp3));
        if (r <= Rad_1000Km) r = 0;
        if (ionoDist <= r + Rad_1000Km) r = 0;
        return r;
    }

    void ComputeLosses(ref ModeInfo m, IonoProfile prof, double f)
    {
        double nSqr, hEff, adx;
        if (m.Ref.VertFreq < prof.E.Fo)
        {
            nSqr = m.Ref.TrueHeight >= HTLOSS ? 10.2 : XNUZ * Math.Exp(-2 * (1 + 3 * (m.Ref.TrueHeight - 70) / 18) / HNU);
            hEff = Math.Min(100, m.Ref.TrueHeight);
            adx = adjCCIR252_A + adjCCIR252_B * Math.Log(Math.Max(m.Ref.VertFreq / prof.E.Fo, adjDELoss));
        }
        else { nSqr = 10.2; hEff = 100; adx = 0; }
        double ac = 677.2 * prof.AbsorptionIndex;
        double bc = Math.Pow(f + prof.GyroFreq, 1.98);
        m.AbsorptionLoss = ac / (bc + nSqr) / PathGeometry.CosOfIncidence(m.Ref.Elevation, hEff);
        m.DeviationTerm = m.Ref.DevLoss / (bc + nSqr) * (Math.Pow(m.Ref.VertFreq + prof.GyroFreq, 1.98) + nSqr) /
                          PathGeometry.CosOfIncidence(m.Ref.Elevation, m.Ref.VirtHeight) + adx;
        m.Obscuration = 0;
        m.GroundLoss = 0;
        for (int p = 0; p < ctrlPts.Length; p++) m.GroundLoss += GroundReflectionLoss(p, m.Ref.Elevation, f);
        m.GroundLoss /= ctrlPts.Length;
    }

    ModeInfo[] ListModes(Reflectrix rf)
    {
        var list = new List<ModeInfo>();
        void AllLosses(ref ModeInfo m)
        {
            ComputeLosses(ref m, rf.Prof, rf.FMhz);
            var mi = MufCalc.Info[(int)MufCalc.Layer];
            m.Sig.MufDay = CircuitMuf.CalcMufProb(rf.FMhz, mi.Muf, mi.Muf, mi.SigLo, mi.SigHi);
            m.AbsorptionLoss -= ToDb(m.Sig.MufDay) / PathGeometry.CosOfIncidence(m.Ref.Elevation, m.Ref.TrueHeight);
        }
        foreach (var src in rf.Refl)
            if (src.Ref.VirtHeight >= 70 && Math.Min(Rad_4000Km, Path.Dist) / src.HopDist >= 0.9 && src.Ref.Elevation >= Pm.MinAngle)
            {
                var m = new ModeInfo { Ref = src.Ref, HopCnt = src.HopCnt, HopDist = src.HopDist, Layer = src.Layer };
                AllLosses(ref m);
                list.Add(m);
            }
        if (list.Count == 0)
        {
            var mi = MufCalc.Info[(int)MufCalc.Layer];
            var m = new ModeInfo { Ref = mi.Ref, HopCnt = mi.HopCount, Layer = MufCalc.Layer };
            m.HopDist = Path.Dist / m.HopCnt;
            AllLosses(ref m);
            list.Add(m);
        }
        return list.ToArray();
    }

    int SelectOptimumAngle(ModeInfo[] ms, AntennaFarm ants)
    {
        double dend = Math.Min(Rad_4000Km, Path.Dist);
        int best = 0;
        double hops = dend / ms[0].HopDist;
        double bestFrac = Math.Abs(hops - Math.Round(hops));
        double bestGain = ants.GainDb(ms[0].Ref.Elevation) - hops * (ms[0].AbsorptionLoss + ms[0].DeviationTerm);
        double bestAngle = Math.Abs(ms[0].Ref.Elevation - DELOPT);
        for (int i = 1; i < ms.Length; i++)
        {
            hops = dend / ms[i].HopDist;
            double frac = Math.Abs(hops - Math.Round(hops));
            double gain = ants.GainDb(ms[i].Ref.Elevation) - hops * (ms[i].AbsorptionLoss + ms[i].DeviationTerm);
            double angle = Math.Abs(ms[i].Ref.Elevation - DELOPT);
            if (gain < bestGain - GMIN) continue;
            if (gain <= bestGain + GMIN)
            {
                if (frac > bestFrac + YMIN) continue;
                if (frac >= bestFrac - YMIN && angle > bestAngle) continue;
            }
            best = i; bestFrac = frac; bestGain = gain; bestAngle = angle;
        }
        return best;
    }
}
