// Angoli di partenza dalla posizione reale della stazione, alla maniera di HFTA (R. D. Straw N6BV, ARRL Antenna Book):
// il calcolo del terreno e' quello di YA-NEC (Engine/TerrenoReale.cs, stesso autore, GPL v3) - raggio diretto con diffrazione sul crinale,
// raggi riflessi da ogni tratto del profilo con la loro parte di prima zona di Fresnel, mare e terra con i loro coefficienti di Fresnel.
// Al posto del campo NEC c'e' un'antenna orizzontale semplificata (dipolo o Yagi, diagramma (1+cos)/2 ^ p nel piano verticale), alta
// "AltezzaM" sul suolo. Il profilo del terreno viene dal modello digitale Copernicus GLO-30 (DSM a 1", ESA/UE), mattonelle COG
// scaricate al primo uso nella cartella Dati/dem del programma (mai in AppData); dove la mattonella non esiste (mare aperto) e' mare.
using System.Globalization;
using System.IO.Compression;
using System.Numerics;

namespace YaGt.Core.Prop;

/// <summary>Una mattonella Copernicus GLO-30 (GeoTIFF a mattonelle interne, compresso): si decomprimono solo i pezzi che servono.</summary>
public sealed class DemTile
{
    public string Source = "Copernicus GLO-30";
    int _w, _h, _tw, _th, _bits, _fmt, _comp, _pred;
    long[] _offs, _cnts;
    byte[] _b;
    bool _le;
    double _x0, _y0, _sx, _sy;     // angolo nord-ovest del pixel (0,0) e passo in gradi
    float _nodata = -32767;
    readonly Dictionary<int, float[]> _cache = new Dictionary<int, float[]>();

    public static DemTile Read(byte[] b)
    {
        try { var t = new DemTile(); t.Parse(b); return t; }
        catch (IndexOutOfRangeException) { throw new IOException("GeoTIFF guasto (letture fuori dal file)"); }
        catch (ArgumentException) { throw new IOException("GeoTIFF guasto"); }
        catch (KeyNotFoundException) { throw new IOException("GeoTIFF senza le informazioni necessarie"); }
    }

    int U16(long o) => _le ? _b[o] | (_b[o + 1] << 8) : (_b[o] << 8) | _b[o + 1];
    uint U32(long o) => _le ? (uint)(_b[o] | (_b[o + 1] << 8) | (_b[o + 2] << 16) | (_b[o + 3] << 24))
                            : (uint)((_b[o] << 24) | (_b[o + 1] << 16) | (_b[o + 2] << 8) | _b[o + 3]);
    double F64(long o) { var t = new byte[8]; Array.Copy(_b, o, t, 0, 8); if (!_le) Array.Reverse(t); return BitConverter.ToDouble(t, 0); }

    void Parse(byte[] b)
    {
        _b = b;
        if (b.Length < 16 || !((b[0] == 'I' && b[1] == 'I') || (b[0] == 'M' && b[1] == 'M'))) throw new IOException("non e' un GeoTIFF");
        _le = b[0] == 'I';
        if (U16(2) != 42) throw new IOException("BigTIFF non gestito");
        long ifd = U32(4);
        int nt = U16(ifd);
        var tag = new Dictionary<int, long[]>();
        var tagD = new Dictionary<int, double[]>();
        string nodata = null;
        for (int i = 0; i < nt; i++)
        {
            long e = ifd + 2 + 12 * i;
            int id = U16(e), ty = U16(e + 2);
            long cnt = U32(e + 4);
            if (cnt < 0 || cnt > b.Length) throw new IOException("GeoTIFF: etichetta non valida");
            int sz = ty == 3 ? 2 : ty == 4 ? 4 : ty == 12 ? 8 : ty == 2 || ty == 1 || ty == 7 ? 1 : ty == 16 ? 8 : 4;
            long off = cnt * sz <= 4 ? e + 8 : U32(e + 8);
            if (ty == 12) { var v = new double[cnt]; for (int k = 0; k < cnt; k++) v[k] = F64(off + 8 * k); tagD[id] = v; }
            else if (ty == 2) { if (id == 42113) nodata = System.Text.Encoding.ASCII.GetString(b, (int)off, (int)cnt).TrimEnd('\0'); }
            else if (ty == 3 || ty == 4) { var v = new long[cnt]; for (int k = 0; k < cnt; k++) v[k] = ty == 3 ? U16(off + 2 * k) : U32(off + 4 * k); tag[id] = v; }
        }
        _w = (int)tag[256][0]; _h = (int)tag[257][0]; _bits = (int)tag[258][0];
        _comp = tag.ContainsKey(259) ? (int)tag[259][0] : 1;
        _pred = tag.ContainsKey(317) ? (int)tag[317][0] : 1;
        _fmt = tag.ContainsKey(339) ? (int)tag[339][0] : 1;
        if (_w <= 0 || _h <= 0 || (long)_w * _h > 60000000L) throw new IOException("GeoTIFF: dimensioni non accettate");
        if (_comp != 1 && _comp != 5 && _comp != 8 && _comp != 32946) throw new IOException("GeoTIFF: compressione " + _comp + " non gestita");
        if (tag.ContainsKey(322)) { _tw = (int)tag[322][0]; _th = (int)tag[323][0]; _offs = tag[324]; _cnts = tag[325]; }
        else
        {
            // a strisce: ogni striscia e' una "mattonella" larga quanto l'immagine
            _tw = _w; _th = tag.ContainsKey(278) ? (int)Math.Min(tag[278][0], _h) : _h; _offs = tag[273]; _cnts = tag[279];
        }
        if (nodata != null && float.TryParse(nodata, NumberStyles.Float, CultureInfo.InvariantCulture, out var nd)) _nodata = nd;
        bool point = false;
        if (tag.TryGetValue(34735, out var keys))
            for (int k = 4; k + 3 < keys.Length; k += 4) if (keys[k] == 1025) point = keys[k + 3] == 2;   // GTRasterTypeGeoKey
        if (tagD.TryGetValue(34264, out var m)) { _sx = m[0]; _x0 = m[3]; _sy = -m[5]; _y0 = m[7]; }
        else
        {
            var tp = tagD[33922]; var sc = tagD[33550];
            _sx = sc[0]; _sy = sc[1];
            _x0 = tp[3] - tp[0] * _sx; _y0 = tp[4] + tp[1] * _sy;
        }
        if (point) { _x0 -= _sx / 2; _y0 += _sy / 2; }   // il punto di aggancio e' il centro del pixel
    }

    float[] TileData(int t)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue(t, out var d)) return d;
            if (_cache.Count > 24) _cache.Clear();
            byte[] raw = new byte[_cnts[t]];
            Array.Copy(_b, _offs[t], raw, 0, raw.Length);
            int rows = _th, bp = _bits / 8, rowBytes = _tw * bp;
            byte[] px = _comp == 1 ? raw : _comp == 5 ? Lzw(raw, rows * rowBytes) : Inflate(raw, rows * rowBytes);
            if (px.Length < rows * rowBytes) Array.Resize(ref px, rows * rowBytes);
            d = new float[_tw * rows];
            var tmp = new byte[rowBytes];
            for (int r = 0; r < rows; r++)
            {
                int o = r * rowBytes;
                if (_pred == 3)
                {
                    // predittore per i numeri in virgola mobile: differenze sui byte, poi i byte separati per piani (dal piu' significativo)
                    for (int i = 1; i < rowBytes; i++) px[o + i] = (byte)(px[o + i] + px[o + i - 1]);
                    for (int c = 0; c < _tw; c++)
                        for (int k = 0; k < bp; k++) tmp[c * bp + k] = px[o + k * _tw + c];   // tmp: byte grandi per primi
                    for (int c = 0; c < _tw; c++)
                    {
                        if (bp == 4)
                        {
                            uint u = (uint)((tmp[c * 4] << 24) | (tmp[c * 4 + 1] << 16) | (tmp[c * 4 + 2] << 8) | tmp[c * 4 + 3]);
                            d[r * _tw + c] = BitConverter.ToSingle(BitConverter.GetBytes(u), 0);
                        }
                        else d[r * _tw + c] = float.NaN;
                    }
                    continue;
                }
                for (int c = 0; c < _tw; c++)
                {
                    int p = o + c * bp;
                    double v;
                    if (_bits == 32 && _fmt == 3)
                    {
                        uint u = _le ? (uint)(px[p] | (px[p + 1] << 8) | (px[p + 2] << 16) | (px[p + 3] << 24)) : (uint)((px[p] << 24) | (px[p + 1] << 16) | (px[p + 2] << 8) | px[p + 3]);
                        v = BitConverter.ToSingle(BitConverter.GetBytes(u), 0);
                    }
                    else if (_bits == 16) { int u = _le ? px[p] | (px[p + 1] << 8) : (px[p] << 8) | px[p + 1]; v = _fmt == 2 ? (short)u : u; }
                    else if (_bits == 32) { uint u = _le ? (uint)(px[p] | (px[p + 1] << 8) | (px[p + 2] << 16) | (px[p + 3] << 24)) : (uint)((px[p] << 24) | (px[p + 1] << 16) | (px[p + 2] << 8) | px[p + 3]); v = _fmt == 2 ? (int)u : u; }
                    else throw new IOException("GeoTIFF: tipo di dato non gestito");
                    d[r * _tw + c] = (float)v;
                }
                if (_pred == 2) for (int c = 1; c < _tw; c++) d[r * _tw + c] += d[r * _tw + c - 1];
            }
            _cache[t] = d;
            return d;
        }
    }

    static byte[] Inflate(byte[] raw, int expected)
    {
        // flusso zlib: 2 byte d'intestazione, poi deflate
        int skip = raw.Length > 2 && (raw[0] & 0x0F) == 8 && ((raw[0] << 8) | raw[1]) % 31 == 0 ? 2 : 0;
        using (var ms = new MemoryStream(raw, skip, raw.Length - skip))
        using (var z = new DeflateStream(ms, CompressionMode.Decompress))
        using (var o = new MemoryStream(expected))
        {
            var buf = new byte[65536]; int k; long tot = 0;
            while ((k = z.Read(buf, 0, buf.Length)) > 0)
            {
                tot += k;
                if (tot > (long)expected * 2 + 1024) throw new IOException("GeoTIFF: mattonella troppo grande");
                o.Write(buf, 0, k);
            }
            return o.ToArray();
        }
    }

    /// <summary>LZW del TIFF (codici dal bit piu' significativo, cambio di lunghezza anticipato).</summary>
    static byte[] Lzw(byte[] src, int expected)
    {
        var outp = new List<byte>(expected);
        var dict = new List<byte[]>(4096);
        void Reset() { dict.Clear(); for (int i = 0; i < 256; i++) dict.Add(new[] { (byte)i }); dict.Add(null); dict.Add(null); }
        Reset();
        int bitPos = 0, len = 9;
        byte[] prev = null;
        int Next()
        {
            if ((bitPos + len + 7) / 8 > src.Length + 1) return 257;
            int v = 0;
            for (int i = 0; i < len; i++)
            {
                int byteI = (bitPos + i) >> 3;
                int bit = byteI < src.Length ? (src[byteI] >> (7 - ((bitPos + i) & 7))) & 1 : 0;
                v = (v << 1) | bit;
            }
            bitPos += len;
            return v;
        }
        while (true)
        {
            int code = Next();
            if (code == 257) break;
            if (code == 256) { Reset(); len = 9; prev = null; continue; }
            byte[] entry;
            if (code < dict.Count && dict[code] != null) entry = dict[code];
            else if (prev != null && code == dict.Count) { entry = new byte[prev.Length + 1]; Array.Copy(prev, entry, prev.Length); entry[prev.Length] = prev[0]; }
            else break;
            outp.AddRange(entry);
            if (prev != null && dict.Count < 4096)
            {
                var ne = new byte[prev.Length + 1]; Array.Copy(prev, ne, prev.Length); ne[prev.Length] = entry[0];
                dict.Add(ne);
            }
            prev = entry;
            if (dict.Count + 1 >= (1 << len) && len < 12) len++;
            if (outp.Count > expected * 2 + 1024) break;
        }
        return outp.ToArray();
    }

    double Pixel(int ix, int iy)
    {
        if (ix < 0 || iy < 0 || ix >= _w || iy >= _h) return double.NaN;
        int tx = (_w + _tw - 1) / _tw;
        int t = (iy / _th) * tx + ix / _tw;
        if (t >= _offs.Length) return double.NaN;
        var d = TileData(t);
        float v = d[(iy % _th) * _tw + ix % _tw];
        if (float.IsNaN(v) || Math.Abs(v - _nodata) < 0.5 || v < -1000) return double.NaN;
        return v;
    }

    /// <summary>Quota (m) interpolata fra i 4 pixel vicini; NaN fuori dalla mattonella.</summary>
    public double Height(double lat, double lon)
    {
        double fx = (lon - _x0) / _sx - 0.5, fy = (_y0 - lat) / _sy - 0.5;
        int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
        double u = fx - ix, v = fy - iy;
        double a = Pixel(ix, iy), b = Pixel(ix + 1, iy), c = Pixel(ix, iy + 1), d = Pixel(ix + 1, iy + 1);
        if (double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c) || double.IsNaN(d))
        {
            // sul bordo: il pixel piu' vicino
            return Pixel((int)Math.Round(fx), (int)Math.Round(fy));
        }
        return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v;
    }
}

/// <summary>Mattonelle Copernicus GLO-30 (AWS Open Data, senza registrazione), nella cartella Dati/dem/copernicus.</summary>
public static class Glo30
{
    public static string Folder = "";
    static readonly Dictionary<string, DemTile> _tiles = new Dictionary<string, DemTile>();
    static readonly HashSet<string> _missing = new HashSet<string>();

    public static string TileName(int la, int lo) =>
        "Copernicus_DSM_COG_10_" + (la >= 0 ? "N" : "S") + Math.Abs(la).ToString("00") + "_00_" +
        (lo >= 0 ? "E" : "W") + Math.Abs(lo).ToString("000") + "_00_DEM";

    /// <summary>Mattonella gia' in memoria (null se non caricata o mare aperto).</summary>
    public static DemTile Cached(double lat, double lon)
    {
        string name = TileName((int)Math.Floor(lat), (int)Math.Floor(lon));
        lock (_tiles) return _tiles.TryGetValue(name, out var t) ? t : null;
    }

    /// <summary>Carica (scaricandole al primo uso) le mattonelle entro radiusKm dal punto.</summary>
    public static async Task PrepareAsync(HttpClient http, LatLon c, double radiusKm, CancellationToken ct)
    {
        double dla = radiusKm / 111.2, dlo = radiusKm / (111.2 * Math.Max(0.05, Math.Cos(c.Lat * Math.PI / 180)));
        var done = new HashSet<string>();
        foreach (var la in new[] { c.Lat - dla, c.Lat, c.Lat + dla })
            foreach (var lo in new[] { c.Lon - dlo, c.Lon, c.Lon + dlo })
            {
                string n = TileName((int)Math.Floor(la), (int)Math.Floor(lo));
                if (done.Add(n)) await TileAsync(http, la, lo, ct);
            }
    }

    public static async Task<DemTile> TileAsync(HttpClient http, double lat, double lon, CancellationToken ct)
    {
        int la = (int)Math.Floor(lat), lo = (int)Math.Floor(lon);
        string name = TileName(la, lo);
        lock (_tiles)
        {
            if (_tiles.TryGetValue(name, out var t)) return t;
            if (_missing.Contains(name)) return null;
        }
        string dir = Path.Combine(Folder, "dem", "copernicus");
        Directory.CreateDirectory(dir);
        string f = Path.Combine(dir, name + ".tif"), miss = Path.Combine(dir, name + ".mare");
        if (File.Exists(miss)) { lock (_tiles) _missing.Add(name); return null; }
        if (!File.Exists(f))
        {
            string url = "https://copernicus-dem-30m.s3.amazonaws.com/" + name + "/" + name + ".tif";
            using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                // mattonella che non esiste: mare aperto (Copernicus non pubblica le mattonelle senza terra)
                // (S3 risponde 403 per i file che non esistono: vale solo se la risposta viene davvero da S3, non da un proxy)
                bool fromS3 = resp.Headers.Contains("x-amz-request-id") || (resp.Headers.Server?.ToString() ?? "").IndexOf("AmazonS3", StringComparison.OrdinalIgnoreCase) >= 0;
                if (fromS3 && (resp.StatusCode == System.Net.HttpStatusCode.NotFound || resp.StatusCode == System.Net.HttpStatusCode.Forbidden))
                {
                    File.WriteAllText(miss, "");
                    lock (_tiles) _missing.Add(name);
                    return null;
                }
                resp.EnsureSuccessStatusCode();
                if (resp.Content.Headers.ContentLength > 200L * 1024 * 1024) throw new IOException("Copernicus GLO-30: file troppo grande");
                using (var s = await resp.Content.ReadAsStreamAsync())
                using (var o = File.Create(f + ".tmp")) await s.CopyToAsync(o);
            }
            Compat.MoveOver(f + ".tmp", f);
        }
        DemTile tile;
        try { tile = DemTile.Read(File.ReadAllBytes(f)); }
        catch (IOException) { try { File.Delete(f); } catch { } throw; }
        lock (_tiles) _tiles[name] = tile;
        return tile;
    }
}

/// <summary>Profilo del terreno lungo un azimut (distanze in m dalla base, quote in m s.l.m., mare dove la quota e' 0).</summary>
public sealed class TerrainProfile
{
    public double[] D, H;
    public bool[] Sea;
    public double BaseHeight;
    public string Source = "";

    /// <summary>Profilo dalle mattonelle gia' caricate (vedi Glo30.PrepareAsync); fuori dalle mattonelle = mare.</summary>
    public static TerrainProfile Sample(LatLon from, double azDeg, double lengthM, double stepM)
    {
        int n = Math.Max(2, (int)(lengthM / stepM) + 1);
        var p = new TerrainProfile { D = new double[n], H = new double[n], Sea = new bool[n] };
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            double d = i * stepM;
            var q = Geo.Destination(from, azDeg, d / 1000);
            var t = Glo30.Cached(q.Lat, q.Lon);
            double h = t != null ? t.Height(q.Lat, q.Lon) : double.NaN;
            if (!double.IsNaN(h)) any = true;
            p.D[i] = d;
            if (double.IsNaN(h) || h <= 0.5) { p.H[i] = 0; p.Sea[i] = true; } else p.H[i] = h;
        }
        p.BaseHeight = p.H[0];
        p.Source = any ? "Copernicus GLO-30" : L.T("mare (nessuna mattonella)");
        return p;
    }
}

/// <summary>Il calcolo "terreno reale" di YA-NEC (alla HFTA) per un'antenna orizzontale semplificata.</summary>
public static class TerrainGain
{
    public sealed class Options
    {
        public double EpsLand = 13, SigmaLand = 0.005, EpsSea = 81, SigmaSea = 5;
        public bool Sea = true, Diffraction = true, Divergence = true;
    }

    public sealed class Result
    {
        public double[] Gain = new double[361];   // dBi per elevazione 0..90 a passi di 0,25 gradi
        public double Horizon;                    // angolo dell'orizzonte (gradi)
        public double FirstLobeEl, FirstLobeGain;
        public double GainAt(double elDeg)
        {
            double x = Math.Max(0, Math.Min(90, elDeg)) * 4;
            int i = Math.Min(359, (int)x);
            double f = x - i;
            return Gain[i] + (Gain[i + 1] - Gain[i]) * f;
        }
    }

    static Complex Gamma(double psi, double eps, double sigma, double fMHz, bool vert)
    {
        double lam = 299.792458 / fMHz;
        var epsc = new Complex(eps, -sigma * lam * 59.96);
        var zr = 1 / Complex.Sqrt(epsc);
        double roz = Math.Sin(psi), thz = Math.Cos(psi);
        var zrsin = Complex.Sqrt(1.0 - zr * zr * thz * thz);
        if (vert) return -(roz - zr * zrsin) / (roz + zr * zrsin);
        return (zr * roz - zrsin) / (zr * roz + zrsin);
    }

    /// <summary>Fattore di diffrazione di Fresnel per la lama di coltello (ITU-R P.526).</summary>
    static Complex Fresnel(double nu)
    {
        FresnelCS(nu, out var c, out var s);
        return new Complex(0.5, 0.5) * new Complex(0.5 - c, -(0.5 - s));
    }

    static void FresnelCS(double x, out double c, out double s)
    {
        double ax = Math.Abs(x);
        if (ax <= 3)
        {
            double z = Math.PI / 2 * ax * ax, t = ax, sc = 0, ss = 0;
            for (int k = 0; k < 80; k++)
            {
                double term = t / (2 * k + 1);
                if ((k & 1) == 0) { if ((k & 2) == 0) sc += term; else sc -= term; }
                else { if ((k & 2) == 0) ss += term; else ss -= term; }
                t *= z / (k + 1);
                if (t < 1e-17 && k > 10) break;
            }
            c = sc; s = ss;
        }
        else
        {
            double px2 = Math.PI * ax * ax, u = 1 / (px2 * px2);
            double f = (1 - 3 * u + 105 * u * u) / (Math.PI * ax), g = (1 - 15 * u + 945 * u * u) / (Math.PI * px2 * ax);
            double a = px2 / 2, sn = Math.Sin(a), cs = Math.Cos(a);
            c = 0.5 + f * sn - g * cs; s = 0.5 - f * cs - g * sn;
        }
        if (x < 0) { c = -c; s = -s; }
    }

    /// <summary>
    /// Guadagno (dBi) contro elevazione verso l'azimut del profilo. pattern = campo orizzontale in spazio libero dell'antenna
    /// (AntModels.FreeField) per elevazione in gradi, heightM = altezza dell'antenna sul suolo.
    /// Il campo "diretto" e' orizzontale (componente phi), con la fase riferita al suolo sotto l'antenna, come il campo del NEC in YA-NEC.
    /// </summary>
    public static Result Compute(TerrainProfile p, double fMHz, Func<double, Complex> pattern, double heightM, Options o)
    {
        var r = new Result();
        double lam = 299.792458 / fMHz, k = 2 * Math.PI / lam;
        double za = Math.Max(0.5, heightM);
        // campo in spazio libero nella direzione di elevazione el (gradi, anche negativa o oltre 90 = all'indietro)
        Complex Direct(double elDeg)
        {
            double th = elDeg * Math.PI / 180;
            double ph = k * za * Math.Sin(th);
            return pattern(elDeg) * new Complex(Math.Cos(ph), Math.Sin(ph));
        }

        int m = p.D.Length;
        double[] X = new double[m], Z = new double[m];
        double kR = 4.0 / 3 * Geo.EarthKm * 1000;
        for (int i = 0; i < m; i++)
        {
            X[i] = p.D[i];
            Z[i] = p.H[i] - p.BaseHeight - (o.Divergence ? p.D[i] * p.D[i] / (2 * kR) : 0);
        }
        double om = -90;
        for (int i = 1; i < m; i++) om = Math.Max(om, Math.Atan2(Z[i] - za, X[i]) * 180 / Math.PI);
        r.Horizon = om;

        for (int q = 0; q <= 360; q++)
        {
            double el = q * 0.25, a = el * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            Complex d0 = Direct(el), tot;
            // raggio diretto: ostacolo piu' alto rispetto alla retta dall'antenna
            double worst = double.NegativeInfinity; int ip = -1;
            for (int i = 1; i < m; i++)
            {
                double clear = Z[i] - (za + X[i] * Math.Tan(a));
                if (el >= 89.9) clear = -1e9;
                if (clear > worst) { worst = clear; ip = i; }
            }
            Complex fdir = Complex.One;
            if (ip > 0)
            {
                int w = Math.Max(1, m / 200);
                double near = double.NegativeInfinity;
                for (int j = Math.Max(0, ip - 5 * w); j <= Math.Min(m - 1, ip + 5 * w); j++) if (Math.Abs(j - ip) >= w) near = Math.Max(near, Z[j]);
                if (ip == m - 1 || Z[ip] < near + lam / 10) { if (worst <= 0) ip = -1; }
            }
            if (ip > 0 && worst > -1e8)
            {
                double d1 = X[ip] / Math.Max(ca, 1e-6);
                double nu = worst * ca * Math.Sqrt(2 / (lam * d1));
                if (nu > -0.78 || worst > 0) fdir = o.Diffraction ? Fresnel(nu) : (worst > 0 ? Complex.Zero : Complex.One);
            }
            tot = d0 * fdir;
            // raggi riflessi dai tratti del profilo
            for (int i = 0; i + 1 < m; i++)
            {
                double x1 = X[i], z1 = Z[i], x2 = X[i + 1], z2 = Z[i + 1];
                double sig = Math.Atan2(z2 - z1, x2 - x1);
                double psi = a - sig;
                if (psi <= 0) continue;
                double nx = -Math.Sin(sig), nz = Math.Cos(sig);
                double dA = (0 - x1) * nx + (za - z1) * nz;
                double ax = 0 - 2 * dA * nx, az = za - 2 * dA * nz;
                double tx = x2 - x1, tz = z2 - z1;
                double den = ca * tz - sa * tx;
                if (Math.Abs(den) < 1e-12) continue;
                double t = ((x1 - ax) * tz - (z1 - az) * tx) / den;
                if (t <= 0) continue;
                double px = ax + t * ca, pz = az + t * sa;
                double u = ((px - x1) * tx + (pz - z1) * tz) / (tx * tx + tz * tz);
                double lt = Math.Sqrt(tx * tx + tz * tz);
                double kz = Math.Sin(psi) * Math.Sqrt(2 / (lam * Math.Max(t, 1e-3)));
                double nu1 = i == 0 ? double.NegativeInfinity : (0 - u) * lt * kz, nu2 = i + 2 == m ? double.PositiveInfinity : (1 - u) * lt * kz;
                if (nu2 <= nu1) continue;
                double c1, s1, c2, s2;
                if (double.IsNegativeInfinity(nu1)) { c1 = -0.5; s1 = -0.5; } else FresnelCS(nu1, out c1, out s1);
                if (double.IsPositiveInfinity(nu2)) { c2 = 0.5; s2 = 0.5; } else FresnelCS(nu2, out c2, out s2);
                var zone = new Complex(c2 - c1, -(s2 - s1)) / new Complex(1, -1);
                if (zone.Magnitude < 1e-4) continue;
                double uc = Math.Max(0, Math.Min(1, u));
                px = x1 + uc * tx; pz = z1 + uc * tz;
                if (px <= 0) px = Math.Max(1e-3, x2 * 1e-3);
                bool free = true;
                for (int j = 1; j < m && free; j++)
                {
                    if (X[j] < px - 1e-6) { double zl = za + (pz - za) * X[j] / px; if (Z[j] > zl + 0.01 && j != i && j != i + 1) free = false; }
                    else if (X[j] > px + 1e-6) { double zl = pz + (X[j] - px) * Math.Tan(a); if (Z[j] > zl + 0.01 && j != i && j != i + 1) free = false; }
                }
                if (!free) continue;
                bool sea = o.Sea && p.Sea[i] && p.Sea[i + 1];
                double eps = sea ? o.EpsSea : o.EpsLand, sgm = sea ? o.SigmaSea : o.SigmaLand;
                var gh = Gamma(psi, eps, sgm, fMHz, false);
                double fat = 1;
                if (o.Divergence) fat /= Math.Sqrt(1 + 2 * px / (kR * Math.Max(Math.Tan(psi), 1e-4)));
                double dO = (0 - x1) * nx + (0 - z1) * nz;
                double ox = -2 * dO * nx, oz = -2 * dO * nz;
                double phase = k * (ox * ca + oz * sa);
                double beta = (2 * sig - a) * 180 / Math.PI;
                tot += Direct(beta) * gh * new Complex(Math.Cos(phase), Math.Sin(phase)) * fat * zone;
            }
            double gl = (tot * Complex.Conjugate(tot)).Real;
            r.Gain[q] = gl > 1e-20 ? 10 * Math.Log10(gl) : -99;
        }
        // primo lobo: il primo massimo locale sopra l'orizzonte che arriva entro 3 dB dal massimo assoluto (le increspature no)
        r.FirstLobeEl = double.NaN;
        double gmax = r.Gain.Max();
        for (int q = 1; q < 360; q++)
            if (r.Gain[q] >= r.Gain[q - 1] && r.Gain[q] > r.Gain[q + 1] && q * 0.25 >= Math.Max(0, r.Horizon) && r.Gain[q] >= gmax - 3)
            { r.FirstLobeEl = q * 0.25; r.FirstLobeGain = r.Gain[q]; break; }
        return r;
    }
}

/// <summary>
/// La mia antenna sul terreno vero come antenna del motore VOACAP: per ogni frequenza e azimut (a passi di 2 gradi) si calcola
/// una volta il diagramma verticale sul profilo Copernicus e lo si riusa. Antenna fissa: il diagramma si prende nel piano
/// verticale che va alla stazione, cioe' fuori dal lobo di (azimut - direzione).
/// </summary>
public sealed class TerrainAntenna : IVoaAntenna
{
    readonly Func<double, TerrainProfile> _profile;   // azimut in gradi -> profilo (gia' scaricato)
    public readonly int Model;
    public readonly double HeightM;
    readonly double _step;
    readonly bool _rot; readonly double _bearing;
    readonly TerrainGain.Options _opt = new TerrainGain.Options();
    readonly Dictionary<string, TerrainGain.Result> _cache = new Dictionary<string, TerrainGain.Result>();

    /// <summary>stepDeg = passo dell'azimut con cui si riusano i diagrammi (2 gradi per la tabella, 10 per gli spot).</summary>
    public TerrainAntenna(Func<double, TerrainProfile> profile, int model, double heightM, int ground, bool rotating, double bearingDeg, double stepDeg = 2)
    {
        _profile = profile; Model = model; HeightM = heightM; _step = Math.Max(1, stepDeg); _rot = rotating; _bearing = bearingDeg;
        if (ground != 0) { _opt.EpsLand = AntModels.GroundEps[ground]; _opt.SigmaLand = AntModels.GroundSigma[ground]; }
    }

    public TerrainGain.Result Pattern(double freqMHz, double azDeg)
    {
        int az = ((int)(Math.Round(azDeg / _step) * _step) % 360 + 360) % 360;
        string key = freqMHz.ToString("0.000", CultureInfo.InvariantCulture) + "|" + az;
        lock (_cache)
            if (_cache.TryGetValue(key, out var r)) return r;
        var p = _profile(az);
        double off = _rot ? 0 : az - _bearing;
        var res = p == null ? null : TerrainGain.Compute(p, freqMHz, AntModels.FreeField(Model, freqMHz, HeightM, off), HeightM, _opt);
        lock (_cache) _cache[key] = res;
        return res;
    }

    public double GainDb(double freqMHz, double elevRad, double azimuthRad)
    {
        var r = Pattern(freqMHz, azimuthRad * 180 / Math.PI);
        return r == null ? 0 : r.GainAt(elevRad * 180 / Math.PI);
    }
}
