// [Claude] Calcolo del collegamento tra due stazioni per la linguetta Tropo di YA-GT (idea di IC8FAX), come «Calcola» nella
// linguetta Previsioni di LIVETROPOVHF: profili GFS lungo il percorso, terreno Copernicus GLO-30, meteo approfondito.
namespace YaGt.Core.Tropo;

public sealed class LinkInput
{
    public string TxLoc = "", RxLoc = "";
    public double FreqMHz = 144.3;
    public DateTime Utc;
    public double TxAgl = 10, TxBoom = 2, TxCable = 1, TxPowerW = 100;
    public double RxAgl = 10, RxBoom = 2, RxCable = 1, RxNf = 6;
}

public static class LinkRun
{
    static Srtm _srtm;

    /// <summary>Intestazione e righe del risultato (etichetta, valore, tono, grassetto), o un messaggio d'errore.</summary>
    public static async Task<(string head, List<(string Label, string Value, FcTone Tone, bool Bold)> lines, string error)> Compute(
        LinkInput a, OwnForecast own, HttpClient http, Action<string> progress, bool full, CancellationToken ct)
    {
        if (!LocatorX.TryParse(a.TxLoc, out var tp)) return ("", null, L.T("Locatore della mia stazione non valido (4, 6, 8 o 10 caratteri)."));
        if (!LocatorX.TryParse(a.RxLoc, out var rp)) return ("", null, L.T("Locatore del corrispondente non valido (4, 6, 8 o 10 caratteri)."));
        var tx = new Station { Loc = a.TxLoc.Trim(), Pos = tp, Precise = a.TxLoc.Trim().Length >= 8, AglM = a.TxAgl, BoomM = a.TxBoom, CableDb = a.TxCable, PowerW = a.TxPowerW };
        var rx = new Station { Loc = a.RxLoc.Trim(), Pos = rp, Precise = a.RxLoc.Trim().Length >= 8, AglM = a.RxAgl, BoomM = a.RxBoom, CableDb = a.RxCable, NfDb = a.RxNf };
        var opt = new LinkCalc.Options { FreqMHz = a.FreqMHz, Utc = a.Utc };
        _srtm ??= new Srtm(http);
        _srtm.Progress = progress;
        double d = Geo.DistKm(tx.Pos, rx.Pos);
        int n = Math.Max(2, Math.Min(40, (int)Math.Ceiling(d / 25) + 1));
        var pp = Geo.GreatCircle(tx.Pos, rx.Pos, n - 1);
        var prof = pp.Select(p => own.At(p.Lat, p.Lon, opt.Utc)).ToList();
        if (prof.Count(p => p != null) < prof.Count * 0.8 || (own.HasData && own.Step > 1.0))
        {
            progress?.Invoke(L.T("GFS: scarico i profili lungo il percorso…"));
            var ser = await OwnForecast.FetchPoints(http, pp, progress, ct, new FetchStats(), own.RunUtc, null, null, null, 0.25, opt.Utc);
            prof = ser.Select(s =>
            {
                int best = -1; double bd = double.MaxValue;
                for (int i = 0; i < s.Times.Length; i++) { double dd = Math.Abs((s.Times[i] - opt.Utc).TotalMinutes); if (dd < bd) { bd = dd; best = i; } }
                return best >= 0 && bd <= 90 ? s.Profiles[best] : null;
            }).ToList();
        }
        if (own.HasData) opt.PersistFrac = pp.Average(p => own.PersistAt(p.Lat, p.Lon, opt.Utc, opt.FreqMHz));
        if (Refractivity.UseDeepWx && Math.Abs((opt.Utc - DateTime.UtcNow).TotalHours) <= 72)
        {
            progress?.Invoke(L.T("Meteo approfondito: bassi strati e METAR…"));
            try { opt.Local = await LocalWx.FetchAsync(http, tx.Pos, rx.Pos, opt.Utc, ct); } catch (OperationCanceledException) { throw; } catch { }
        }
        var r = await LinkCalc.Compute(tx, rx, opt, _srtm, prof, ct);
        var lines = ForecastText.Lines(r, 6, 0, -21, own, null).Where(x => full || ForecastText.IsSummary(x.Label)).ToList();
        return (ForecastText.Header(r, opt.Utc), lines, "");
    }
}
