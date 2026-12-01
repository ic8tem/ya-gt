// Port di DVOACAP (VE3NEA, MIT): MufCalc.pas e Reflx.pas.
namespace YaGt.Core.Prop;

using static V;

public class CircuitMuf
{
    IonoProfile profile;
    double hopDist, sinISqr;
    public PathGeometry Path;
    public FourierMaps Map;
    public double MinAngle;
    public readonly MufInfo[] Info = new MufInfo[3];
    public double Fot, Muf, Hpf, Angle;
    public IonoLayer Layer;

    const double FQDEL = 0.1;

    public static IonoProfile SelectProfile(IonoProfile[] p)
    {
        switch (p.Length)
        {
            case 1: return p[0];
            case 2: return p[0].E.Fo <= p[1].E.Fo ? p[0] : p[1];
            case 3:
                if (Math.Abs(p[0].F2.Fo - p[2].F2.Fo) > 0.01) return p[0].F2.Fo <= p[2].F2.Fo ? p[0] : p[2];
                return p[0].E.Fo <= p[2].E.Fo ? p[0] : p[2];
        }
        return null;
    }

    /// <summary>Probabilità che la MUF superi la frequenza.</summary>
    public static double CalcMufProb(double freq, double modeMuf, double median, double sigLo, double sigHi)
    {
        double z = freq - modeMuf;
        if (median <= 0) return z <= 0 ? 1 : 0;
        double sig = z <= 0 ? sigLo : sigHi;
        z /= Math.Max(0.001, modeMuf * sig / median);
        return 1 - CumulativeNormal(z);
    }

    public void ComputeCircuitMuf(IonoProfile[] profiles)
    {
        profile = SelectProfile(profiles);
        profile.ComputeElDensityProfile();
        Info[0] = ComputeMufE();
        Info[2] = ComputeMufF2();
        Info[1] = profile.F1.Fo == 0 ? Info[0] : ComputeMufF1();
        Fot = Max3(Info[0].Fot, Info[1].Fot, Info[2].Fot);
        Muf = Max3(Info[0].Muf, Info[1].Muf, Info[2].Muf);
        Hpf = Max3(Info[0].Hpf, Info[1].Hpf, Info[2].Hpf);
        if (Info[0].Muf >= Muf) { Angle = Info[0].Ref.Elevation; Layer = IonoLayer.E; }
        else if (Info[1].Muf >= Muf) { Angle = Info[1].Ref.Elevation; Layer = IonoLayer.F1; }
        else { Angle = Info[2].Ref.Elevation; Layer = IonoLayer.F2; }
    }

    MufInfo ComputeMufE()
    {
        var r = new MufInfo();
        r.Ref.VertFreq = profile.E.Fo / Math.Sqrt(1 + 0.5 * IonoProfile.YmE / IonoProfile.HmE);
        FirstEstimate(ref r);
        r.SigLo = Math.Max(0.01, 0.1 * r.Muf);
        r.SigHi = r.SigLo;
        r.Fot = r.Muf - NORM_DECILE * r.SigLo;
        r.Hpf = r.Muf + NORM_DECILE * r.SigHi;
        r.Ref.DevLoss = 0;
        return r;
    }

    MufInfo ComputeMufF2()
    {
        const double BEX = 9.5;
        var r = new MufInfo();
        double xtF2 = 1 / Math.Sqrt(1 + 0.5 * profile.F2.Ym / profile.F2.Hm);
        r.Ref.VertFreq = profile.F2.Fo * xtF2;
        if (Path.Dist < Rad_2000Km)
        {
            double beta = 1 + (1 / xtF2 - 1) * Math.Exp(-BEX * Path.Dist / Rad_2000Km);
            r.Ref.VertFreq *= beta;
        }
        FirstEstimate(ref r);
        RefineEstimate(ref r, profile.F2.Fo);
        r.SigLo = Math.Max(0.01, Map.ComputeF2Deviation(r.Muf, profile.Lat, profile.LocalTimeF2, false));
        r.SigHi = Math.Max(0.01, Map.ComputeF2Deviation(r.Muf, profile.Lat, profile.LocalTimeF2, true));
        r.Fot = r.Muf - NORM_DECILE * r.SigLo;
        r.Hpf = r.Muf + NORM_DECILE * r.SigHi;
        r.Ref.DevLoss = 0;
        return r;
    }

    MufInfo ComputeMufF1()
    {
        var r = new MufInfo();
        r.Ref.VertFreq = profile.F1.Fo / Math.Sqrt(1 + 0.5 * profile.F1.Ym / profile.F1.Hm);
        FirstEstimate(ref r);
        RefineEstimate(ref r, profile.F1.Fo);
        r.SigLo = Math.Max(0.01, 0.1 * r.Muf);
        r.SigHi = r.SigLo;
        r.Fot = r.Muf - NORM_DECILE * r.SigLo;
        r.Hpf = r.Muf + NORM_DECILE * r.SigHi;
        r.Ref.DevLoss = 0;
        return r;
    }

    void FirstEstimate(ref MufInfo r)
    {
        r.Ref.TrueHeight = profile.GetTrueHeight(r.Ref.VertFreq);
        r.Ref.VirtHeight = profile.GetVirtualHeightGauss(r.Ref.VertFreq);
        r.HopCount = Path.HopCount(MinAngle, r.Ref.VirtHeight);
        hopDist = Path.Dist / r.HopCount;
        r.Ref.Elevation = PathGeometry.CalcElevationAngle(hopDist, r.Ref.VirtHeight);
        sinISqr = Sqr(PathGeometry.SinOfIncidence(r.Ref.Elevation, r.Ref.TrueHeight));
        r.Muf = r.Ref.VertFreq / Math.Sqrt(1 - sinISqr);
    }

    void RefineEstimate(ref MufInfo r, double layerFo)
    {
        double origHeight = r.Ref.VirtHeight;
        double corr0 = IonoProfile.CorrToMartynsTheorem(r.Ref);
        for (int i = 1; i <= 4; i++)
        {
            double prevMuf = r.Muf;
            double corr = corr0 * Sqr(prevMuf / layerFo) * sinISqr;
            r.Ref.VirtHeight = origHeight + corr;
            r.Ref.Elevation = PathGeometry.CalcElevationAngle(hopDist, r.Ref.VirtHeight);
            sinISqr = Sqr(PathGeometry.SinOfIncidence(r.Ref.Elevation, r.Ref.TrueHeight));
            r.Muf = r.Ref.VertFreq / Math.Sqrt(1 - sinISqr);
            if (Math.Abs(r.Muf - prevMuf) <= FQDEL) break;
        }
    }
}

/// <summary>Reflettrice: tutti i modi di propagazione per una frequenza.</summary>
public class Reflectrix
{
    const int MAX_MODES = 6;
    int fKhz, htIdx, lowH, highH, angIdx, modeCnt;
    IonoLayer lr;
    double[] penAngles;
    bool done;

    public double FMhz;
    public IonoProfile Prof;
    public double MinAngle;
    public ModeInfo[] Refl, Modes;
    public double SkipDistance, MaxDistance;

    public Reflectrix(double minAngle, double freq, IonoProfile prof)
    {
        MinAngle = minAngle;
        ComputeReflectrix(freq, prof);
    }

    public void ComputeReflectrix(double mhz, IonoProfile prof)
    {
        FMhz = mhz;
        fKhz = (int)(mhz * 1000);
        Prof = prof;
        penAngles = Prof.ComputePenetrationAngles(mhz);
        SkipDistance = int.MaxValue;
        MaxDistance = 0;
        Refl = new ModeInfo[45];
        modeCnt = 0; highH = 0; angIdx = 0; done = false;
        FindModesForLayer(IonoLayer.E);
        if (!done && Prof.F1.Fo > 0) FindModesForLayer(IonoLayer.F1);
        if (!done) FindModesForLayer(IonoLayer.F2);
        Array.Resize(ref Refl, modeCnt);
    }

    void FindModesForLayer(IonoLayer l)
    {
        SetLayer(l);
        double pen = penAngles[(int)lr];
        if (pen <= 0) { done = false; return; }
        if (pen > MAX_ELEV_ANGLE) { done = true; return; }
        while (true)
        {
            angIdx++;
            if (angIdx > Prof.AngleCountHigh) { done = true; return; }
            if (Angles[angIdx] >= pen) { AddReflCusp(); return; }
            while (true)
            {
                if (Prof.ObliqueFreq[angIdx, lowH] >= fKhz) { AddReflExact(); break; }
                else if (htIdx >= highH) break;
                else if (fKhz == Prof.ObliqueFreq[angIdx, htIdx]) { AddReflExact(); break; }
                else if (fKhz > Prof.ObliqueFreq[angIdx, htIdx] && fKhz <= Prof.ObliqueFreq[angIdx, htIdx + 1]) { AddReflInterp(); break; }
                else htIdx++;
            }
            if (done) return;
        }
    }

    void SetLayer(IonoLayer l)
    {
        lowH = highH + 1;
        highH = l == IonoLayer.E ? 10 : l == IonoLayer.F1 ? 20 : 30;
        htIdx = lowH;
        lr = l;
    }

    void AddReflExact()
    {
        Refl[modeCnt].Ref.Elevation = Angles[angIdx];
        Refl[modeCnt].Layer = lr;
        Prof.PopulateModeInfo(ref Refl[modeCnt], htIdx);
        AddRefl();
    }

    void AddReflInterp()
    {
        Refl[modeCnt].Ref.Elevation = Angles[angIdx];
        Refl[modeCnt].Layer = lr;
        double r = Prof.ObliqueFreq[angIdx, htIdx + 1] - Prof.ObliqueFreq[angIdx, htIdx];
        r = (fKhz - Prof.ObliqueFreq[angIdx, htIdx]) / Math.Max(1, r);
        Prof.PopulateModeInfo(ref Refl[modeCnt], htIdx, r);
        AddRefl();
    }

    void AddReflCusp()
    {
        angIdx--;
        double pen = penAngles[(int)lr];
        Refl[modeCnt].Ref.Elevation = pen;
        Refl[modeCnt].Layer = lr;
        Prof.PopulateModeInfo(ref Refl[modeCnt], highH);
        AddRefl();
        done = done || lr == IonoLayer.F2 || pen >= MAX_NON_POLE_LAT;
        if (done) return;
        Refl[modeCnt].Ref.Elevation = Refl[modeCnt - 1].Ref.Elevation + 0.001 * RinD;
        Refl[modeCnt].Layer = Prof.F1.Fo > 0 ? lr + 1 : IonoLayer.F2;
        Prof.PopulateModeInfo(ref Refl[modeCnt], highH + 1);
        AddRefl();
    }

    void AddRefl()
    {
        ref ModeInfo m = ref Refl[modeCnt];
        double xfsq = Sqr(FMhz / Prof.F2.Fo);
        double xmut = 1 - Sqr(m.Ref.VertFreq / FMhz);
        m.Ref.VirtHeight += xfsq * xmut * IonoProfile.CorrToMartynsTheorem(m.Ref);
        m.HopDist = PathGeometry.HopDistance(m.Ref.Elevation, m.Ref.VirtHeight);
        if (m.HopDist < SkipDistance) SkipDistance = m.HopDist;
        if (m.HopDist >= MaxDistance && m.Ref.Elevation >= MinAngle) MaxDistance = m.HopDist;
        modeCnt++;
        done = modeCnt > Refl.Length - 1;
    }

    public void FindModes(double hopDist, int hopCnt)
    {
        Modes = new ModeInfo[0];
        modeCnt = 0;
        if (hopDist >= MaxDistance) return;
        Modes = new ModeInfo[MAX_MODES];
        const double eps = 0.001 / EarthR;
        int high = Refl.Length - 1;
        int r = -1;
        do
        {
            r++;
            if (r >= high) break;
            if (Refl[r].HopDist < Refl[r + 1].HopDist)
            {
                if (hopDist < Refl[r].HopDist) continue;
                else if (hopDist == Refl[r].HopDist) AddModeExact(r, hopDist, hopCnt);
                else if (hopDist > Refl[r + 1].HopDist) continue;
                else if (hopDist == Refl[r + 1].HopDist) { r++; AddModeExact(r, hopDist, hopCnt); }
                else if (Math.Abs(Refl[r + 1].HopDist - Refl[r].HopDist) <= eps) AddModeExact(r, hopDist, hopCnt);
                else AddModeInterp(r, hopDist, hopCnt);
            }
            else if (Refl[r].HopDist > Refl[r + 1].HopDist)
            {
                if (Refl[r].HopDist < hopDist) continue;
                else if (Refl[r].HopDist == hopDist) AddModeExact(r, hopDist, hopCnt);
                else if (hopDist < Refl[r + 1].HopDist) continue;
                else if (hopDist == Refl[r + 1].HopDist) { r++; AddModeExact(r, hopDist, hopCnt); }
                else if (Math.Abs(Refl[r + 1].HopDist - Refl[r].HopDist) <= eps) AddModeExact(r, hopDist, hopCnt);
                else AddModeInterp(r, hopDist, hopCnt);
            }
            else
            {
                // perhaps a bug in voacap: should be the other way around
                if (Math.Abs(hopDist - Refl[r].HopDist) <= eps) continue;
                else AddModeExact(r, hopDist, hopCnt);
            }
        } while (modeCnt != Modes.Length);
        Array.Resize(ref Modes, modeCnt);
    }

    void AddModeExact(int idx, double hopDist, int hopCnt)
    {
        Modes[modeCnt] = Refl[idx];
        if (Modes[modeCnt].Ref.Elevation >= MinAngle)
        {
            Modes[modeCnt].HopDist = hopDist;
            Modes[modeCnt].HopCnt = hopCnt;
            modeCnt++;
        }
    }

    void AddModeInterp(int idx, double hopDist, int hopCnt)
    {
        ref ModeInfo m = ref Modes[modeCnt];
        m = new ModeInfo();
        m.Layer = Refl[idx].Layer;
        m.HopDist = hopDist;
        m.HopCnt = hopCnt;
        double r = (hopDist - Refl[idx].HopDist) / (Refl[idx + 1].HopDist - Refl[idx].HopDist);
        m.Ref.TrueHeight = Refl[idx].Ref.TrueHeight * (1 - r) + Refl[idx + 1].Ref.TrueHeight * r;
        m.Ref.VirtHeight = Refl[idx].Ref.VirtHeight * (1 - r) + Refl[idx + 1].Ref.VirtHeight * r;
        m.Ref.DevLoss = Refl[idx].Ref.DevLoss * (1 - r) + Refl[idx + 1].Ref.DevLoss * r;
        m.Ref.Elevation = PathGeometry.CalcElevationAngle(hopDist, m.Ref.VirtHeight);
        m.Ref.VertFreq = FMhz * PathGeometry.CosOfIncidence(m.Ref.Elevation, m.Ref.TrueHeight);
        if (m.Ref.Elevation >= MinAngle) modeCnt++;
    }

    public void AddOverTheMufAndVertModes(double hopDist, int hopCnt, CircuitMuf muf)
    {
        const double EPS = 0.4001;
        var layers = new bool[3];
        foreach (var md in Modes) layers[(int)md.Layer] = true;

        if (muf.Info[(int)muf.Layer].Ref.Elevation > JUST_BELOW_MAX_ELEV) { AddVerticalMode(hopDist, hopCnt); return; }

        ModeInfo mode = new ModeInfo();
        for (int l = 0; l < 3; l++)
        {
            if (modeCnt >= MAX_MODES - 1) break;
            if (layers[l]) continue;
            if (l == 1 && Prof.F1.Fo <= 0) continue;
            if (FMhz + EPS >= muf.Info[l].Muf && hopCnt == muf.Info[l].HopCount)
            {
                mode.Ref = muf.Info[l].Ref;
                mode.Layer = (IonoLayer)l;
                mode.HopDist = hopDist;
                mode.HopCnt = hopCnt;
                AddMode(mode);
                layers[l] = true;
            }
        }

        if (muf.Info[(int)muf.Layer].HopCount == hopCnt)
        {
            if (Modes.Length == 0) AddVerticalMode(hopDist, hopCnt);
            return;
        }

        for (int l = 0; l < 3; l++)
        {
            if (modeCnt >= MAX_MODES - 1) break;
            if (layers[l]) continue;
            if (l == 1 && Prof.F1.Fo <= 0) continue;
            if (hopCnt < muf.Info[l].HopCount) continue;
            var mi = muf.Info[l];
            mode.Ref.TrueHeight = mi.Ref.TrueHeight;
            mode.Ref.VertFreq = mi.Ref.VertFreq;
            mode.Ref.DevLoss = mi.Ref.DevLoss;
            mode.Layer = (IonoLayer)l;
            mode.HopDist = hopDist;
            mode.HopCnt = hopCnt;
            mode.Ref.VirtHeight = IonoProfile.InterpolateTable(mode.Ref.VertFreq, Prof.IgramVertFreq, Prof.IgramVirtHeight);
            mode.Ref.Elevation = PathGeometry.CalcElevationAngle(hopDist, mode.Ref.VirtHeight);
            double modeMuf = mi.Ref.VertFreq / PathGeometry.CosOfIncidence(mode.Ref.Elevation, mode.Ref.TrueHeight);
            mode.Ref.VirtHeight += Sqr(modeMuf / Prof.Layer((IonoLayer)l).Fo) *
                Sqr(PathGeometry.SinOfIncidence(mode.Ref.Elevation, mode.Ref.TrueHeight)) *
                IonoProfile.CorrToMartynsTheorem(mode.Ref);
            mode.Ref.Elevation = PathGeometry.CalcElevationAngle(hopDist, mode.Ref.VirtHeight);
            modeMuf = mi.Ref.VertFreq / PathGeometry.CosOfIncidence(mode.Ref.Elevation, mode.Ref.TrueHeight);
            if (modeMuf > FMhz + EPS) continue;
            AddMode(mode);
            layers[l] = true;
        }
        Array.Resize(ref Modes, modeCnt);
    }

    void AddVerticalMode(double hopDist, int hopCnt)
    {
        var mode = new ModeInfo();
        double freq = FMhz - 0.001, r;
        int idx = IonoProfile.GetIndexOf(freq, Prof.IgramVertFreq);
        var f = Prof.IgramVertFreq;
        if (freq == f[idx]) r = 0;
        else if (idx == f.Length - 1) return;
        else r = (freq - f[idx]) / (f[idx + 1] - f[idx]);
        Prof.PopulateModeInfo(ref mode, idx, r);
        mode.Ref.Elevation = Math.PI / 2;
        mode.HopDist = hopDist;
        mode.HopCnt = hopCnt;
        mode.Layer = IonoLayer.F2; // nell'originale resta indefinito se nessuno strato è più alto
        for (int l = 0; l < 3; l++)
            if (mode.Ref.TrueHeight < Prof.Layer((IonoLayer)l).Hm) { mode.Layer = (IonoLayer)l; break; }
        AddMode(mode);
    }

    void AddMode(ModeInfo m)
    {
        modeCnt++;
        Array.Resize(ref Modes, modeCnt);
        Modes[modeCnt - 1] = m;
    }
}
