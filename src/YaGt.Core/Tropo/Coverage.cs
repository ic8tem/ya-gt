// Ripreso da LIVETROPOVHF (IC8TEM, GPLv3) per gli strati tropo di YA-GT: idea di IC8FAX.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace YaGt.Core.Tropo;

/// <summary>
/// 1.8.0 — Copertura: livello di ricezione previsto attorno alla propria stazione, su una raggiera di direzioni.
/// Per ogni direzione si legge il profilo del terreno (Copernicus 30 m, TINITALY 10 m vicino alla stazione in Italia) e,
/// a passi regolari, si calcola ITU-R P.452-18 completa (diffrazione sul profilo reale, troposcatter, condotti e strati
/// sopraelevati, frazione di mare) con ΔN e N0 della previsione propria lungo la direzione, alla stessa percentuale di tempo
/// usata come calibrazione nel calcolo della tratta. Il livello è all'ingresso del ricevitore del corrispondente.
/// </summary>
public sealed class CoverageInput
{
    public LatLon Tx;
    public double TxAglM = 10, PowerW = 100, TxGainDbi = 13, TxCableDb = 1.5;
    public double RxAglM = 10, RxGainDbi = 12, RxCableDb = 1;
    /// <summary>1.8.1: guadagno della catena di ricezione del corrispondente dall'antenna all'ingresso della radio
    /// (perdite prima del preampli, preampli, cavo di discesa); NaN = solo «− RxCableDb» come prima.</summary>
    public double RxChainDb = double.NaN;
    public double RxTotalDb => RxGainDbi + (double.IsNaN(RxChainDb) ? -RxCableDb : RxChainDb);
    public double FreqMHz = 144.3, RadiusKm = 500;
    public DateTime Utc;
    public bool UseForecast = true;     // ΔN e N0 dalla previsione (condotti previsti); spento = valori medi
    public int Azimuths = 180;          // (non più usato dalla 1.8.1: vedi AzStepDeg)
    /// <summary>1.8.1: larghezza degli spicchi in gradi: 5, 2 o 1; 0 = automatica (5° dove il livello cambia poco fra direzioni vicine,
    /// 2° o 1° dove cambia molto: ombre delle montagne, coste, bordi dei condotti).</summary>
    public int AzStepDeg = 0;
    /// <summary>1.8.1: dove la previsione vede condotti o strati lungo una direzione, il livello si corregge con il calcolo
    /// da punto a punto della linguetta «Propria» (strati, intrappolamento per banda, antenne dentro o fuori) in alcuni punti di controllo.</summary>
    public bool FullDucts = true;
    /// <summary>Solo per le prove: calcolo completo anche nelle direzioni senza condotti né strati.</summary>
    public bool ForceFull;
    public int FullBudget = 2500;       // calcoli completi al massimo (circa 0,2 s l'uno su un PC normale)
    public double KFactor = 4.0 / 3.0;  // raggio terrestre equivalente per l'angolo d'orizzonte
}

public sealed class CoverageResult
{
    public LatLon Tx;
    public double RadiusKm, FreqMHz, StepKm, EirpDbm;
    public DateTime Utc;
    public double[] Az;                 // gradi, in ordine crescente (dalla 1.8.1 anche a passo non uniforme)
    public double[] AzLo, AzHi;         // 1.8.1: bordi dello spicchio di ogni direzione (gradi, AzLo può essere < 0)
    public int N5, N2, N1;              // 1.8.1: direzioni calcolate a 5°, 2° e 1°
    public int FullDirs, FullCalcs;     // 1.8.1: direzioni e punti corretti con il calcolo completo della «Propria»
    public double FullStepKm, FullMaxGainDb;
    public bool[] Ducted;               // 1.8.1: direzione con condotti o strati nella previsione
    public double[] Dist;               // km, anelli
    public float[,] Dbm;                // [direzione, anello], NaN = non calcolato
    public double[,] Ground;            // suolo (m) in ogni punto calcolato
    public bool[,] Sea;
    public double CalibDb;              // spostamento della taratura (dB)
    public double RxTotalDb;            // 1.8.1: guadagno d'antenna + catena del corrispondente usati nel calcolo (per cambiarli senza ricalcolare)
    public int DemMissing;
    public int ForecastPoints;          // punti della previsione propria usati (0 = valori medi)
    public double Seconds;
    public double[] HorizonDeg;         // 1.8.1: angolo dell'orizzonte visto dalla mia antenna in ogni direzione (gradi, + = chiuso)

    /// <summary>Livello nel punto p (interpolato fra le direzioni e gli anelli vicini), NaN fuori dal raggio.</summary>
    public double At(LatLon p)
    {
        double d = Geo.DistKm(Tx, p);
        if (d > RadiusKm || d < Dist[0] * 0.5) return double.NaN;
        double az = Geo.Azimuth(Tx, p);
        int n = Az.Length, i0 = n - 1;
        for (int i = 0; i < n; i++) { if (Az[i] <= az) i0 = i; else break; }
        int i1 = (i0 + 1) % n;
        double gap = ((Az[i1] - Az[i0]) % 360 + 360) % 360; if (gap <= 0) gap = 360;
        double fa = (((az - Az[i0]) % 360 + 360) % 360) / gap;
        double fj = Math.Max(0, Math.Min(Dist.Length - 1.0001, (d - Dist[0]) / StepKm));
        int j0 = (int)fj; double fd = fj - j0;
        double v00 = Dbm[i0, j0], v01 = Dbm[i0, j0 + 1], v10 = Dbm[i1, j0], v11 = Dbm[i1, j0 + 1];
        double a = v00 + (v01 - v00) * fd, b = v10 + (v11 - v10) * fd;
        return a + (b - a) * fa + CalibDb;
    }

    /// <summary>Indice della direzione il cui spicchio contiene l'azimut.</summary>
    public int IndexOfAz(double az)
    {
        az = ((az % 360) + 360) % 360;
        for (int i = 0; i < Az.Length; i++)
        {
            double lo = AzLo[i], hi = AzHi[i];
            if ((az >= lo && az < hi) || (az - 360 >= lo && az - 360 < hi) || (az + 360 >= lo && az + 360 < hi)) return i;
        }
        return 0;
    }
}

public static class Coverage
{
    /// <summary>Punti S: S9 al livello dato, un punto S ogni passo (3 dB o 6 dB IARU). Restituisce 0 sotto S1, 9 da S9 in su.</summary>
    public static int SUnit(double dbm, double s9Dbm, double stepDb)
    {
        if (double.IsNaN(dbm)) return -1;
        for (int k = 9; k >= 1; k--) if (dbm >= s9Dbm - (9 - k) * stepDb) return k;
        return 0;
    }

    sealed class DirOut { public float[] Dbm; public double[] Ground; public bool[] Sea; public double Hz; public int FcPts; public bool Duct; }

    public static async Task<CoverageResult> Compute(CoverageInput a, Srtm srtm, OwnForecast own, Action<string> progress, CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        double R = Math.Max(10, Math.Min(1000, a.RadiusKm));
        double ds = Math.Max(0.25, R / 1000);              // passo del profilo del terreno (km)
        double ring = Math.Max(2, Math.Round(R / 150));    // passo degli anelli (km)
        int nRing = (int)Math.Floor(R / ring);
        var distR = Enumerable.Range(1, nRing).Select(j => j * ring).ToArray();
        double eirp = 10 * Math.Log10(Math.Max(0.001, a.PowerW) * 1000) - a.TxCableDb + a.TxGainDbi;
        double rxGain = a.RxTotalDb;
        int nPts = (int)Math.Ceiling(R / ds) + 1;
        srtm.Near = new[] { a.Tx };
        int missing0 = srtm.Missing;
        int mode = a.AzStepDeg is 1 or 2 or 5 ? a.AzStepDeg : 0;
        CalcLog.Section($"Copertura attorno a {a.Tx.Lat:0.0000}, {a.Tx.Lon:0.0000}: raggio {R:0} km, spicchi {(mode == 0 ? "automatici (5°, 2°, 1°)" : mode + "°")}, anelli ogni {ring:0} km, {a.FreqMHz:0.0} MHz, ora {a.Utc:dd/MM HH} UTC");
        CalcLog.W($"EIRP {eirp:0.0} dBm ({a.PowerW:0.#} W, cavo {a.TxCableDb:0.0} dB, {a.TxGainDbi:0.0} dBi); corrispondente {a.RxAglM:0.0} m, {a.RxGainDbi:0.0} dBi, cavo {a.RxCableDb:0.0} dB; " +
                   $"profilo ogni {ds * 1000:0} m; P.452-18 al {LinkCalc.P452P:0}% del tempo; {(a.UseForecast ? "ΔN e N0 dalla previsione" : "ΔN 45 e N0 325 (valori medi)")}");

        // una direzione: profilo del terreno, orizzonte, previsione lungo la direzione e P.452 su ogni anello
        async Task<DirOut> One(double az)
        {
            var pts = new List<LatLon>(nPts);
            var dist = new double[nPts];
            for (int k = 0; k < nPts; k++) { dist[k] = k * ds; pts.Add(Geo.Destination(a.Tx, az, dist[k])); }
            var (hh, ok) = await srtm.Heights(pts, ct);
            var h = new double[nPts]; var sea = new bool[nPts];
            for (int k = 0; k < nPts; k++) { h[k] = double.IsNaN(hh[k]) || !ok[k] ? 0 : Math.Max(0, hh[k]); sea[k] = h[k] <= 0.5; }
            var o = new DirOut { Dbm = new float[nRing], Ground = new double[nRing], Sea = new bool[nRing] };
            // 1.8.1: angolo dell'orizzonte dalla mia antenna (curvatura con k = 4/3), per trovare le chiusure
            {
                double hTx = h[0] + Math.Max(0.5, a.TxAglM), best = -90, reff = a.KFactor * 6371000.0;
                for (int k = 1; k < nPts; k++)
                {
                    double dm = dist[k] * 1000;
                    double e = Math.Atan((h[k] - hTx) / dm - dm / (2 * reff)) * 180 / Math.PI;
                    if (e > best) best = e;
                }
                o.Hz = best;
            }
            // previsione lungo la direzione: ΔN del primo km e Ns ogni 25 km
            var dnAt = new List<(double d, double dn, double ns)>();
            if (a.UseForecast && own != null && own.HasData)
                for (double d = 0; d <= R; d += 25)
                {
                    var q = pts[Math.Min(nPts - 1, (int)Math.Round(d / ds))];
                    var pr = own.At(q.Lat, q.Lon, a.Utc);
                    if (pr != null && !double.IsNaN(pr.DN1km)) dnAt.Add((d, -pr.DN1km, pr.Ns));
                }
            o.FcPts = dnAt.Count;
            // 1.8.1: condotti o strati lungo la direzione (per il calcolo completo dopo)
            if (a.UseForecast && own != null && own.HasData)
                for (double d = 0; d <= R && !o.Duct; d += 25)
                {
                    var q = pts[Math.Min(nPts - 1, (int)Math.Round(d / ds))];
                    var pr = own.At(q.Lat, q.Lon, a.Utc);
                    if (pr != null && (pr.HasDuct || pr.LayerGainDb >= 3)) o.Duct = true;
                }
            var dctAll = new double[nPts];      // distanza dalla costa: primo tratto di terra dal TX
            double dct = 0; bool seen = false;
            for (int k = 0; k < nPts; k++) { if (!seen && sea[k]) seen = true; if (!seen) dct = dist[k]; dctAll[k] = dct; }
            Parallel.For(0, nRing, new ParallelOptions { CancellationToken = ct }, j =>
            {
                double dk = distR[j];
                int n = Math.Min(nPts, (int)Math.Round(dk / ds) + 1);
                if (n < 3) { o.Dbm[j] = float.NaN; return; }
                var pd = new double[n]; var ph = new double[n]; var ps = new bool[n];
                Array.Copy(dist, pd, n); Array.Copy(h, ph, n); Array.Copy(sea, ps, n);
                double dN = 45, n0 = 325;
                var sel = dnAt.Where(x => x.d <= dk + 1).ToList();
                if (sel.Count > 0)
                {
                    var dns = sel.Select(x => x.dn).OrderBy(x => x).ToList();
                    dN = dns[dns.Count / 2]; n0 = sel.Average(x => x.ns);
                }
                dN = Math.Max(1, Math.Min(150, dN)); n0 = Math.Max(250, Math.Min(400, n0));
                bool anySea = ps.Any(x => x);
                double dcr = 0; for (int k = n - 1; k >= 0 && !ps[k]; k--) dcr = pd[n - 1] - pd[k];
                double lb;
                try
                {
                    var r452 = P452.Compute(new P452In
                    {
                        Dist = pd, H = ph, Sea = ps, FGHz = a.FreqMHz / 1000, P = LinkCalc.P452P, Htg = Math.Max(0.5, a.TxAglM), Hrg = Math.Max(0.5, a.RxAglM),
                        Gt = a.TxGainDbi, Gr = a.RxGainDbi, Dct = anySea ? dctAll[n - 1] : 500, Dcr = anySea ? dcr : 500, DN = dN, N0 = n0,
                        LatCenter = Geo.Destination(a.Tx, az, dk / 2).Lat
                    });
                    lb = r452.Lb;
                }
                catch { lb = double.NaN; }
                o.Dbm[j] = (float)(eirp - lb + rxGain);
                o.Ground[j] = ph[n - 1]; o.Sea[j] = ps[n - 1];
            });
            return o;
        }

        var dirs = new SortedDictionary<double, DirOut>();
        async Task Run(IList<double> azs, string phaseIt, string phaseEn)
        {
            for (int i = 0; i < azs.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (i % 4 == 0) progress?.Invoke(Lang.Tr(phaseIt, phaseEn) + $" {azs[i]:0}° ({i * 100 / Math.Max(1, azs.Count)}%)…");
                dirs[azs[i]] = await One(azs[i]);
            }
        }
        IList<double> Grid(int step) => Enumerable.Range(0, 360 / step).Select(k => (double)(k * step)).ToList();

        int n5 = 0, n2 = 0, n1 = 0;
        if (mode != 0)
        {
            await Run(Grid(mode), "Copertura: direzione", "Coverage: bearing");
            if (mode == 5) n5 = dirs.Count; else if (mode == 2) n2 = dirs.Count; else n1 = dirs.Count;
        }
        else
        {
            // 1.8.1 — spicchi automatici: prima ogni 5°, poi si infittisce fra due direzioni vicine che danno livelli molto diversi
            await Run(Grid(5), "Copertura (spicchi di 5°): direzione", "Coverage (5° slices): bearing");
            n5 = dirs.Count;
            var add1 = new List<double>(); var add2 = new List<double>();
            for (int k = 0; k < 72; k++)
            {
                var A = dirs[k * 5]; var B = dirs[((k + 1) % 72) * 5];
                var diffs = new List<double>();
                for (int j = 0; j < nRing; j++)
                {
                    double va = A.Dbm[j], vb = B.Dbm[j];
                    if (double.IsNaN(va) || double.IsNaN(vb)) continue;
                    va = Math.Max(-150, va); vb = Math.Max(-150, vb);           // sotto ogni S1 le differenze non si vedono
                    diffs.Add(Math.Abs(va - vb));
                }
                if (diffs.Count == 0) continue;
                diffs.Sort();
                double p80 = diffs[(int)(0.8 * (diffs.Count - 1))], dHz = Math.Abs(A.Hz - B.Hz);
                if (p80 >= 9 || dHz >= 2) for (int s1 = 1; s1 <= 4; s1++) add1.Add(k * 5 + s1);
                else if (p80 >= 4 || dHz >= 0.7) { add2.Add(k * 5 + 2); add2.Add(k * 5 + 4); }
            }
            CalcLog.W($"spicchi automatici: 72 direzioni a 5°, poi {add2.Count / 2} intervalli infittiti a 2° e {add1.Count / 4} a 1° (differenza fra direzioni vicine: 80° percentile ≥ 4 dB o ≥ 9 dB, oppure orizzonte diverso di 0,7° o 2°)");
            await Run(add2.Concat(add1).OrderBy(x => x).ToList(), "Copertura (infittisco dove cambia): direzione", "Coverage (refining where it changes): bearing");
            n2 = add2.Count; n1 = add1.Count;
        }

        int nAz = dirs.Count;
        var azArr = dirs.Keys.ToArray();
        var full = (dirs: 0, calcs: 0, step: 0.0, maxGain: 0.0);
        if (a.FullDucts && a.UseForecast && own != null && own.HasData)
            full = await FullCorrect(a, srtm, own, dirs, distR, eirp, rxGain, progress, ct);
        var res = new CoverageResult
        {
            Tx = a.Tx, RadiusKm = R, FreqMHz = a.FreqMHz, StepKm = ring, Utc = a.Utc, EirpDbm = eirp,
            Az = azArr, AzLo = new double[nAz], AzHi = new double[nAz], Dist = distR,
            Dbm = new float[nAz, nRing], Ground = new double[nAz, nRing], Sea = new bool[nAz, nRing], HorizonDeg = new double[nAz],
            N5 = n5, N2 = n2, N1 = n1, Ducted = new bool[nAz], RxTotalDb = rxGain,
            FullDirs = full.dirs, FullCalcs = full.calcs, FullStepKm = full.step, FullMaxGainDb = full.maxGain
        };
        for (int i = 0; i < nAz; i++)
        {
            double prev = i == 0 ? azArr[nAz - 1] - 360 : azArr[i - 1], next = i == nAz - 1 ? azArr[0] + 360 : azArr[i + 1];
            res.AzLo[i] = (prev + azArr[i]) / 2; res.AzHi[i] = (azArr[i] + next) / 2;
            var o = dirs[azArr[i]];
            for (int j = 0; j < nRing; j++) { res.Dbm[i, j] = o.Dbm[j]; res.Ground[i, j] = o.Ground[j]; res.Sea[i, j] = o.Sea[j]; }
            res.HorizonDeg[i] = o.Hz; res.ForecastPoints += o.FcPts; res.Ducted[i] = o.Duct;
        }
        res.DemMissing = srtm.Missing - missing0;
        res.Seconds = sw.Elapsed.TotalSeconds;
        CalcLog.W($"TEMPI copertura: {CalcLog.Dur(sw.Elapsed.TotalMilliseconds)}; {nAz} direzioni; riquadri DEM mancanti {res.DemMissing}; punti della previsione usati {res.ForecastPoints}");
        return res;
    }

    /// <summary>
    /// 1.8.1 — Correzione dei condotti: nelle direzioni dove la previsione vede condotti o strati, il calcolo completo da punto a punto
    /// della linguetta «Propria» (LinkCalc, senza l'equazione parabolica) si fa in punti di controllo ogni «step» km; la differenza
    /// fra la sua perdita prevista e la sua base senza strati (cioè l'effetto di condotti e strati) si aggiunge alla perdita leggera
    /// (P.452 con ΔN e N0), interpolata sugli anelli in mezzo (0 al trasmettitore).
    /// </summary>
    static async Task<(int dirs, int calcs, double step, double maxGain)> FullCorrect(CoverageInput a, Srtm srtm, OwnForecast own,
        SortedDictionary<double, DirOut> dirs, double[] distR, double eirp, double rxGain, Action<string> progress, CancellationToken ct)
    {
        var sel = dirs.Where(kv => kv.Value.Duct || a.ForceFull).Select(kv => kv.Key).ToList();
        if (sel.Count == 0) { CalcLog.W("condotti e strati: la previsione non ne vede lungo nessuna direzione, resta il calcolo P.452"); return (0, 0, 0, 0); }
        double R = distR[distR.Length - 1], ringKm = distR[0];
        double step = Math.Max(25, R / 10);
        // si allargano prima i punti di controllo (al massimo R/4), poi si salta una direzione su due, per stare nel limite
        while (sel.Count * Math.Floor(R / step) > a.FullBudget && step < R / 4) step *= 1.25;
        var use = sel.ToList();
        while (use.Count * Math.Floor(R / step) > a.FullBudget && use.Count > 4) use = use.Where((_, k) => k % 2 == 0).ToList();
        var ctrlJ = new List<int>();
        for (double d = step; d <= R + 0.01; d += step)
        {
            int j = Math.Max(0, Math.Min(distR.Length - 1, (int)Math.Round(d / ringKm) - 1));
            if (!ctrlJ.Contains(j)) ctrlJ.Add(j);
        }
        CalcLog.W($"condotti e strati: {sel.Count} direzioni con condotti o strati nella previsione; calcolo completo su {use.Count} direzioni × {ctrlJ.Count} punti (ogni {step:0} km)");
        var tx = new Station { Loc = LocatorX.From(a.Tx, 10), Pos = a.Tx, Precise = true, AglM = Math.Max(0.5, a.TxAglM), PowerW = a.PowerW, CableDb = a.TxCableDb };
        var corr = new Dictionary<double, double[]>();
        int done = 0, total = use.Count * ctrlJ.Count; double maxGain = 0;
        var sem = new SemaphoreSlim(1);      // uno alla volta: la cache del terreno (Srtm) non è fatta per più calcoli insieme
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var az in use)
        {
            ct.ThrowIfCancellationRequested();
            var o = dirs[az];
            var c = new double[ctrlJ.Count];
            var mech = new string[ctrlJ.Count];
            var tasks = ctrlJ.Select((j, k) => Task.Run(async () =>
            {
                await sem.WaitAsync(ct);
                try
                {
                    CalcLog.Quiet.Value = true;
                    double d = distR[j];
                    if (float.IsNaN(o.Dbm[j])) { c[k] = double.NaN; return; }
                    var p = Geo.Destination(a.Tx, az, d);
                    var rx = new Station { Loc = LocatorX.From(p, 10), Pos = p, Precise = true, AglM = Math.Max(0.5, a.RxAglM), CableDb = a.RxCableDb };
                    int n = Math.Max(2, Math.Min(40, (int)Math.Ceiling(d / 25) + 1));
                    var pp = Geo.GreatCircle(a.Tx, p, n - 1);
                    var prof = pp.Select(q => own.At(q.Lat, q.Lon, a.Utc)).ToList();
                    var opt = new LinkCalc.Options { FreqMHz = a.FreqMHz, Utc = a.Utc, PersistFrac = pp.Average(q => own.PersistAt(q.Lat, q.Lon, a.Utc, a.FreqMHz)) };
                    var lr = await LinkCalc.Compute(tx, rx, opt, srtm, prof, ct, sub: true, keepNear: true);
                    // solo l'effetto di condotti e strati: perdita prevista meno la base senza strati dello stesso calcolo
                    // (le basi dei due motori sono diverse: confrontarle direttamente darebbe differenze che non c'entrano con i condotti)
                    double dl = lr.LpredDb - lr.LbaseDb;
                    c[k] = double.IsNaN(dl) || double.IsInfinity(dl) ? double.NaN : Math.Max(-80, Math.Min(10, dl));
                    mech[k] = lr.Mechanism;
                }
                catch (OperationCanceledException) { throw; }
                catch { c[k] = double.NaN; }
                finally { sem.Release(); Interlocked.Increment(ref done); }
            }, ct)).ToList();
            await Task.WhenAll(tasks);
            corr[az] = c;
            if (c.Any(x => !double.IsNaN(x) && Math.Abs(x) >= 1))
                CalcLog.W($"  {az:0}°: " + string.Join(", ", ctrlJ.Select((j, k) => $"{distR[j]:0} km {(double.IsNaN(c[k]) ? "—" : c[k].ToString("+0.0;−0.0;0.0"))} dB ({mech[k]})")));
            progress?.Invoke(Lang.Tr("Copertura: condotti e strati, calcolo completo", "Coverage: ducts and layers, full computation") + $" {done}/{total} ({az:0}°)…");
        }
        // direzioni con condotto saltate per il limite: correzione della direzione calcolata più vicina
        foreach (var az in sel)
        {
            if (!corr.TryGetValue(az, out var c))
            {
                double best = use.OrderBy(u => Math.Min(Math.Abs(u - az), 360 - Math.Abs(u - az))).First();
                c = corr[best];
            }
            var o = dirs[az];
            for (int j = 0; j < distR.Length; j++)
            {
                if (float.IsNaN(o.Dbm[j])) continue;
                // interpolazione lineare fra i punti di controllo validi, 0 al trasmettitore, l'ultimo valore oltre
                double dj = distR[j], x0 = 0, y0 = 0, val = double.NaN;
                for (int k = 0; k < ctrlJ.Count; k++)
                {
                    if (double.IsNaN(c[k])) continue;
                    double xk = distR[ctrlJ[k]];
                    if (dj <= xk) { val = y0 + (c[k] - y0) * (dj - x0) / Math.Max(1e-6, xk - x0); break; }
                    x0 = xk; y0 = c[k];
                }
                if (double.IsNaN(val)) val = y0;
                o.Dbm[j] = (float)(o.Dbm[j] - val);
                if (-val > maxGain) maxGain = -val;
            }
        }
        CalcLog.W($"TEMPI condotti e strati: {CalcLog.Dur(sw.Elapsed.TotalMilliseconds)} per {total} calcoli completi; guadagno massimo rispetto alla P.452 {maxGain:0.0} dB");
        return (use.Count, total, step, maxGain);
    }

    static double Norm(double az) { az %= 360; return az < 0 ? az + 360 : az; }

    /// <summary>1.8.1: vero se l'azimut cade nel settore da→a (senso orario, anche a cavallo del nord, es. 350→20).</summary>
    public static bool InSector(double az, double from, double to)
    {
        az = Norm(az); from = Norm(from); to = Norm(to);
        return from <= to ? az >= from && az <= to : az >= from || az <= to;
    }

    public static bool InAny(double az, IReadOnlyList<(double From, double To)> secs)
    {
        if (secs == null) return false;
        foreach (var s in secs) if (InSector(az, s.From, s.To)) return true;
        return false;
    }

    /// <summary>Settore scritto come «20-60», «20–60» o «350-10» (gradi, senso orario). Vuoto = nessun settore.</summary>
    public static bool TryParseSector(string s, out (double From, double To) sec)
    {
        sec = default;
        s = (s ?? "").Trim().Replace('–', '-').Replace('—', '-').Replace('/', '-').Replace(',', '.').Replace("°", "").Replace(" ", "");
        var parts = s.Split('-');
        if (parts.Length != 2) return false;
        if (!double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ||
            !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t)) return false;
        if (f < 0 || f > 360 || t < 0 || t > 360 || Math.Abs(f - t) < 0.5) return false;
        sec = (Norm(f), Norm(t));
        return true;
    }

    public static string SectorText((double From, double To) s) => $"{s.From:0}-{s.To:0}";

    /// <summary>Chiusure d'orizzonte: tratti continui di direzioni con l'orizzonte alto almeno «thr» gradi, dal più largo.</summary>
    public static List<(double From, double To, double MaxDeg)> Closures(CoverageResult r, double thr)
    {
        var res = new List<(double, double, double)>();
        if (r?.HorizonDeg == null) return res;
        int n = r.HorizonDeg.Length;
        var b = r.HorizonDeg.Select(x => x >= thr).ToArray();
        if (b.All(x => !x)) return res;
        if (b.All(x => x)) { res.Add((0, 360, r.HorizonDeg.Max())); return res; }
        int start = Array.FindIndex(b, x => !x);         // si parte da una direzione aperta: i tratti non si spezzano sul nord
        for (int k = 1; k <= n; k++)
        {
            int i = (start + k) % n;
            if (!b[i]) continue;
            int j = i, len = 0; double mx = -90;
            while (b[j % n] && len < n) { mx = Math.Max(mx, r.HorizonDeg[j % n]); j++; len++; }
            double f = Math.Floor(Norm(r.AzLo[i])), t = Math.Ceiling(Norm(r.AzHi[(j - 1) % n]));
            res.Add((f, t >= 360 ? 360 : t, mx));
            k += len - 1;
        }
        return res.OrderByDescending(c => Norm(c.Item2 - c.Item1)).ToList();
    }

    public static async Task<(P452Out o, double dN, double n0, int n)> Explain(CoverageInput a, LatLon p, Srtm srtm, OwnForecast own, CancellationToken ct)
    {
        double D = Geo.DistKm(a.Tx, p), az = Geo.Azimuth(a.Tx, p);
        double ds = Math.Max(0.1, Math.Min(0.5, D / 1000));
        int n = Math.Max(3, (int)Math.Ceiling(D / ds) + 1);
        var pts = new List<LatLon>(n); var dist = new double[n];
        for (int k = 0; k < n; k++) { dist[k] = Math.Min(D, k * ds); pts.Add(Geo.Destination(a.Tx, az, dist[k])); }
        srtm.Near = new[] { a.Tx, p };
        var (hh, ok) = await srtm.Heights(pts, ct);
        var h = new double[n]; var sea = new bool[n];
        for (int k = 0; k < n; k++) { h[k] = double.IsNaN(hh[k]) || !ok[k] ? 0 : Math.Max(0, hh[k]); sea[k] = h[k] <= 0.5; }
        double dN = 45, n0 = 325;
        if (a.UseForecast && own != null && own.HasData)
        {
            var sel = new List<(double dn, double ns)>();
            for (double d = 0; d <= D; d += 25) { var q = pts[Math.Min(n - 1, (int)Math.Round(d / ds))]; var pr = own.At(q.Lat, q.Lon, a.Utc); if (pr != null && !double.IsNaN(pr.DN1km)) sel.Add((-pr.DN1km, pr.Ns)); }
            if (sel.Count > 0) { var dns = sel.Select(x => x.dn).OrderBy(x => x).ToList(); dN = dns[dns.Count / 2]; n0 = sel.Average(x => x.ns); }
        }
        dN = Math.Max(1, Math.Min(150, dN)); n0 = Math.Max(250, Math.Min(400, n0));
        bool anySea = sea.Any(x => x);
        double dct = 0; for (int k = 0; k < n && !sea[k]; k++) dct = dist[k];
        double dcr = 0; for (int k = n - 1; k >= 0 && !sea[k]; k--) dcr = D - dist[k];
        var o = P452.Compute(new P452In
        {
            Dist = dist, H = h, Sea = sea, FGHz = a.FreqMHz / 1000, P = LinkCalc.P452P, Htg = Math.Max(0.5, a.TxAglM), Hrg = Math.Max(0.5, a.RxAglM),
            Gt = a.TxGainDbi, Gr = a.RxGainDbi, Dct = anySea ? dct : 500, Dcr = anySea ? dcr : 500, DN = dN, N0 = n0, LatCenter = Geo.Destination(a.Tx, az, D / 2).Lat
        });
        CalcLog.W($"Copertura, punto {p.Lat:0.000}, {p.Lon:0.000} ({D:0} km, az {az:0}°): ΔN {dN:0.0}, N0 {n0:0}, θ {o.Theta:0.0} mrad, θt {o.ThetaT:0.0}, θr {o.ThetaR:0.0}; " +
                  $"spazio libero {o.Lbfsg:0.0}, diffrazione {o.Ldp:0.0}, troposcatter {o.Lbs:0.0}, condotti {o.Lba:0.0} → Lb {o.Lb:0.0} dB");
        return (o, dN, n0, n);
    }
}

/// <summary>
/// 1.8.1 — Catena di ricezione del corrispondente, come in YAEC: perdite prima del preampli, preampli (facoltativo), cavo di discesa e radio,
/// con la cifra di rumore della radio ricavata dal suo MDS (NF = MDS + 174 − 10·log B) e la formula di Friis
/// (H.T. Friis 1944; HP/Agilent Application Note 57-1). Rumore esterno: temperatura d'antenna (cielo e terreno nei lobi, come i Ta di VE7BQH)
/// più il rumore artificiale della ITU-R P.372-16 (§ 5, Fam = c − d·log f per città, zona residenziale e rurale).
/// </summary>
public sealed class RxChain
{
    public double LossPreDb = 0.3, PreampGainDb = 20, PreampNfDb = 0.6, CableDb = 1, MdsDbm = -138, MdsBwHz = 500, BwHz = 2500, TantK = 300, FreqMHz = 144.3;
    public bool Preamp;
    public int Env;                     // 0 = nessun rumore artificiale, 1 = rurale, 2 = residenziale, 3 = città

    static double Lin(double db) => Math.Pow(10, db / 10);
    public double GainDb => -Math.Max(0, LossPreDb) + (Preamp ? PreampGainDb : 0) - Math.Max(0, CableDb);
    public double RadioNfDb => Math.Max(0.1, MdsDbm + 174 - 10 * Math.Log10(Math.Max(1, MdsBwHz)));

    public double SysNfDb
    {
        get
        {
            var st = new List<(double f, double g)> { (Lin(Math.Max(0, LossPreDb)), 1 / Lin(Math.Max(0, LossPreDb))) };
            if (Preamp) st.Add((Lin(Math.Max(0, PreampNfDb)), Lin(PreampGainDb)));
            st.Add((Lin(Math.Max(0, CableDb)), 1 / Lin(Math.Max(0, CableDb))));
            st.Add((Lin(RadioNfDb), 1));
            double F = 0, G = 1;
            for (int i = 0; i < st.Count; i++) { F += i == 0 ? st[i].f : (st[i].f - 1) / G; G *= st[i].g; }
            return 10 * Math.Log10(F);
        }
    }

    public double TeK => 290 * (Lin(SysNfDb) - 1);

    /// <summary>Rumore artificiale mediano della ITU-R P.372-16, in kelvin, alla frequenza della banda.</summary>
    public double ManMadeK
    {
        get
        {
            double c, d;
            switch (Env) { case 1: c = 67.2; d = 27.7; break; case 2: c = 72.5; d = 27.7; break; case 3: c = 76.8; d = 27.7; break; default: return 0; }
            return 290 * Lin(c - d * Math.Log10(Math.Max(1, FreqMHz)));
        }
    }

    public double TsysK => Math.Max(0, TantK) + ManMadeK + TeK;
    /// <summary>Rumore riferito ai morsetti dell'antenna nella banda di ascolto: è l'MDS del sistema (S/N = 0 dB).</summary>
    public double NoiseAntDbm => -198.6 + 10 * Math.Log10(Math.Max(1, TsysK)) + 10 * Math.Log10(Math.Max(1, BwHz));
    /// <summary>Lo stesso rumore all'ingresso della radio, confrontabile con i livelli della mappa.</summary>
    public double NoiseInDbm => NoiseAntDbm + GainDb;
}

