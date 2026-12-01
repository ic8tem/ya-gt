// Previsione di propagazione HF per la stazione cliccata (linguetta sperimentale), sul motore VOACAP portato
// da DVOACAP: tabella 24 ore × bande per via corta e via lunga, con l'indice solare del giorno (eSSN di KC2G) e
// una correzione presa dagli spot dell'ultima ora ("previsto contro ascoltato").
using System.Globalization;
using System.Text.Json;
using YaGt.Core.Prop;

namespace YaGt.Core;

/// <summary>Parametri della previsione (si salvano nelle impostazioni).</summary>
public sealed class PropSettings
{
    public static readonly string[] Modes = { "FT8", "FT4", "CW", "SSB" };
    /// <summary>SNR richiesto in 2500 Hz, come lo riporta WSJT-X.</summary>
    public static readonly double[] ModeSnr = { -21, -17, -15, 3 };
    /// <summary>Rumore artificiale a 3 MHz (-dBW in 1 Hz) secondo VOACAP.</summary>
    public static readonly double[] NoiseValues = { 140.4, 144.7, 150.0, 163.6 };
    public static readonly string[] NoiseNames = { "Industriale", "Residenziale", "Rurale", "Isolato" };

    public int Mode;
    public double ReqSnr = -21;
    public double PowerW = 100;
    public int Noise = 1;
    public double MinAngleDeg = 3;
    public bool Reverse;          // false = io trasmetto, lui riceve; true = lui trasmette, io ricevo
    public bool LongPath;
    public string SsnMode = "auto"; // auto o manual
    public double SsnManual = 100;
    public string AntFile = "";
    public bool AntRotating = true;
    public double AntBearing;
    public bool Nowcast = true;

    public void Load(Settings s)
    {
        Mode = Math.Max(0, Math.Min(Modes.Length - 1, s.GetInt("prop_mode", 0)));
        ReqSnr = s.GetDouble("prop_req_snr", ModeSnr[Mode]);
        PowerW = Math.Max(0.1, s.GetDouble("prop_power", 100));
        Noise = Math.Max(0, Math.Min(NoiseValues.Length - 1, s.GetInt("prop_noise", 1)));
        MinAngleDeg = s.GetDouble("prop_min_angle", 3);
        Reverse = s.GetBool("prop_reverse", false);
        LongPath = s.GetBool("prop_lp", false);
        SsnMode = s.Get("prop_ssn_mode", "auto");
        SsnManual = s.GetDouble("prop_ssn", 100);
        AntFile = s.Get("prop_ant", "");
        AntRotating = s.GetBool("prop_ant_rot", true);
        AntBearing = s.GetDouble("prop_ant_bearing", 0);
        Nowcast = s.GetBool("prop_nowcast", true);
    }

    public void Save(Settings s)
    {
        s.SetInt("prop_mode", Mode); s.SetDouble("prop_req_snr", ReqSnr); s.SetDouble("prop_power", PowerW);
        s.SetInt("prop_noise", Noise); s.SetDouble("prop_min_angle", MinAngleDeg); s.SetBool("prop_reverse", Reverse);
        s.SetBool("prop_lp", LongPath); s.Set("prop_ssn_mode", SsnMode); s.SetDouble("prop_ssn", SsnManual);
        s.Set("prop_ant", AntFile); s.SetBool("prop_ant_rot", AntRotating); s.SetDouble("prop_ant_bearing", AntBearing);
        s.SetBool("prop_nowcast", Nowcast);
    }

    public PropSettings Clone() => (PropSettings)MemberwiseClone();
}

/// <summary>Indici solari e geomagnetici del giorno: eSSN di KC2G (o SSN mensile previsto dal NOAA) e Kp.</summary>
public sealed class SpaceWeather
{
    public double? Ssn;
    public string SsnSource = "";
    public DateTime SsnTime;
    public double? Kp;
    public DateTime KpTime;
    public DateTime Loaded = DateTime.MinValue;
    public string Status = "";

    public async Task LoadAsync(HttpClient http, CancellationToken ct)
    {
        var errs = new List<string>();
        double? ssn = null; string src = ""; DateTime when = default;
        try
        {
            var js = await Compat.ReadString((await http.GetAsync("https://prop.kc2g.com/api/essn.json?days=1", ct)).EnsureSuccessStatusCode().Content, ct);
            if (ParseKc2gEssn(js, out var v, out var t)) { ssn = v; when = t; src = "eSSN KC2G"; }
            else errs.Add("KC2G eSSN: ?");
        }
        catch (Exception ex) { errs.Add("KC2G eSSN: " + ex.Message); }
        if (ssn == null)
        {
            try
            {
                var js = await Compat.ReadString((await http.GetAsync("https://services.swpc.noaa.gov/json/solar-cycle/predicted-solar-cycle.json", ct)).EnsureSuccessStatusCode().Content, ct);
                if (ParseNoaaPredicted(js, DateTime.UtcNow, out var v)) { ssn = v; when = DateTime.UtcNow; src = "SSN NOAA"; }
            }
            catch (Exception ex) { errs.Add("NOAA SSN: " + ex.Message); }
        }
        double? kp = null; DateTime kpt = default;
        try
        {
            var js = await Compat.ReadString((await http.GetAsync("https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json", ct)).EnsureSuccessStatusCode().Content, ct);
            if (ParseKp(js, out var v, out var t)) { kp = v; kpt = t; }
        }
        catch (Exception ex) { errs.Add("Kp: " + ex.Message); }
        if (ssn != null) { Ssn = ssn; SsnSource = src; SsnTime = when; }
        if (kp != null) { Kp = kp; KpTime = kpt; }
        Loaded = DateTime.UtcNow;
        Status = string.Join(" · ", errs);
    }

    static bool TryNum(JsonElement e, out double v)
    {
        v = 0;
        if (e.ValueKind == JsonValueKind.Number) { v = e.GetDouble(); return true; }
        if (e.ValueKind == JsonValueKind.String) return double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        return false;
    }

    static DateTime ToTime(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number)
        {
            double s = e.GetDouble();
            if (s > 1e11) s /= 1000;   // millisecondi
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(s);
        }
        if (e.ValueKind == JsonValueKind.String &&
            DateTime.TryParse(e.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)) return d;
        return DateTime.MinValue;
    }

    /// <summary>
    /// eSSN di prop.kc2g.com: si cercano gli oggetti con un campo "ssn" (preferendo la serie "24h") e si prende il più recente.
    /// </summary>
    public static bool ParseKc2gEssn(string json, out double ssn, out DateTime when)
    {
        ssn = 0; when = DateTime.MinValue;
        using var doc = JsonDocument.Parse(json);
        var found = new List<(double, DateTime, int)>();
        void Walk(JsonElement e, int pri)
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("ssn", out var s) && TryNum(s, out var v))
                {
                    var t = DateTime.MinValue;
                    foreach (var k in new[] { "ts", "time", "timestamp", "date" })
                        if (e.TryGetProperty(k, out var tt)) { t = ToTime(tt); break; }
                    found.Add((v, t, pri));
                }
                foreach (var p in e.EnumerateObject()) Walk(p.Value, p.Name.Contains("24") ? 2 : pri);
            }
            else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x, pri);
        }
        Walk(doc.RootElement, 1);
        if (found.Count == 0) return false;
        int best = found.Max(f => f.Item3);
        var pick = found.Where(f => f.Item3 == best).OrderBy(f => f.Item2).Last();
        ssn = pick.Item1; when = pick.Item2;
        return ssn >= 0 && ssn < 500;
    }

    /// <summary>SSN mensile previsto (NOAA SWPC): voce "time-tag" = "AAAA-MM", campo "predicted_ssn".</summary>
    public static bool ParseNoaaPredicted(string json, DateTime now, out double ssn)
    {
        ssn = 0;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return false;
        string key = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        foreach (var e in doc.RootElement.EnumerateArray())
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("time-tag", out var t) && t.GetString() == key &&
                e.TryGetProperty("predicted_ssn", out var v) && TryNum(v, out ssn)) return true;
        return false;
    }

    /// <summary>Kp planetario del NOAA: righe [tempo, Kp, ...] con intestazione, oppure oggetti con "Kp"/"kp_index".</summary>
    public static bool ParseKp(string json, out double kp, out DateTime when)
    {
        kp = 0; when = DateTime.MinValue;
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return false;
        bool ok = false;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2 && TryNum(e[1], out var v)) { kp = v; when = ToTime(e[0]); ok = true; }
            else if (e.ValueKind == JsonValueKind.Object)
            {
                foreach (var k in new[] { "Kp", "kp", "kp_index", "estimated_kp" })
                    if (e.TryGetProperty(k, out var x) && TryNum(x, out var v2))
                    {
                        kp = v2; ok = true;
                        if (e.TryGetProperty("time_tag", out var tt)) when = ToTime(tt);
                        break;
                    }
            }
        }
        return ok;
    }
}

public sealed class PropCell
{
    public double Rel, Snr, Snr10, Snr90, MufDay, Elev, Corr;
    public string ModeName = "";
    public bool Valid;
}

/// <summary>Confronto per banda tra la previsione e gli spot dell'ultima ora.</summary>
public sealed class BandCheck
{
    public string Band = "";
    public int Spots, WithSnr, HeardWhenClosed;
    public double Delta;        // ascoltato - previsto, dB, media pesata
    public double Corr;         // correzione applicata (Delta ridotto verso zero)
}

public sealed class PropTable
{
    public static readonly string[] BandNames = { "160m", "80m", "60m", "40m", "30m", "20m", "17m", "15m", "12m", "10m" };
    public static readonly double[] BandMHz = { 1.84, 3.573, 5.357, 7.074, 10.136, 14.074, 18.1, 21.074, 24.915, 28.074 };

    public string Call = "";
    public LatLon From, To;
    public bool LongPath, Reverse;
    public int Month;
    public double Ssn;
    public string SsnSource = "";
    public double? Kp;
    public double DistKm, Az;
    public string AntName = "";
    public PropSettings Set;
    public readonly PropCell[,] Cells = new PropCell[24, BandMHz.Length];
    public readonly double[] Muf = new double[24];
    public readonly double[] MaxMagLat = new double[24];
    public Dictionary<string, BandCheck> Checks = new Dictionary<string, BandCheck>();
    public DateTime Computed;
    public string Error = "";

    /// <summary>Indice della banda migliore per l'ora (REL più alta; a parità l'SNR), -1 se nessuna supera il 10%.</summary>
    public int Best(int hour)
    {
        int b = -1;
        for (int i = 0; i < BandMHz.Length; i++)
        {
            var c = Cells[hour, i];
            if (c == null || !c.Valid || c.Rel < 0.1) continue;
            if (b < 0 || c.Rel > Cells[hour, b].Rel + 0.02 || Math.Abs(c.Rel - Cells[hour, b].Rel) <= 0.02 && c.Snr > Cells[hour, b].Snr) b = i;
        }
        return b;
    }
}

public static class PropForecast
{
    /// <summary>10·log10(2500): da SNR in 1 Hz (VOACAP) a SNR in 2500 Hz (WSJT-X).</summary>
    public const double Bw2500 = 33.98;

    static VoaAntennaFile _ant;
    static string _antKey = "";

    public static VoaAntennaFile Antenna(PropSettings s, out string err)
    {
        err = "";
        if (string.IsNullOrWhiteSpace(s.AntFile)) return null;
        string key = s.AntFile + "|" + (File.Exists(s.AntFile) ? File.GetLastWriteTimeUtc(s.AntFile).Ticks : 0);
        try
        {
            if (key != _antKey) { _ant = VoaAntennaFile.Load(s.AntFile); _antKey = key; }
            _ant.Rotating = s.AntRotating;
            _ant.BearingDeg = s.AntBearing;
            return _ant;
        }
        catch (Exception ex) { err = ex.Message; _antKey = ""; _ant = null; return null; }
    }

    static VoacapEngine Engine(PropSettings s, double ssn, int month, VoaAntennaFile ant, bool myAntOnTx)
    {
        var e = new VoacapEngine();
        e.Pm.Ssn = Math.Max(0, Math.Min(300, ssn));
        e.Pm.Month = month;
        e.Pm.TxPower = s.PowerW;
        e.Pm.MinAngle = s.MinAngleDeg * V.RinD;
        e.Pm.ManMadeNoiseAt3MHz = PropSettings.NoiseValues[s.Noise];
        e.Pm.RequiredSnr = s.ReqSnr + Bw2500;
        e.Pm.RequiredReliability = 0.9;
        if (ant != null)
        {
            var farm = myAntOnTx ? e.TxAnts : e.RxAnts;
            farm.Ants.Add((0, 1000, ant));
        }
        return e;
    }

    static PropCell Cell(VoacapEngine e, Prediction p) => new PropCell
    {
        Valid = p.Sig.Snr10 > 0 || p.Sig.Reliability > 0,
        Rel = p.Sig.Reliability,
        Snr = p.Sig.Snr_dB - Bw2500,
        Snr10 = p.Sig.Snr10, Snr90 = p.Sig.Snr90,
        MufDay = p.Sig.MufDay,
        Elev = p.TxElevation * V.DinR,
        ModeName = e.GetModeName(p),
    };

    /// <summary>Affidabilità ricalcolata dopo aver spostato l'SNR mediano di "corr" dB (stessa formula di VOACAP).</summary>
    public static double RelWith(PropCell c, double corr, double reqSnr)
    {
        double snr = c.Snr + corr;
        double z = reqSnr - snr;
        double sd = (z <= 0 ? c.Snr10 : c.Snr90) / V.NORM_DECILE;
        if (sd <= 0) return z <= 0 ? 1 : 0;
        return 1 - V.CumulativeNormal(z / sd);
    }

    public static PropTable Compute(LatLon home, LatLon other, string call, PropSettings s, double ssn, string ssnSource, double? kp,
                                    DateTime nowUtc, IEnumerable<SpotItem> spots)
    {
        var t = new PropTable
        {
            Call = call, LongPath = s.LongPath, Reverse = s.Reverse, Month = nowUtc.Month, Ssn = ssn, SsnSource = ssnSource, Kp = kp, Set = s.Clone(),
            From = s.Reverse ? other : home, To = s.Reverse ? home : other, Computed = nowUtc,
        };
        t.DistKm = Geo.DistKm(home, other);
        t.Az = Geo.Azimuth(home, other);
        if (s.LongPath) { t.DistKm = 2 * Math.PI * Geo.EarthKm - t.DistKm; t.Az = (t.Az + 180) % 360; }
        var ant = Antenna(s, out var antErr);
        t.AntName = ant != null ? ant.Description : antErr != "" ? "⚠ " + antErr : "";
        var e = Engine(s, ssn, t.Month, ant, !s.Reverse);
        e.Pm.LongPath = s.LongPath;
        for (int h = 0; h < 24; h++)
        {
            e.Pm.TxLoc = GeoPoint.FromDeg(t.From.Lat, t.From.Lon);
            e.RxLoc = GeoPoint.FromDeg(t.To.Lat, t.To.Lon);
            e.UtcTime = h / 24.0;
            var fr = PropTable.BandMHz.Concat(new[] { 0.0 }).ToArray();
            e.Freqs = fr;
            e.Predict();
            for (int b = 0; b < PropTable.BandMHz.Length; b++) t.Cells[h, b] = Cell(e, e.Results[b]);
            t.Muf[h] = e.MufCalc.Muf;
            t.MaxMagLat[h] = e.ControlPoints.Max(c => Math.Abs(c.MagLat)) * V.DinR;
        }
        if (s.Nowcast && spots != null)
        {
            t.Checks = Nowcast(home, s, ssn, nowUtc, spots, ant);
            int nowH = nowUtc.Hour;
            for (int h = 0; h < 24; h++)
            {
                int dh = Math.Abs(h - nowH); dh = Math.Min(dh, 24 - dh);
                double decay = Math.Exp(-dh / 2.0);   // la correzione vale per le ore vicine all'adesso
                for (int b = 0; b < PropTable.BandMHz.Length; b++)
                    if (t.Checks.TryGetValue(PropTable.BandNames[b], out var c) && c.WithSnr > 0)
                    {
                        var cell = t.Cells[h, b];
                        cell.Corr = c.Corr * decay;
                        cell.Rel = RelWith(cell, cell.Corr, s.ReqSnr);
                        cell.Snr += cell.Corr;
                    }
            }
        }
        return t;
    }

    static bool WsjtMode(string m)
    {
        m = (m ?? "").ToUpperInvariant();
        return m == "FT8" || m == "FT4" || m.StartsWith("JT") || m == "Q65" || m == "FST4" || m == "MSK144" || m == "WSPR";
    }

    /// <summary>
    /// Spot dell'ultima ora contro la previsione per lo stesso percorso: chi mi sente (io trasmetto) e chi sento io (io ricevo).
    /// Gli SNR confrontabili sono quelli dei modi WSJT (2500 Hz); la potenza dell'altra stazione si suppone uguale alla mia.
    /// Peso degli spot: e^(-età/30 min); ogni differenza è limitata a ±20 dB. La correzione è la media pesata ridotta verso
    /// zero (come se ci fossero altri 3 spot in accordo col modello) e limitata a ±10 dB.
    /// </summary>
    public static Dictionary<string, BandCheck> Nowcast(LatLon home, PropSettings s, double ssn, DateTime nowUtc, IEnumerable<SpotItem> spots, VoaAntennaFile ant)
    {
        var res = PropTable.BandNames.ToDictionary(b => b, b => new BandCheck { Band = b });
        var list = spots.Where(x => x.HasPos && !x.PosApprox && (nowUtc - x.Time).TotalMinutes <= 60 && res.ContainsKey(x.Band))
                        .OrderByDescending(x => x.Time).Take(400).ToList();
        if (list.Count == 0) return res;
        var engTx = Engine(s, ssn, nowUtc.Month, ant, true);
        var engRx = Engine(s, ssn, nowUtc.Month, ant, false);
        var cache = new Dictionary<string, PropCell>();
        var sumW = new Dictionary<string, double>();
        var sumWD = new Dictionary<string, double>();
        foreach (var sp in list)
        {
            var bc = res[sp.Band];
            bc.Spots++;
            int bi = Array.IndexOf(PropTable.BandNames, sp.Band);
            bool iTx = sp.Dir == SpotDir.HeardMe;
            double hour = sp.Time.Hour + sp.Time.Minute / 60.0;
            string key = $"{bi}|{iTx}|{Math.Round(sp.Pos.Lat)}|{Math.Round(sp.Pos.Lon)}|{(int)Math.Round(hour)}";
            if (!cache.TryGetValue(key, out var cell))
            {
                var e = iTx ? engTx : engRx;
                var a = iTx ? home : sp.Pos;
                var b = iTx ? sp.Pos : home;
                e.Pm.LongPath = false;
                e.Pm.TxLoc = GeoPoint.FromDeg(a.Lat, a.Lon);
                e.RxLoc = GeoPoint.FromDeg(b.Lat, b.Lon);
                e.UtcTime = Math.Round(hour) / 24.0;
                e.Freqs = new[] { PropTable.BandMHz[bi] };
                try { e.Predict(); cell = Cell(e, e.Results[0]); } catch { cell = null; }
                cache[key] = cell;
            }
            if (cell == null) continue;
            if (cell.Rel < 0.1) bc.HeardWhenClosed++;
            if (!sp.Snr.HasValue || !WsjtMode(sp.Mode)) continue;
            double w = Math.Exp(-(nowUtc - sp.Time).TotalMinutes / 30);
            double d = Math.Max(-20, Math.Min(20, sp.Snr.Value - cell.Snr));   // uno spot "impossibile" non deve pesare troppo
            bc.WithSnr++;
            sumW[sp.Band] = (sumW.TryGetValue(sp.Band, out var x1) ? x1 : 0) + w;
            sumWD[sp.Band] = (sumWD.TryGetValue(sp.Band, out var x2) ? x2 : 0) + w * d;
        }
        foreach (var bc in res.Values)
            if (sumW.TryGetValue(bc.Band, out var w) && w > 0)
            {
                bc.Delta = sumWD[bc.Band] / w;
                bc.Corr = Math.Max(-10, Math.Min(10, sumWD[bc.Band] / (w + 3)));
            }
        return res;
    }
}
