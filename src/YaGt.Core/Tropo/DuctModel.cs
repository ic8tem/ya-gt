// Ripreso da LIVETROPOVHF (IC8TEM, GPLv3) per gli strati tropo di YA-GT: idea di IC8FAX.
using System;

namespace YaGt.Core.Tropo;

/// <summary>
/// 1.7.0 — Probabilità di condotto nei primi 500 m dai dati GFS di un punto (manuale delle previsioni, § 9 sexies).
/// Insieme di alberi di decisione (gradient boosting) addestrato sui radiosondaggi IGRA del Mediterraneo contro GFS
/// d'archivio di Open-Meteo, un anno intero. Gli alberi sono in DuctModel.g.cs, generato da tools/rete/studio.py:
/// le variabili qui sotto sono calcolate esattamente come nell'addestramento (stesse formule, stesse quote).
/// Tre modelli: condotto qualsiasi, condotto al suolo (base sotto 50 m), condotto sopraelevato (base da 50 m in su).
/// </summary>
internal static partial class DuctModel
{
    static readonly int[] Lev = { 1000, 975, 950, 925, 850 };
    static readonly (double a, double b)[] Bands = { (0, 100), (100, 300), (300, 500) };

    // formule dell'addestramento (non quelle di P.453 del resto del programma: piccole differenze cambierebbero le soglie)
    static double Es(double t) => 6.112 * Math.Exp(17.62 * t / (243.12 + t));
    static double N(double p, double t, double rh) { double tk = t + 273.15; return 77.6 / tk * (p + 4810 * rh / 100 * Es(t) / tk); }

    /// <summary>
    /// Le 11 variabili del modello: gradienti di N in 0–100, 100–300, 300–500 m; T e UR a 2 m; vento a 10 m;
    /// T2 − temperatura della superficie; T e UR del primo livello fra 975, 950 e 925 hPa sopra il suolo meno quelle a 2 m;
    /// quota di quel livello; notte (00 UTC nell'addestramento).
    /// tLev e rhLev sono indicizzati come Refractivity.PLevels; tSurf e wind10 possono essere NaN.
    /// </summary>
    public static double[] Inputs(double ps, double t2, double rh2, int[] pLevels, double[] tLev, double[] rhLev,
                                    double tSurf, double wind10, DateTime utc)
    {
        if (double.IsNaN(ps) || double.IsNaN(t2) || double.IsNaN(rh2)) return null;
        var z = new System.Collections.Generic.List<double> { 2.0 };
        var n = new System.Collections.Generic.List<double> { N(ps, t2, rh2) };
        double[] lo = null;   // T, UR, quota del primo livello fra 975, 950 e 925 hPa
        double[] l975 = null, l950 = null, l925 = null;
        foreach (int l in Lev)
        {
            int k = Array.IndexOf(pLevels, l);
            if (k < 0 || k >= tLev.Length) continue;
            double tt = tLev[k], rr = rhLev[k];
            if (l > ps - 1 || double.IsNaN(tt) || double.IsNaN(rr)) continue;
            double h = 287.05 * ((t2 + tt) / 2 + 273.15) / 9.80665 * Math.Log(ps / l);
            if (h <= 2) continue;
            z.Add(h); n.Add(N(l, tt, rr));
            var v = new[] { tt, rr, h };
            if (l == 975) l975 = v; else if (l == 950) l950 = v; else if (l == 925) l925 = v;
        }
        lo = l975 ?? l950 ?? l925;
        // ordinamento per quota (come pts.sort() nell'addestramento)
        var idx = new int[z.Count];
        for (int i = 0; i < idx.Length; i++) idx[i] = i;
        Array.Sort(idx, (a, b) => z[a] != z[b] ? z[a].CompareTo(z[b]) : n[a].CompareTo(n[b]));
        var zs = new double[idx.Length]; var ns = new double[idx.Length];
        for (int i = 0; i < idx.Length; i++) { zs[i] = z[idx[i]]; ns[i] = n[idx[i]]; }
        var x = new double[Features];
        for (int bi = 0; bi < 3; bi++)
        {
            double a = Bands[bi].a, b = Bands[bi].b;
            int ilo = -1, ihi = -1, cnt = 0;
            for (int i = 0; i < zs.Length; i++)
            {
                if (zs[i] < a - 1 || zs[i] > b + 150) continue;
                cnt++;
                if (ilo < 0 || Math.Abs(zs[i] - Math.Max(a, 2)) < Math.Abs(zs[ilo] - Math.Max(a, 2))) ilo = i;
                if (ihi < 0 || Math.Abs(zs[i] - b) < Math.Abs(zs[ihi] - b)) ihi = i;
            }
            x[bi] = cnt >= 2 && zs[ihi] > zs[ilo] + 20 ? (ns[ihi] - ns[ilo]) / (zs[ihi] - zs[ilo]) * 1000 : 0.0;
        }
        x[3] = t2; x[4] = rh2;
        x[5] = double.IsNaN(wind10) ? 0 : wind10;
        x[6] = double.IsNaN(tSurf) ? 0 : t2 - tSurf;
        x[7] = lo != null ? lo[0] - t2 : 0;
        x[8] = lo != null ? lo[1] - rh2 : 0;
        x[9] = lo != null ? lo[2] : 0;
        int hh = utc.Hour;
        x[10] = hh >= 18 || hh < 6 ? 1 : 0;   // nell'addestramento solo 00 e 12 UTC: notte e giorno
        return x;
    }

    /// <summary>Somma degli alberi (spazio logit) e logistica.</summary>
    static double Eval(double b0, int[] off, sbyte[] f, double[] t, short[] l, short[] r, double[] v, byte[] m, double[] x)
    {
        double s = b0;
        for (int k = 0; k < off.Length; k++)
        {
            int o = off[k], i = 0;
            while (f[o + i] >= 0)
            {
                double xv = x[f[o + i]];
                i = double.IsNaN(xv) ? (m[o + i] != 0 ? l[o + i] : r[o + i]) : xv <= t[o + i] ? l[o + i] : r[o + i];
            }
            s += v[o + i];
        }
        return 1 / (1 + Math.Exp(-s));
    }
}
