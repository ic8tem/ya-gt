// Ripreso da LIVETROPOVHF (IC8TEM, GPLv3) per gli strati tropo di YA-GT: idea di IC8FAX.
using System.IO.Compression;

namespace YaGt.Core.Tropo;

/// <summary>
/// 1.7.1 — Terreno TINITALY 1.1 (INGV, Tarquini et al.; licenza CC BY 4.0), solo Italia, celle di 10 m.
/// Tessere GeoTIFF a virgola mobile, UTM fuso 32 WGS 84, 50 × 50 km, scaricate da https://tinitaly.pi.ingv.it/
/// (zip da 20–90 MB) e tenute in Dati/TINITALY già decodificate (.q16, quote intere in metri).
/// Nomi delle tessere: «w» + nord in decine di km (3 cifre) + est in decine di km (2 cifre) fino a 1000 km di est,
/// «e» + nord + (est − 1000 km) in decine di km oltre: w45090 = est 900–950 km, nord 4500–4550 km (Capri); e45010 = est 1100–1150 km.
/// Si usa solo entro <see cref="NearKm"/> dalle stazioni della tratta, dove conta l'orizzonte; altrove resta Copernicus.
/// Confronto da Capri (dicembre 2026): Copernicus segue TINITALY entro 0,2° di orizzonte medio, SRTM sbaglia di 1,8°.
/// </summary>
public sealed class Tinitaly
{
    public static bool Use = true;
    public static double NearKm = 60;
    public const string SourceName = "TINITALY 1.1 (INGV)";
    public static string Folder { get { var d = Path.Combine(Settings.DataDir, "TINITALY"); try { Directory.CreateDirectory(d); } catch { } return d; } }

    readonly HttpClient _http;
    readonly Dictionary<string, Srtm.Grid> _tiles = new();
    readonly LinkedList<string> _lru = new();
    readonly HashSet<string> _missing = new();
    const int MaxTiles = 6;
    public Action<string> Progress;
    public int Downloaded;

    public Tinitaly(HttpClient http) { _http = http; }

    /// <summary>Riquadro grossolano dell'Italia (con un margine): fuori si evita qualunque richiesta.</summary>
    public static bool InItaly(double lat, double lon) => lat >= 35.3 && lat <= 47.2 && lon >= 6.4 && lon <= 18.7;

    // ---- UTM (trasversa di Mercatore, serie di Krüger), ellissoide WGS 84, fuso 32 (meridiano centrale 9° E)
    public static (double E, double N) Utm32(double lat, double lon)
    {
        const double a = 6378137.0, f = 1 / 298.257223563, k0 = 0.9996, lon0 = 9.0;
        double n = f / (2 - f), A = a / (1 + n) * (1 + n * n / 4 + n * n * n * n / 64);
        double a1 = n / 2 - 2 * n * n / 3 + 5 * n * n * n / 16, a2 = 13 * n * n / 48 - 3 * n * n * n / 5, a3 = 61 * n * n * n / 240;
        double phi = lat * Math.PI / 180, lam = (lon - lon0) * Math.PI / 180;
        double e2 = 2 * Math.Sqrt(n) / (1 + n);
        double t = Math.Sinh(Atanh(Math.Sin(phi)) - e2 * Atanh(e2 * Math.Sin(phi)));
        double xi = Math.Atan2(t, Math.Cos(lam)), eta = Atanh(Math.Sin(lam) / Math.Sqrt(1 + t * t));
        double x = eta + a1 * Math.Cos(2 * xi) * Math.Sinh(2 * eta) + a2 * Math.Cos(4 * xi) * Math.Sinh(4 * eta) + a3 * Math.Cos(6 * xi) * Math.Sinh(6 * eta);
        double y = xi + a1 * Math.Sin(2 * xi) * Math.Cosh(2 * eta) + a2 * Math.Sin(4 * xi) * Math.Cosh(4 * eta) + a3 * Math.Sin(6 * xi) * Math.Cosh(6 * eta);
        return (500000 + k0 * A * x, k0 * A * y);
    }
    static double Atanh(double x) => 0.5 * Math.Log((1 + x) / (1 - x));

    public static string TileName(double E, double N)
    {
        int ek = (int)Math.Floor(E / 50000) * 50, nk = (int)Math.Floor(N / 50000) * 50;   // km
        if (ek < 0 || nk < 0) return null;
        string ns = (nk / 10).ToString("000");
        if (ek < 1000) return "w" + ns + (ek / 10).ToString("00");
        if (ek == 1000) return "w" + ns + "10";
        return "e" + ns + ((ek - 1000) / 10).ToString("00");
    }

    async Task<Srtm.Grid> Tile(string name, CancellationToken ct)
    {
        if (_tiles.TryGetValue(name, out var t)) { _lru.Remove(name); _lru.AddFirst(name); return t; }
        if (_missing.Contains(name)) return null;
        var q16 = Path.Combine(Folder, name + ".q16"); var none = Path.Combine(Folder, name + ".assente");
        if (File.Exists(none)) { _missing.Add(name); return null; }
        Srtm.Grid g = null;
        if (File.Exists(q16)) { try { g = Srtm.OpenQ16File(q16, SourceName); } catch { try { File.Delete(q16); } catch { } } }
        if (g == null)
        {
            var url = $"https://tinitaly.pi.ingv.it/data_1.1/{name}_s10/{name}_s10.zip";
            try
            {
                Progress?.Invoke($"terreno: scarico la tessera TINITALY {name} (20–90 MB, una volta sola)…");
                using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                if ((int)resp.StatusCode == 404)
                {
                    try { File.WriteAllText(none, "tessera TINITALY inesistente (mare o fuori Italia)"); } catch { }
                    CalcLog.W($"terreno: tessera TINITALY {name} inesistente, resta Copernicus"); _missing.Add(name); return null;
                }
                if (!resp.IsSuccessStatusCode) { CalcLog.W($"terreno: TINITALY {name} HTTP {(int)resp.StatusCode}, resta Copernicus"); _missing.Add(name); return null; }
                var zip = Path.Combine(Folder, name + ".zip.part");
                using (var fs = File.Create(zip)) await (await resp.Content.ReadAsStreamAsync()).CopyToAsync(fs, 1 << 20, ct);
                byte[] tif;
                using (var za = ZipFile.OpenRead(zip))
                {
                    var e = za.Entries.FirstOrDefault(x => x.FullName.EndsWith(".tif", StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException("nessun GeoTIFF nello zip");
                    using var s = e.Open(); using var ms = new MemoryStream((int)e.Length); await s.CopyToAsync(ms, 1 << 20, ct); tif = ms.ToArray();
                }
                try { File.Delete(zip); } catch { }
                var dec = await Task.Run(() => Srtm.ReadGeoTiffPublic(tif), ct);
                tif = null;
                await Task.Run(() => Srtm.WriteQ16File(q16, dec), ct);
                g = Srtm.OpenQ16File(q16, SourceName);
                Downloaded++;
                CalcLog.W($"terreno: TINITALY {name} scaricata e decodificata ({g.W}×{g.H} celle da {g.Dx:0} m)");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { CalcLog.W($"terreno: TINITALY {name} non disponibile ({ex.Message}), resta Copernicus"); _missing.Add(name); return null; }
        }
        _tiles[name] = g; _lru.AddFirst(name);
        while (_lru.Count > MaxTiles) { var old = _lru.Last.Value; _lru.RemoveLast(); if (_tiles.TryGetValue(old, out var og)) og.Dispose(); _tiles.Remove(old); }
        return g;
    }

    /// <summary>Quota TINITALY (bilineare) o NaN se la cella manca (nessun dato, mare, fuori tessera).</summary>
    static double Sample(Srtm.Grid g, double E, double N)
    {
        double fx = (E - g.Lon0) / g.Dx, fy = (g.Lat0 - N) / g.Dy;
        if (fx < 0 || fy < 0 || fx > g.W - 1 || fy > g.H - 1) return double.NaN;
        int x0 = Math.Min(g.W - 2, (int)fx), y0 = Math.Min(g.H - 2, (int)fy);
        double tx = fx - x0, ty = fy - y0;
        short a = g.Get(y0 * g.W + x0), b = g.Get(y0 * g.W + x0 + 1), c = g.Get((y0 + 1) * g.W + x0), d = g.Get((y0 + 1) * g.W + x0 + 1);
        if (a == short.MinValue || b == short.MinValue || c == short.MinValue || d == short.MinValue) return double.NaN;
        return a * (1 - tx) * (1 - ty) + b * tx * (1 - ty) + c * (1 - tx) * ty + d * tx * ty;
    }

    /// <summary>
    /// Sostituisce con TINITALY le quote dei punti in Italia entro NearKm da uno dei punti «vicino».
    /// Restituisce quanti punti sono stati sostituiti.
    /// </summary>
    public async Task<int> Refine(IList<LatLon> pts, double[] h, IList<LatLon> near, CancellationToken ct)
    {
        if (!Use || near == null || near.Count == 0) return 0;
        var groups = new Dictionary<string, List<(int i, double E, double N)>>();
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (!InItaly(p.Lat, p.Lon) || !near.Any(q => Geo.DistKm(p, q) <= NearKm)) continue;
            var (E, N) = Utm32(p.Lat, p.Lon);
            var name = TileName(E, N); if (name == null) continue;
            if (!groups.TryGetValue(name, out var l)) groups[name] = l = new List<(int, double, double)>();
            l.Add((i, E, N));
        }
        int n = 0;
        foreach (var gr in groups)
        {
            ct.ThrowIfCancellationRequested();
            var g = await Tile(gr.Key, ct);
            if (g == null) continue;
            foreach (var (i, E, N) in gr.Value) { var v = Sample(g, E, N); if (!double.IsNaN(v)) { h[i] = Math.Max(0, v); n++; } }
        }
        return n;
    }
}
