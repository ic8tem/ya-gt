// Port di DVOACAP (VE3NEA, MIT): NoiseMdl.pas (rumore atmosferico, galattico e artificiale, ITS-78).
namespace YaGt.Core.Prop;

using static V;

public class NoiseModel
{
    double lat, eastLon, dT, nsMHz1, nsMHz2;
    int t1, t2;
    public FourierMaps Map;
    public double ManMadeNoiseAt3MHz = 145;
    public Distribution AtmosphericNoise, GalacticNoise, ManMadeNoise, CombinedNoise;
    public double Combined => CombinedNoise.Value.Mdn;

    public void ComputeNoiseAt1Mhz(GeoPoint loc, double localTime)
    {
        localTime *= 24;
        eastLon = loc.Lon >= 0 ? loc.Lon : TWO_PI + loc.Lon;
        lat = loc.Lat;
        t1 = localTime < 22 ? (int)(localTime / 4) : 5;
        dT = (localTime - (4 * t1 + 2)) * 0.25;
        t2 = dT < 0 ? t1 - 1 : dT > 0 ? t1 + 1 : t1;
        if (t2 < 0) t2 = 5; else if (t2 > 5) t2 = 0;
        nsMHz1 = Map.ComputeFixedMap((FixedMapKind)t1, lat, eastLon);
        nsMHz2 = Map.ComputeFixedMap((FixedMapKind)t2, lat, eastLon);
    }

    Distribution NoiseAtFreq(int idx, double freq, double noise1MHz)
    {
        if (lat < 0) idx += 6;
        Distribution r;
        double pz = Map.ComputeFam(idx, 0, -0.75), px = Map.ComputeFam(idx, 1, -0.75);
        r.Value.Mdn = noise1MHz * (2 - pz) - px;
        double x = (8 * Math.Pow(2, Math.Log10(freq)) - 11) / 4;
        pz = Map.ComputeFam(idx, 0, x);
        px = Map.ComputeFam(idx, 1, x);
        r.Value.Mdn = r.Value.Mdn * pz + px;
        x = Math.Log10(Math.Min(20, freq));
        r.Value.Hi = Map.ComputeDud(0, idx, x);
        r.Value.Lo = Map.ComputeDud(1, idx, x);
        r.Error.Hi = Map.ComputeDud(2, idx, x);
        r.Error.Lo = Map.ComputeDud(3, idx, x);
        r.Error.Mdn = Map.ComputeDud(4, idx, Math.Min(1, x));
        return r;
    }

    static Distribution Interp(Distribution a, Distribution b, double r)
    {
        Distribution d;
        d.Value.Mdn = a.Value.Mdn * (1 - r) + b.Value.Mdn * r;
        d.Value.Lo = a.Value.Lo * (1 - r) + b.Value.Lo * r;
        d.Value.Hi = a.Value.Hi * (1 - r) + b.Value.Hi * r;
        d.Error.Mdn = a.Error.Mdn * (1 - r) + b.Error.Mdn * r;
        d.Error.Lo = a.Error.Lo * (1 - r) + b.Error.Lo * r;
        d.Error.Hi = a.Error.Hi * (1 - r) + b.Error.Hi * r;
        return d;
    }

    struct AV { public double AU, VU, AL, VL; }

    static AV CalcAV(Distribution d)
    {
        const double DFAC = 7.87384, BFAC = 30.99872;
        AV r;
        r.AU = Math.Exp(Sqr(d.Value.Hi / DFAC) + d.Value.Mdn * NPinDB);
        r.VU = Sqr(r.AU) * (Math.Exp(Sqr(d.Value.Hi) / BFAC) - 1);
        r.AL = Math.Exp(Sqr(d.Value.Lo / DFAC) + d.Value.Mdn * NPinDB);
        r.VL = Sqr(r.AL) * (Math.Exp(Sqr(d.Value.Lo) / BFAC) - 1);
        return r;
    }

    public void ComputeDistribution(double freq, double foF2)
    {
        const double CFAC = 5.56765;
        var d1 = NoiseAtFreq(t1, freq, nsMHz1);
        var d2 = NoiseAtFreq(t2, freq, nsMHz2);
        AtmosphericNoise = Interp(d1, d2, Math.Abs(dT));
        var avAtm = CalcAV(AtmosphericNoise);

        GalacticNoise = new Distribution();
        GalacticNoise.Value.Lo = 2; GalacticNoise.Value.Hi = 2;
        GalacticNoise.Error.Mdn = 0.5; GalacticNoise.Error.Lo = 0.2; GalacticNoise.Error.Hi = 0.2;
        AV avGal = new AV();
        if (freq > foF2)
        {
            GalacticNoise.Value.Mdn = 52 - 23 * Math.Log10(freq);
            avGal = CalcAV(GalacticNoise);
        }
        else GalacticNoise.Value.Mdn = 0;

        ManMadeNoise = new Distribution();
        ManMadeNoise.Value.Lo = 6; ManMadeNoise.Value.Hi = 9.7;
        ManMadeNoise.Error.Mdn = 5.4; ManMadeNoise.Error.Lo = 1.5; ManMadeNoise.Error.Hi = 1.5;
        ManMadeNoise.Value.Mdn = 204 - ManMadeNoiseAt3MHz + 13.22 - 27.7 * Math.Log10(freq);
        var avMan = CalcAV(ManMadeNoise);

        AV sum;
        sum.AU = avAtm.AU + avGal.AU + avMan.AU;
        sum.VU = avAtm.VU + avGal.VU + avMan.VU;
        sum.AL = avAtm.AL + avGal.AL + avMan.AL;
        sum.VL = avAtm.VL + avGal.VL + avMan.VL;

        AtmosphericNoise.Value.Mdn -= 204;
        GalacticNoise.Value.Mdn -= 204;
        ManMadeNoise.Value.Mdn -= 204;

        CombinedNoise.Value.Mdn = ToDb(FromDb(AtmosphericNoise.Value.Mdn) + FromDb(GalacticNoise.Value.Mdn) + FromDb(ManMadeNoise.Value.Mdn));
        double sigHi = Math.Log(1 + sum.VU / Sqr(sum.AU));
        double sigLo = Math.Log(1 + sum.VL / Sqr(sum.AL));
        if (AtmosphericNoise.Value.Hi > 12 || AtmosphericNoise.Value.Lo > 12)
        {
            double sig = 2 * (Math.Log(sum.AU) - (CombinedNoise.Value.Mdn + 204) * NPinDB);
            if (sig > 0) sigHi = Math.Min(sig, sigHi);
            sig = 2 * (Math.Log(sum.AL) - (CombinedNoise.Value.Mdn + 204) * NPinDB);
            if (sig > 0) sigLo = Math.Min(sig, sigLo);
        }
        CombinedNoise.Value.Mdn = DBinNP * (Math.Log(sum.AU) - sigHi / 2) - 204;
        CombinedNoise.Value.Hi = CFAC * Math.Sqrt(sigHi);
        CombinedNoise.Value.Lo = CFAC * Math.Sqrt(sigLo);

        double qpAtm = FromDb(AtmosphericNoise.Value.Mdn - CombinedNoise.Value.Mdn);
        double qpGal = freq > foF2 ? FromDb(GalacticNoise.Value.Mdn - CombinedNoise.Value.Mdn) : 0;
        double qpMan = FromDb(ManMadeNoise.Value.Mdn - CombinedNoise.Value.Mdn);
        CombinedNoise.Error.Mdn = Math.Sqrt(Sqr(qpAtm * AtmosphericNoise.Error.Mdn) + Sqr(qpGal * GalacticNoise.Error.Mdn) + Sqr(qpMan * ManMadeNoise.Error.Mdn));

        double pv;
        var a = AtmosphericNoise;
        pv = qpAtm * FromDb(a.Value.Hi - CombinedNoise.Value.Hi);
        CombinedNoise.Error.Hi = Sqr(pv * a.Error.Hi) + Sqr((pv - qpAtm) * a.Error.Mdn);
        pv = qpAtm * FromDb(a.Value.Lo - CombinedNoise.Value.Lo);
        CombinedNoise.Error.Lo = Sqr(pv * a.Error.Lo) + Sqr((pv - qpAtm) * a.Error.Mdn);

        var g = GalacticNoise;
        pv = qpGal * FromDb(g.Value.Hi - CombinedNoise.Value.Hi);
        CombinedNoise.Error.Hi += Sqr(pv * g.Error.Hi) + Sqr((pv - qpGal) * g.Error.Mdn);
        pv = qpGal * FromDb(g.Value.Lo - CombinedNoise.Value.Lo);
        CombinedNoise.Error.Lo += Sqr(pv * g.Error.Lo) + Sqr((pv - qpGal) * g.Error.Mdn);

        var m = ManMadeNoise;
        pv = qpMan * FromDb(m.Value.Hi - CombinedNoise.Value.Hi);
        CombinedNoise.Error.Hi = Math.Sqrt(CombinedNoise.Error.Hi + Sqr(pv * m.Error.Hi) + Sqr((pv - qpMan) * m.Error.Mdn));
        pv = qpMan * FromDb(m.Value.Lo - CombinedNoise.Value.Lo);
        CombinedNoise.Error.Lo = Math.Sqrt(CombinedNoise.Error.Lo + Sqr(pv * m.Error.Lo) + Sqr((pv - qpMan) * m.Error.Mdn));
    }
}
