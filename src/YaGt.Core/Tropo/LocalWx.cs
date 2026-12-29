// Ripreso da LIVETROPOVHF (IC8TEM, GPLv3) per gli strati tropo di YA-GT: idea di IC8FAX.
using System.Globalization;
using System.Text.Json;

namespace YaGt.Core.Tropo;

/// <summary>
/// 1.6.0 — Un punto del meteo approfondito: bassi strati da un modello fine (temperatura a 2, 80, 120, 180 m, rugiada,
/// vento, temperatura della superficie) e, agli estremi, l'osservazione METAR dell'aeroporto più vicino.
/// </summary>
public sealed class LocalPoint
{
    public LatLon Pos;
    public bool End;                       // estremo della tratta (stazione)
    public double Elev = double.NaN;       // quota del suolo del modello (m)
    public bool Sea => !double.IsNaN(Elev) && Elev <= 5;
    public double T2 = double.NaN, Td2 = double.NaN, T80 = double.NaN, T120 = double.NaN, T180 = double.NaN;
    public double Wind10 = double.NaN, Tsurf = double.NaN, Ps = double.NaN;
    public string Model = "";
    public string Metar = "";              // es. "LIRN 18:20, 11 °C / 6 °C"
    public double MetarKm = double.NaN;
    // calcolati
    public double TopZ = double.NaN, TTop = double.NaN, DT = double.NaN, DNdh = double.NaN, Deficit, LambdaMax;
    /// <summary>Aria più calda in alto che al suolo di almeno 1 K nei primi 80–180 m: inversione al suolo.</summary>
    public bool Inversion => !double.IsNaN(DT) && DT >= 1;
    /// <summary>Aria a 2 m meno superficie del mare (°C); negativo = mare più caldo, aria che si rimescola.</summary>
    public double Astd => Sea && !double.IsNaN(Tsurf) && !double.IsNaN(T2) ? T2 - Tsurf : double.NaN;

    /// <summary>
    /// Gradiente di N fra 2 m e il livello più alto disponibile, con umidità specifica costante (l'aria fredda al suolo
    /// tiene la stessa acqua di quella sopra: ipotesi prudente, la rugiada che si deposita lo renderebbe più forte).
    /// </summary>
    public void Derive()
    {
        if (double.IsNaN(T2) || double.IsNaN(Td2)) return;
        double z = !double.IsNaN(T180) ? 180 : !double.IsNaN(T120) ? 120 : !double.IsNaN(T80) ? 80 : double.NaN;
        if (double.IsNaN(z)) return;
        double tt = z == 180 ? T180 : z == 120 ? T120 : T80;
        double p2 = !double.IsNaN(Ps) ? Ps : 1013.25 * Math.Exp(-Math.Max(0, double.IsNaN(Elev) ? 0 : Elev) / 8434);
        double tm = (T2 + tt) / 2 + 273.15;
        double pt = p2 * Math.Exp(-(z - 2) * 9.80665 / (287.05 * tm));
        double e2 = Refractivity.Es(Td2, p2);
        double w = 0.622 * e2 / Math.Max(1, p2 - e2);
        double et = w * pt / (0.622 + w);
        double N(double p, double tC, double e) { double tk = tC + 273.15; return 77.6 / tk * (p + 4810 * e / tk); }
        double n2 = N(p2, T2, e2), nt = N(pt, tt, et);
        TopZ = z; TTop = tt; DT = tt - T2;
        DNdh = (nt - n2) / (z - 2) * 1000;
        double dm = DNdh + 157;
        Deficit = dm < 0 ? -dm * (z - 2) / 1000 : 0;
        LambdaMax = Refractivity.Kerr(Deficit, z);
    }
}

/// <summary>
/// 1.6.0 — Meteo approfondito lungo una tratta: pochi punti (gli estremi e qualche punto intermedio) chiesti a Open-Meteo
/// con i modelli a maglia fine, dal più fine al più largo: AROME HD di Météo-France (1,3 km, Francia e Corsica),
/// ICON-2I di ItaliaMeteo-ARPAE (2,2 km, Italia), ICON-EU del DWD (7 km, Europa). Agli estremi si usa anche il METAR
/// dell'aeroporto più vicino (aviationweather.gov, NOAA), se entro 40 km, con meno di 200 m di dislivello e solo per
/// previsioni a ±2 ore da adesso: la temperatura e la rugiada osservate sostituiscono quelle del modello a 2 m.
/// </summary>
public sealed class LocalWx
{
    public List<LocalPoint> Pts = new();
    public LocalPoint Tx => Pts.Count > 0 ? Pts[0] : null;
    public LocalPoint Rx => Pts.Count > 1 ? Pts[Pts.Count - 1] : null;
    public string Models = "";
    public string Error = "";
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    static readonly string[] ModelOrder = { "meteofrance_arome_france_hd", "italia_meteo_arpae_icon_2i", "icon_eu" };
    public static string ModelName(string m) => m switch
    {
        "meteofrance_arome_france_hd" => "AROME HD",
        "italia_meteo_arpae_icon_2i" => "ICON-2I",
        "icon_eu" => "ICON-EU",
        _ => m
    };

    /// <summary>Mare lungo la tratta: media dello scarto aria−mare dei punti sul mare (NaN se nessuno).</summary>
    public double SeaAstd
    {
        get
        {
            var v = Pts.Select(p => p.Astd).Where(x => !double.IsNaN(x)).ToList();
            return v.Count > 0 ? v.Average() : double.NaN;
        }
    }
    public double SeaTsurf => Pts.Where(p => !double.IsNaN(p.Astd)).Select(p => p.Tsurf).DefaultIfEmpty(double.NaN).Average();
    public double SeaT2 => Pts.Where(p => !double.IsNaN(p.Astd)).Select(p => p.T2).DefaultIfEmpty(double.NaN).Average();

    // cache: stessa tratta e stessa ora per 30 minuti
    static readonly Dictionary<string, (DateTime at, LocalWx wx)> _cache = new();

    public static async Task<LocalWx> FetchAsync(HttpClient http, LatLon a, LatLon b, DateTime utc, CancellationToken ct)
    {
        var wx = new LocalWx();
        double d = Geo.DistKm(a, b);
        int n = d < 60 ? 2 : d < 200 ? 4 : 6;
        var pts = Geo.GreatCircle(a, b, n - 1);
        string key = string.Join(";", pts.Select(p => p.Lat.ToString("0.00", Ci) + "," + p.Lon.ToString("0.00", Ci))) + "@" + utc.ToString("yyyyMMddHH", Ci);
        lock (_cache)
            if (_cache.TryGetValue(key, out var c) && (DateTime.UtcNow - c.at).TotalMinutes < 30) return c.wx;
        for (int i = 0; i < pts.Count; i++) wx.Pts.Add(new LocalPoint { Pos = pts[i], End = i == 0 || i == pts.Count - 1 });
        var used = new List<string>();
        foreach (var m in ModelOrder)
        {
            var need = wx.Pts.Where(x => double.IsNaN(x.T2)).ToList();
            if (need.Count == 0) break;
            try
            {
                int got = await FromModel(http, m, need, utc, ct);
                if (got > 0) used.Add(ModelName(m) + (got < wx.Pts.Count ? $" ({got} punti)" : ""));
                CalcLog.W($"meteo approfondito: {ModelName(m)} ha dato {got} punti su {need.Count}");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { CalcLog.W($"meteo approfondito: {ModelName(m)} non disponibile ({ex.Message})"); }
        }
        wx.Models = string.Join(", ", used);
        if (Math.Abs((utc - DateTime.UtcNow).TotalHours) <= 2)
            foreach (var ep in wx.Pts.Where(x => x.End))
            {
                try { await ApplyMetar(http, ep, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex) { CalcLog.W($"METAR vicino a {ep.Pos.Lat:0.00}, {ep.Pos.Lon:0.00}: non disponibile ({ex.Message})"); }
            }
        foreach (var lp in wx.Pts) lp.Derive();
        if (wx.Pts.All(x => double.IsNaN(x.T2))) wx.Error = "nessun modello fine ha risposto";
        lock (_cache) _cache[key] = (DateTime.UtcNow, wx);
        return wx;
    }

    static async Task<int> FromModel(HttpClient http, string model, List<LocalPoint> pts, DateTime utc, CancellationToken ct)
    {
        var vars = new List<string> { "temperature_2m", "dew_point_2m", "temperature_80m", "temperature_120m", "temperature_180m", "wind_speed_10m", "surface_temperature", "surface_pressure" };
        string lat = string.Join(",", pts.Select(p => p.Pos.Lat.ToString("0.####", Ci)));
        string lon = string.Join(",", pts.Select(p => p.Pos.Lon.ToString("0.####", Ci)));
        string day0 = utc.AddHours(-1).ToString("yyyy-MM-dd'T'HH':00'", Ci), day1 = utc.AddHours(1).ToString("yyyy-MM-dd'T'HH':00'", Ci);
        string json = null;
        for (int attempt = 0; attempt < 6 && json == null; attempt++)
        {
            string url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&hourly={string.Join(",", vars)}&models={model}" +
                         $"&start_hour={day0}&end_hour={day1}&wind_speed_unit=ms&timezone=GMT";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(40));
            using var resp = await http.GetAsync(url, cts.Token);
            if ((int)resp.StatusCode == 400)
            {
                string body = ""; try { body = await Compat.ReadString(resp.Content, ct); } catch { }
                var bad = vars.FirstOrDefault(v => body.Contains(v) && v != "temperature_2m" && v != "dew_point_2m");
                if (bad == null) throw new HttpRequestException("richiesta rifiutata (400)");
                vars.Remove(bad); continue;
            }
            if ((int)resp.StatusCode == 429) throw new HttpRequestException("limite di Open-Meteo (429)");
            resp.EnsureSuccessStatusCode();
            json = await Compat.ReadString(resp.Content, ct);
        }
        if (json == null) return 0;
        using var doc = JsonDocument.Parse(json);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : new List<JsonElement> { doc.RootElement };
        int got = 0;
        for (int k = 0; k < items.Count && k < pts.Count; k++)
        {
            var it = items[k]; var p = pts[k];
            if (!it.TryGetProperty("hourly", out var h) || !h.TryGetProperty("time", out var times)) continue;
            int best = -1; double bd = double.MaxValue, i = 0;
            foreach (var t in times.EnumerateArray())
            {
                if (DateTime.TryParse(t.GetString(), Ci, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var tt))
                {
                    double dd = Math.Abs((tt - utc).TotalMinutes);
                    if (dd < bd) { bd = dd; best = (int)i; }
                }
                i++;
            }
            if (best < 0 || bd > 90) continue;
            double V(string name)
            {
                if (!h.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array) return double.NaN;
                int j = 0;
                foreach (var x in arr.EnumerateArray()) { if (j++ == best) return x.ValueKind == JsonValueKind.Number ? x.GetDouble() : double.NaN; }
                return double.NaN;
            }
            double t2 = V("temperature_2m"), td = V("dew_point_2m");
            if (double.IsNaN(t2) || double.IsNaN(td)) continue;
            p.T2 = t2; p.Td2 = td; p.T80 = V("temperature_80m"); p.T120 = V("temperature_120m"); p.T180 = V("temperature_180m");
            p.Wind10 = V("wind_speed_10m"); p.Tsurf = V("surface_temperature"); p.Ps = V("surface_pressure");
            if (it.TryGetProperty("elevation", out var el) && el.ValueKind == JsonValueKind.Number) p.Elev = el.GetDouble();
            p.Model = ModelName(model);
            got++;
        }
        return got;
    }

    static async Task ApplyMetar(HttpClient http, LocalPoint p, CancellationToken ct)
    {
        double la = p.Pos.Lat, lo = p.Pos.Lon;
        string url = "https://aviationweather.gov/api/data/metar?format=json&bbox=" +
                     string.Join(",", new[] { la - 0.4, lo - 0.55, la + 0.4, lo + 0.55 }.Select(x => x.ToString("0.00", Ci)));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        using var resp = await http.GetAsync(url, cts.Token);
        if ((int)resp.StatusCode == 204) return;
        resp.EnsureSuccessStatusCode();
        var json = await Compat.ReadString(resp.Content, ct);
        if (string.IsNullOrWhiteSpace(json)) return;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return;
        double D(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
        string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        JsonElement? pick = null; double bestKm = 40;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            double elat = D(e, "lat"), elon = D(e, "lon"), t = D(e, "temp"), td = D(e, "dewp"), obs = D(e, "obsTime");
            if (double.IsNaN(elat) || double.IsNaN(t) || double.IsNaN(td)) continue;
            if (!double.IsNaN(obs) && (DateTime.UtcNow - DateTimeOffset.FromUnixTimeSeconds((long)obs).UtcDateTime).TotalMinutes > 120) continue;
            double km = Geo.DistKm(p.Pos, new LatLon(elat, elon));
            double el = D(e, "elev");
            if (!double.IsNaN(p.Elev) && !double.IsNaN(el) && !p.Sea && Math.Abs(el - p.Elev) > 200) continue;
            if (km < bestKm) { bestKm = km; pick = e; }
        }
        if (pick == null) return;
        var m = pick.Value;
        double mt = D(m, "temp"), mtd = D(m, "dewp"), mel = D(m, "elev"), mobs = D(m, "obsTime");
        // dislivello fra aeroporto e punto: −6,5 K/km per la temperatura, −2 K/km per la rugiada
        double dz = !double.IsNaN(mel) && !double.IsNaN(p.Elev) ? Math.Max(0, p.Elev) - mel : 0;
        double t2 = mt - 0.0065 * dz, td2 = Math.Min(t2, mtd - 0.002 * dz);
        string when = double.IsNaN(mobs) ? "" : DateTimeOffset.FromUnixTimeSeconds((long)mobs).UtcDateTime.ToString("HH:mm", Ci) + " UTC, ";
        p.Metar = $"{S(m, "icaoId")} {when}{mt:0} °C / {mtd:0} °C";
        p.MetarKm = bestKm;
        CalcLog.W($"METAR {S(m, "icaoId")} a {bestKm:0} km: {mt:0.0} °C, rugiada {mtd:0.0} °C (modello {p.Model} {p.T2:0.0} / {p.Td2:0.0} °C) → al suolo della stazione {t2:0.0} / {td2:0.0} °C");
        p.T2 = t2; p.Td2 = td2;
        if (double.IsNaN(p.Wind10)) { double kt = D(m, "wspd"); if (!double.IsNaN(kt)) p.Wind10 = kt * 0.5144; }
    }
}
