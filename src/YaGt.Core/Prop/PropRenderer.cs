using System.Globalization;

namespace YaGt.Core;

/// <summary>
/// Disegno della linguetta "Propagazione (sperimentale)", uguale nelle due versioni: tabella 24 ore UTC × bande con
/// l'affidabilità (colore) e l'SNR in 2500 Hz (numero), la MUF del circuito, la banda migliore ora per ora,
/// il confronto con gli spot dell'ultima ora e le avvertenze sul modello.
/// </summary>
public sealed class PropRenderer
{
    public readonly List<HitArea> Hits = new List<HitArea>();

    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    static uint Mix(uint a, uint b, double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        uint C(int sh) => (uint)Math.Round(((a >> sh) & 0xFF) * (1 - t) + ((b >> sh) & 0xFF) * t);
        return 0xFF000000 | (C(16) << 16) | (C(8) << 8) | C(0);
    }

    /// <summary>Colore della cella: niente sotto il 10%, poi dal giallo pallido al verde pieno.</summary>
    public static uint RelColor(double rel, bool dark)
    {
        if (rel < 0.1) return 0;
        uint lo = dark ? 0xFF4A4A1E : 0xFFFFF3B0, mid = dark ? 0xFF3D6B2A : 0xFFB8E08A, hi = dark ? 0xFF1F8A3A : 0xFF3FAE5A;
        return rel < 0.5 ? Mix(lo, mid, (rel - 0.1) / 0.4) : Mix(mid, hi, (rel - 0.5) / 0.4);
    }

    static string Sgn(double v)
    {
        double r = Math.Round(v);
        if (r == 0) r = 0;   // niente "-0"
        return (r >= 0 ? "+" : "") + r.ToString("0", Ci);
    }

    public void Render(ICanvas g, PropTable t, bool busy, Theme th, double w, double h, DateTime nowUtc)
    {
        Hits.Clear();
        g.FillRect(0, 0, w, h, th.Page);
        if (t == null)
        {
            string msg = busy ? L.T("Calcolo della previsione…") : L.T("Clicca un fumetto sulla mappa (o scrivi un locatore qui sopra) per la previsione verso quella stazione.");
            g.DrawText(msg, 16, 20, 13, th.Muted);
            return;
        }
        if (t.Error != "")
        {
            g.DrawText(L.T("Errore nella previsione: ") + t.Error, 16, 20, 13, 0xFFC0392B);
            return;
        }
        double x0 = 12, y = 8;
        string dir = t.Reverse ? L.T("lui trasmette, io ricevo") : L.T("io trasmetto, lui riceve");
        string path = t.LongPath ? L.T("via lunga (LP)") : L.T("via corta (SP)");
        g.DrawText(L.F("{0}   ·   {1:N0} km, azimut {2:0}°   ·   {3}   ·   {4}", t.Call == "" ? Locator.FromLatLon(t.To.Lat, t.To.Lon) : t.Call, t.DistKm, t.Az, path, dir), x0, y, 13, th.Text, true);
        if (busy) g.DrawText(L.T("aggiornamento…"), w - 120, y, 11, th.Muted);
        y += 20;
        var s = t.Set;
        string ant = t.AntName == "" ? L.T("isotropa") : t.AntName;
        string kp = t.Kp.HasValue ? "   ·   Kp " + t.Kp.Value.ToString("0.0", Ci) : "";
        g.DrawText(L.F("Mese {0}   ·   SSN {1:0} ({2}){3}   ·   {4:0.#} W   ·   {5}, SNR richiesto {6} dB (2500 Hz)   ·   rumore {7}   ·   antenna: {8}",
            t.Month, t.Ssn, t.SsnSource, kp, s.PowerW, PropSettings.Modes[s.Mode], Sgn(s.ReqSnr), L.T(PropSettings.NoiseNames[s.Noise]), ant), x0, y, 11, th.Muted);
        y += 18;
        if (t.TerrainLobeEl != null && t.TerrainLobeEl.Any(v => !double.IsNaN(v)))
        {
            var parts = new List<string>();
            foreach (int b in new[] { 0, 1, 3, 5, 7, 9 })
                if (!double.IsNaN(t.TerrainLobeEl[b]))
                    parts.Add(PropTable.BandNames[b] + " " + t.TerrainLobeEl[b].ToString("0.#", Ci) + "° " + Sgn(t.TerrainLobeGain[b]) + " dBi");
            string lobes = string.Join("  ·  ", parts);
            double hz = t.TerrainHorizon == null ? double.NaN : t.TerrainHorizon.Where(v => !double.IsNaN(v)).DefaultIfEmpty(double.NaN).First();
            g.DrawText(double.IsNaN(hz) ? L.F("Primo lobo della mia antenna verso la stazione: {0}", lobes)
                                        : L.F("Terreno verso la stazione: base {0:0} m s.l.m., orizzonte {1:0.0}°   ·   primo lobo: {2}", t.TerrainBase, hz, lobes), x0, y, 11, th.Text);
            y += 16;
        }
        bool polar = t.Kp.HasValue && t.Kp.Value >= 5 && t.MaxMagLat.Max() >= 55;
        if (polar)
        {
            g.DrawText(L.F("⚠ Kp {0:0.0} e percorso a latitudini magnetiche alte (fino a {1:0}°): il modello non vede la tempesta, la previsione è ottimistica.", t.Kp.Value, t.MaxMagLat.Max()), x0, y, 11, 0xFFC0392B);
            y += 16;
        }

        int nb = PropTable.BandMHz.Length;
        double footer = 3 * 16 + 4 * 15 + 10 + 15;
        if (t.TerrainLobeEl != null) footer += 4;
        double rowH = Math.Max(13, Math.Min(22, (h - y - footer - 20) / 24.0));
        double hourW = 44, mufW = 50, bestW = 64;
        double colW = Math.Max(40, Math.Min(84, (w - x0 * 2 - hourW - mufW - bestW) / nb));
        double fs = rowH >= 17 ? 11 : 10;
        double tx = x0 + hourW;

        // intestazione
        g.DrawText("UTC", x0 + 4, y + 2, 11, th.Muted, true);
        for (int b = 0; b < nb; b++)
        {
            var name = PropTable.BandNames[b];
            var sz = g.MeasureText(name, 11, true);
            g.DrawText(name, tx + b * colW + (colW - sz.X) / 2, y + 2, 11, th.Text, true);
        }
        g.DrawText("MUF", tx + nb * colW + 8, y + 2, 11, th.Muted, true);
        g.DrawText(L.T("Migliore"), tx + nb * colW + mufW + 6, y + 2, 11, th.Muted, true);
        y += 18;
        double tableTop = y;

        for (int hr = 0; hr < 24; hr++)
        {
            double ry = y + hr * rowH;
            if (hr % 2 == 1) g.FillRect(x0, ry, hourW + nb * colW + mufW + bestW, rowH, th.Dark ? 0xFF0F192B : 0xFFF7F8FB);
            g.DrawText(hr.ToString("00", Ci), x0 + 8, ry + (rowH - fs) / 2 - 1, fs, th.Text, hr == nowUtc.Hour);
            int best = t.Best(hr);
            for (int b = 0; b < nb; b++)
            {
                var c = t.Cells[hr, b];
                double cx = tx + b * colW;
                if (c == null || !c.Valid) continue;
                uint col = RelColor(c.Rel, th.Dark);
                if (col != 0) g.FillRect(cx + 1, ry + 1, colW - 2, rowH - 2, col);
                if (b == best) g.StrokeRoundRect(cx + 1, ry + 1, colW - 2, rowH - 2, 2, th.Dark ? 0xFFE3A857 : 0xFF1E293B, 1.5);
                string txt = c.Rel >= 0.02 || c.Snr > -60 ? Sgn(c.Snr) : "";
                if (txt != "")
                {
                    var sz = g.MeasureText(txt, fs);
                    uint tc = c.Rel >= 0.1 ? (th.Dark ? 0xFFF0F4F8 : 0xFF111827) : th.Muted;
                    g.DrawText(txt, cx + (colW - sz.X) / 2, ry + (rowH - fs) / 2 - 1, fs, tc, b == best);
                }
                if (Math.Abs(c.Corr) >= 1) g.FillEllipse(cx + colW - 5, ry + 4, 2, 2, c.Corr > 0 ? 0xFF1F6FD1 : 0xFFC0392B);
                string tip = L.F("{0:00} UTC, {1}: affidabilità {2:0}%, SNR {3} dB in 2500 Hz (10%-90%: {4}…{5}), MUFday {6:0.00}, modo {7}, elevazione {8:0.0}°",
                    hr, PropTable.BandNames[b], c.Rel * 100, Sgn(c.Snr), Sgn(c.Snr - c.Snr10), Sgn(c.Snr + c.Snr90), c.MufDay, c.ModeName, c.Elev);
                if (Math.Abs(c.MyGain) >= 0.05) tip += L.F(" · mia antenna {0} dBi a quell'angolo", (c.MyGain >= 0 ? "+" : "") + c.MyGain.ToString("0.0", Ci));
                if (Math.Abs(c.Corr) >= 0.5) tip += L.F(" · corretto di {0} dB con gli spot dell'ultima ora", Sgn(c.Corr));
                Hits.Add(new HitArea { X = cx, Y = ry, W = colW, H = rowH, Text = tip });
            }
            g.DrawText(t.Muf[hr].ToString("0.0", Ci), tx + nb * colW + 8, ry + (rowH - fs) / 2 - 1, fs, th.Muted);
            if (best >= 0) g.DrawText(PropTable.BandNames[best], tx + nb * colW + mufW + 8, ry + (rowH - fs) / 2 - 1, fs, th.Text, true);
            else g.DrawText("—", tx + nb * colW + mufW + 8, ry + (rowH - fs) / 2 - 1, fs, th.Muted);
        }
        // riga dell'ora attuale
        g.StrokeRoundRect(x0, tableTop + nowUtc.Hour * rowH, hourW + nb * colW + mufW + bestW, rowH, 3, th.Accent, 2);
        y = tableTop + 24 * rowH + 6;

        // previsto contro ascoltato
        g.DrawText(L.T("Spot 60 min"), x0, y, 10, th.Muted, true);
        g.DrawText(L.T("Δ dB"), x0, y + 15, 10, th.Muted, true);
        g.DrawText(L.T("Previsti aperti"), x0, y + 30, 10, th.Muted, true);
        for (int b = 0; b < nb; b++)
        {
            if (!t.Checks.TryGetValue(PropTable.BandNames[b], out var c) || c.Spots == 0) continue;
            double cx = tx + b * colW;
            string a1 = c.Spots.ToString(Ci) + (c.HeardWhenClosed > 0 ? " (" + c.HeardWhenClosed.ToString(Ci) + "!)" : "");
            var sz = g.MeasureText(a1, 10);
            g.DrawText(a1, cx + (colW - sz.X) / 2, y, 10, c.HeardWhenClosed > 0 ? 0xFFD97B00 : th.Text);
            if (c.WithSnr > 0)
            {
                string a2 = Sgn(c.Delta);
                sz = g.MeasureText(a2, 10, true);
                g.DrawText(a2, cx + (colW - sz.X) / 2, y + 15, 10, c.Delta >= 0 ? 0xFF1F6FD1 : 0xFFC0392B, true);
            }
            double pct = 100.0 * c.PredOpen / c.Spots;
            string a3 = pct.ToString("0", Ci) + "%";
            sz = g.MeasureText(a3, 10);
            g.DrawText(a3, cx + (colW - sz.X) / 2, y + 30, 10, pct >= 70 ? 0xFF2E9E4F : pct >= 40 ? 0xFFD97B00 : 0xFFC0392B);
            Hits.Add(new HitArea
            {
                X = cx, Y = y, W = colW, H = 45,
                Text = L.F("{0}: {1} spot nell'ultima ora ({2} con SNR WSJT), {3} su percorsi che il modello dava chiusi (affidabilità sotto il 10%). Ascoltato meno previsto: {4} dB; correzione applicata all'ora attuale: {5} dB.",
                    c.Band, c.Spots, c.WithSnr, c.HeardWhenClosed, c.WithSnr > 0 ? Sgn(c.Delta) : "—", c.WithSnr > 0 ? Sgn(c.Corr) : "—") + " " +
                    L.F("Il modello dava aperti {0} spot su {1} ({2:0}%); scarto medio in valore assoluto {3:0.0} dB. Ogni ora i conti vanno in Dati/verifica-previsione.csv.",
                        c.PredOpen, c.Spots, pct, c.MeanAbs)
            });
        }
        y += 51;

        // avvertenze
        string[] notes =
        {
            L.T("Motore VOACAP (port in C# di DVOACAP, VE3NEA): mediana mensile del mese corrente, con l'SSN indicato. Colore = affidabilità, numero = SNR mediano."),
            L.T("Non prevede Es, scatter, aurora, TEP né il miglioramento in greyline; non vede tempeste e brillamenti del momento. Bordo = banda migliore dell'ora."),
            L.T("Gli spot dell'ultima ora (chi mi sente, chi sento io) correggono le ore vicine all'adesso: punto blu/rosso = corretto in più/in meno. \"!\" = spot su percorsi dati per chiusi."),
        };
        foreach (var n in notes) { g.DrawText(n, x0, y, 10, th.Muted); y += 15; }
    }
}
