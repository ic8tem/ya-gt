using System.Reflection;
using YaGt.Core.Tropo;

namespace YaGt.Core;

/// <summary>
/// [Claude] Strati tropo VHF/UHF ripresi da LIVETROPOVHF (idea di IC8FAX): previsione propria dai profili verticali GFS
/// (indice in dB di guadagno, scala fissa da 7 dB), mappe di Hepburn e F5LEN lette con le tarature di LIVETROPOVHF, spot da
/// 144 MHz in su dei cluster e calcolo del collegamento tra due stazioni (linguetta Tropo).
/// </summary>
public sealed class TropoLayer
{
    public readonly OwnForecast Own = new OwnForecast();
    public readonly TropoIndex Ext = new TropoIndex();
    public static readonly string[] Bands = { "144", "222", "432", "1296", "2320" };
    public static readonly double[] BandMHz = { 144.3, 222.1, 432.2, 1296.2, 2320.2 };
    /// <summary>Ore avanti rispetto all'ora attuale (0…72, passi di 3). Cambiarle con SetHours, così i cursori restano allineati.</summary>
    public int Hours;
    public event Action HoursChanged;
    public void SetHours(int h)
    {
        h = Math.Max(0, Math.Min(72, h / 3 * 3));
        if (h == Hours) return;
        Hours = h; HoursChanged?.Invoke(); Changed?.Invoke();
    }
    public int BandIndex;
    public double FreqMHz => BandMHz[Math.Max(0, Math.Min(BandMHz.Length - 1, BandIndex))];
    public volatile bool ExtBusy;
    public int Version;
    public event Action Changed;
    readonly HttpClient _http;
    DateTime _extLast = DateTime.MinValue, _extTry = DateTime.MinValue;
    CancellationTokenSource _cts;

    public TropoLayer()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        try { _http.DefaultRequestHeaders.UserAgent.ParseAdd("YA-GT/" + (typeof(TropoLayer).Assembly.GetName().Version?.ToString(3) ?? "0") + " (+https://github.com/ic8tem/ya-gt)"); } catch { }
        Ext.Changed += () => { Version++; Changed?.Invoke(); };
    }

    public HttpClient Http => _http;

    /// <summary>Ora mostrata: l'ora intera attuale più lo scostamento scelto.</summary>
    public DateTime Time
    {
        get { var n = DateTime.UtcNow; return new DateTime(n.Year, n.Month, n.Day, n.Hour, 0, 0, DateTimeKind.Utc).AddHours(Hours); }
    }

    /// <summary>Zona scelta nella linguetta Tropo («Calcola la zona visibile»); null = quella attorno alla mia stazione.</summary>
    public (double la1, double la2, double lo1, double lo2)? Area;

    /// <summary>Calcola subito la previsione propria su una zona scelta (al massimo 40° × 60°, come LIVETROPOVHF).</summary>
    public void UpdateArea(double la1, double la2, double lo1, double lo2)
    {
        la1 = Math.Max(-75, la1); la2 = Math.Min(75, la2);
        double cla = (la1 + la2) / 2, clo = (lo1 + lo2) / 2;
        double hla = Math.Min(20, (la2 - la1) / 2), hlo = Math.Min(30, (lo2 - lo1) / 2);
        var b = (cla - hla, cla + hla, clo - hlo, clo + hlo);
        Area = b;
        Start(b);
    }

    /// <summary>Torna alla zona attorno alla mia stazione e la ricalcola subito.</summary>
    public void ResetArea(LatLon home) { Area = null; Start(Box(home)); }

    void Start((double la1, double la2, double lo1, double lo2) b)
    {
        if (Own.Busy) return;
        _cts?.Cancel(); _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Task.Run(async () =>
        {
            try { await Own.UpdateAsync(_http, b.la1, b.la2, b.lo1, b.lo2, () => { Version++; Changed?.Invoke(); }, ct); }
            catch (Exception ex) { Own.Status = L.T("Previsione propria non riuscita: ") + ex.Message; }
            Version++; Changed?.Invoke();
        });
    }

    /// <summary>Zona della previsione propria attorno alla mia stazione (circa 2000 km in latitudine e 3000 in longitudine).</summary>
    public static (double la1, double la2, double lo1, double lo2) Box(LatLon home)
    {
        double la1 = Math.Max(-80, home.Lat - 10), la2 = Math.Min(80, home.Lat + 10);
        double w = Math.Min(30, 15 / Math.Max(0.35, Math.Cos(home.Lat * Math.PI / 180)));
        return (la1, la2, home.Lon - w, home.Lon + w);
    }

    public string Status
    {
        get
        {
            var a = Own.Busy ? Own.Status : Own.HasData ? L.F("Previsione propria: corsa GFS {0:dd/MM HH} UTC, aggiornata alle {1:HH:mm} UTC", Own.RunUtc, Own.UpdatedUtc) : Own.Status;
            return a;
        }
    }

    /// <summary>Da chiamare ogni secondo circa: scarica la previsione e le mappe quando servono (in sottofondo).</summary>
    public void Tick(LatLon home, bool own, bool ext)
    {
        if (own)
        {
            var b = Area ?? Box(home);
            if (!Own.Busy && Own.NeedsAutoUpdate(b.la1, b.la2, b.lo1, b.lo2))
            {
                _cts?.Cancel(); _cts = new CancellationTokenSource();
                var ct = _cts.Token;
                Task.Run(async () =>
                {
                    try { await Own.UpdateAsync(_http, b.la1, b.la2, b.lo1, b.lo2, () => { Version++; Changed?.Invoke(); }, ct); }
                    catch (Exception ex) { Own.Status = L.T("Previsione propria non riuscita: ") + ex.Message; }
                    Version++; Changed?.Invoke();
                });
            }
        }
        if (ext && !ExtBusy && DateTime.UtcNow - _extLast > TimeSpan.FromMinutes(60) && DateTime.UtcNow - _extTry > TimeSpan.FromMinutes(10))
        {
            ExtBusy = true; _extTry = DateTime.UtcNow;
            Task.Run(async () =>
            {
                try { EnsureCalibrations(); await Ext.UpdateAsync(_http); if (Ext.HasData) _extLast = DateTime.UtcNow; }
                catch (Exception ex) { Ext.Status = L.T("Mappe Hepburn e F5LEN non lette: ") + ex.Message; }
                finally { ExtBusy = false; Version++; Changed?.Invoke(); }
            });
        }
    }

    /// <summary>Guadagno stimato in dB della previsione propria (NaN fuori dalla griglia).</summary>
    public double GainDb(double lat, double lon, DateTime t)
    {
        double v = Own.Index(lat, lon, t, FreqMHz);
        return double.IsNaN(v) ? double.NaN : v * 2.5;
    }

    /// <summary>Indice 0…10 di Hepburn e F5LEN (media delle due fonti; NaN fuori dalle mappe).</summary>
    public double ExtIndex(double lat, double lon, DateTime t) => Ext.Value("media", lat, lon, t);

    /// <summary>Scala fissa della previsione propria (come LIVETROPOVHF): sotto 7 dB nessun colore.</summary>
    public static readonly (double lo, double hi, uint col)[] GainBands =
    {
        (7, 10, 0xFF6CC4F0), (10, 13, 0xFF5BC07A), (13, 16, 0xFFE8D24A), (16, 18.5, 0xFFF08A3C), (18.5, 21, 0xFFE5533D), (21, 999, 0xFFB05AD8)
    };
    public static uint? GainColor(double db)
    {
        foreach (var b in GainBands) if (db >= b.lo && db < b.hi) return b.col;
        return null;
    }
    public static uint IndexColor(double v) =>
        v < 2 ? 0xFF3B82C4 : v < 4 ? 0xFF5BC07A : v < 6 ? 0xFFE8D24A : v < 7 ? 0xFFF08A3C : v < 8.5 ? 0xFFE5533D : 0xFFB05AD8;

    /// <summary>Le tarature di Hepburn e F5LEN (colori della legenda) sono nel programma: si scrivono in Dati\Tropo\Tarature la prima volta.</summary>
    public static void EnsureCalibrations()
    {
        try
        {
            var dir = TropoIndex.Folder;
            Directory.CreateDirectory(dir);
            var asm = typeof(TropoLayer).Assembly;
            foreach (var n in asm.GetManifestResourceNames().Where(x => x.StartsWith("YaGt.Tarature.", StringComparison.Ordinal)))
            {
                var dst = Path.Combine(dir, n.Substring("YaGt.Tarature.".Length));
                if (File.Exists(dst)) continue;
                using (var s = asm.GetManifestResourceStream(n))
                using (var f = File.Create(dst)) s.CopyTo(f);
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ spot da 144 MHz in su (cluster)

    public sealed class VhfSpot
    {
        public DateTime Time;
        public string Tx = "", Rx = "", Band = "", Mode = "";
        public double FreqKHz;
        public LatLon TxPos, RxPos;
        public double Km;
    }
    readonly List<VhfSpot> _vhf = new List<VhfSpot>();
    readonly object _lock = new object();

    /// <summary>
    /// Spot di tutte le stazioni da 144 MHz in su, come in LIVETROPOVHF: GRAVES (143,050) compreso; via di meteor scatter,
    /// EME e QO-100; percorsi sotto 30 km scartati (non dicono nulla della tropo).
    /// </summary>
    public void AddVhf(SpotItem s, Func<string, string, (bool ok, LatLon pos)> resolve)
    {
        if (s == null || s.FreqKHz < 143040 || s.FreqKHz > 11000000) return;
        if (s.FreqKHz >= 10489000 && s.FreqKHz <= 10500000) return;   // QO-100
        var m = (s.Mode ?? "").ToUpperInvariant();
        if (m == "MSK144" || m == "JT65" || m == "Q65" && s.FreqKHz < 400000) return;   // meteor scatter ed EME
        var a = resolve(s.Tx, s.TxGrid); var b = resolve(ClusterParser.SkimmerBase(s.Rx), s.RxGrid);
        if (!a.ok || !b.ok) return;
        double km = Geo.DistKm(a.pos, b.pos);
        if (km < 30 || km > 3000) return;
        var v = new VhfSpot { Time = s.Time, Tx = s.Tx, Rx = s.Rx, Band = s.Band, Mode = s.Mode, FreqKHz = s.FreqKHz, TxPos = a.pos, RxPos = b.pos, Km = km };
        lock (_lock)
        {
            _vhf.Add(v);
            var old = DateTime.UtcNow.AddMinutes(-60);
            _vhf.RemoveAll(x => x.Time < old);
            if (_vhf.Count > 3000) _vhf.RemoveRange(0, _vhf.Count - 3000);
        }
        Version++;
    }

    public List<VhfSpot> VhfSpots(int minutes)
    {
        var old = DateTime.UtcNow.AddMinutes(-minutes);
        lock (_lock) return _vhf.Where(x => x.Time >= old).ToList();
    }
}
