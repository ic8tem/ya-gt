// Ripreso da LIVETROPOVHF (IC8TEM, GPLv3) per gli strati tropo di YA-GT: idea di IC8FAX. Solo i testi dei risultati.
using System.Globalization;

namespace YaGt.Core.Tropo;

public enum FcTone { Normal, Strong, Accent, Ok, Warn, Bad, Muted }

/// <summary>Testi dei risultati e fumetti con fonte e richiamo al manuale.</summary>
/// <summary>
/// Riquadro «Dettagli da mostrare» (bozzetto approvato 22/11/2026): tre livelli che accendono gruppi di caselle,
/// ogni casella resta modificabile a mano. Livello 0 essenziale, 1 normale, 2 completo.
/// </summary>
public static class FcDetails
{
    public record Item(int Group, string Key, string It, string En, int Level);
    public static readonly Item[] All =
    {
        new(0, "fc_ov_curves", "Isolinee del guadagno", "Gain contours", 0),
        new(0, "fc_ov_low", "Anche 3–7 dB (tratteggio)", "Also 3–7 dB (hatched)", 2),
        new(0, "fc_ov_iso", "Isobare (GFS)", "Isobars (GFS)", 1),
        new(0, "fc_ov_inv", "Inversione termica", "Temperature inversion", 1),
        new(0, "fc_ov_wx", "Segni meteo S ↓ ↑", "Weather marks S ↓ ↑", 1),
        new(0, "fc_show_corr", "Correlazione guadagno/pressione", "Gain/pressure correlation", 2),
        new(0, "fc_show_los", "Zona di vista diretta", "Line-of-sight area", 1),
        new(1, "fc_full", "Tutte le righe del calcolo", "All computation lines", 2),
        new(1, "fc_flat", "Profilo a Terra piatta", "Flat-earth profile", 1),
        new(1, "fc_logshow", "Mostra il registro dei calcoli", "Show the computation log", 2),
        new(1, "fc_log", "Registro dettagliato su file", "Detailed log to file", 2),
        new(2, "fc_corr", "Correzioni meteo (Misme, subsidenza)", "Weather corrections (Misme, subsidence)", 0),
        new(2, "fc_seaair", "Contrasto aria-mare", "Air-sea contrast", 1),
        new(2, "fc_deepwx", "Meteo approfondito (ICON/AROME, METAR)", "Detailed weather (ICON/AROME, METAR)", 1),
        new(2, "fc_ductstat", "Probabilità di condotto nel guadagno (prova)", "Duct probability in the gain (trial)", 2),
        new(2, "fc_tinitaly", "Terreno TINITALY 10 m in Italia", "TINITALY 10 m terrain in Italy", 1),
        new(2, "fc_nowcast", "Media con gli spot (corridoi)", "Blend with spots (corridors)", 0),
        new(2, "aprs_on", "Salti APRS 2 m e LoRa", "APRS hops 2 m and LoRa", 1),
        new(2, "fmdx_on", "Ricezioni FM-DX (webserver)", "FM-DX receptions (webservers)", 1),
        new(2, "ais_on", "AIS dal mio ricevitore", "AIS from my receiver", 2),
        new(2, "ais_net_on", "AIS costiero norvegese (Kystverket)", "Norwegian coastal AIS (Kystverket)", 2),
        new(2, "fc_via_ideal", "Oltre il monte senza perdite", "Beyond the mountain, lossless", 2),
    };
    static string L(string it, string en) => Lang.Tr(it, en);
    public static string Title => L("Dettagli da mostrare", "Details to show");
    public static string Help => L("Il livello accende un gruppo di caselle; ogni casella si può poi cambiare a mano.", "The level turns on a group of boxes; each box can then be changed by hand.");
    public static string[] Levels => new[] { L("Essenziale", "Essential"), L("Normale", "Normal"), L("Completo", "Complete") };
    public static string[] Short => new[] { L("ess.", "ess."), L("norm.", "norm."), L("compl.", "compl.") };
    public static string[] Groups => new[] { L("Sulla mappa", "On the map"), L("Nel calcolo del segnale", "In the signal computation"), L("Correzioni e dati in diretta", "Corrections and live data") };
    public static string LosTip => L("Mostra o nasconde sulla mappa la zona in vista diretta calcolata con «Copertura in ottica». Manuale delle previsioni, § 7.", "Shows or hides on the map the line-of-sight area computed with «Line-of-sight coverage». Forecast manual, § 7.");
    /// <summary>Valori di partenza quando l'impostazione non c'è ancora (gli stessi di prima del riquadro).</summary>
    public static bool Default(string key) => key switch
    {
        "fc_show_corr" or "fc_show_los" or "fc_flat" or "fc_log" or "fc_corr" or "fc_seaair" or "fc_deepwx" or "fc_tinitaly" or "fc_nowcast" or "aprs_on" or "fmdx_on" => true,
        _ => false
    };
}

public static class ForecastText
{
    static string L(string it, string en, params object[] a) => Lang.Tr(it, en, a);
    /// <summary>Segno senza «−0,0» e senza «-+0,0»: valori che arrotondano a zero diventano 0.</summary>
    static double Sg(double x) => Math.Abs(x) < 0.05 || double.IsNaN(x) ? 0.0 : x;
    /// <summary>Perdite enormi (stazione chiusa da un ostacolo vicino) non hanno senso al decimo: sopra 300 dB si scrive «> 300».</summary>
    static string Db(double x) => double.IsNaN(x) ? "—" : x > 300 ? "> 300" : x.ToString("0.0", CultureInfo.CurrentCulture);
    /// <summary>Nome del clima radio e motivo della scelta, tradotti (le chiavi sono le frasi italiane di RadioClimate).</summary>
    static string ClimTr(string it) => it switch
    {
        "equatoriale" => L("equatoriale", "equatorial"),
        "continentale subtropicale" => L("continentale subtropicale", "continental subtropical"),
        "marittimo subtropicale" => L("marittimo subtropicale", "maritime subtropical"),
        "desertico" => L("desertico", "desert"),
        "continentale temperato" => L("continentale temperato", "continental temperate"),
        "marittimo temperato sulla terra" => L("marittimo temperato sulla terra", "maritime temperate overland"),
        "marittimo temperato sul mare" => L("marittimo temperato sul mare", "maritime temperate oversea"),
        "oltre 60° di latitudine" => L("oltre 60° di latitudine", "beyond 60° latitude"),
        "aria secca e poca pioggia" => L("aria secca e poca pioggia", "dry air and little rain"),
        "Ns alta e costante" => L("Ns alta e costante", "high, steady Ns"),
        "forte escursione stagionale" => L("forte escursione stagionale", "large seasonal swing"),
        "Ns alta, fascia subtropicale" => L("Ns alta, fascia subtropicale", "high Ns, subtropical belt"),
        "entrambi gli orizzonti sul mare" => L("entrambi gli orizzonti sul mare", "both horizons on the sea"),
        "escursione piccola, vicino al mare" => L("escursione piccola, vicino al mare", "small swing, near the sea"),
        "escursione stagionale media" => L("escursione stagionale media", "moderate seasonal swing"),
        "senza dati ERA5: latitudine e mare" => L("senza dati ERA5: latitudine e mare", "no ERA5 data: latitude and sea"),
        _ => it
    };

    static string RadioClimateName(LinkResult r) => RadioClimate.Name(r.RadioClim.Climate);

    static string ItmModeEn(string m) => m == "vista" ? "line of sight" : m == "diffrazione" ? "diffraction" : m == "troposcatter" ? "troposcatter" : m;

    /// <summary>Fumetti dei risultati: fonte e richiamo al manuale delle previsioni, per etichetta (anche come prefisso).</summary>
    static Dictionary<string, string> TipsDict
    {
        get
        {
            if (_tips == null || _tipsLang != Lang.Current) { _tips = BuildTips(); _tipsLang = Lang.Current; }
            return _tips;
        }
    }
    static Dictionary<string, string> _tips; static string _tipsLang;
    static Dictionary<string, string> BuildTips() => new Dictionary<string, string>
    {
        [L("Distanza / azimut", "Distance / azimuth")] = L("Distanza e azimut sul cerchio massimo (formula dell'emisenoverso) fra i due locatori; con 8–10 caratteri la posizione è precisa a pochi metri. Manuale delle previsioni, § 7.", "Great-circle distance and azimuth (haversine) between the locators; 8–10 characters give a position to a few metres. Forecast manual, § 7."),
        [L("Antenne sul mare TX / RX", "Antennas above sea TX / RX")] = L("Quota del suolo da Copernicus GLO-30 (ESA/Airbus, 1\", scaricato dal registro aperto di AWS) più l'altezza dal suolo; con locatore a 4–6 caratteri vale la quota sul mare indicata. Manuale delle previsioni, § 7.", "Ground height from Copernicus GLO-30 (ESA/Airbus, 1\", AWS open data) plus height above ground; with a 4–6 character locator the stated height above sea is used. Forecast manual, § 7."),
        [L("Raggio equivalente k", "Effective radius k")] = L("k = 157 / (157 + ΔN), con ΔN la variazione di rifrattività nel primo km dai profili GFS lungo la tratta (ITU-R P.452 § 4.3, ITU-R P.834). Limitato fra 0,6 e 4. Manuale delle previsioni, § 8.", "k = 157 / (157 + ΔN), ΔN being the refractivity change in the first km from GFS profiles along the path (ITU-R P.452 § 4.3, ITU-R P.834). Limited to 0.6–4. Forecast manual, § 8."),
        [L("In vista ottica", "Line of sight")] = L("Metodo di Bullington sul profilo DEM 30 m con la curvatura data da k (ITU-R P.452 § 4.2.1). Manuale delle previsioni, § 8.", "Bullington method on the DEM 30 m profile with the curvature given by k (ITU-R P.452 § 4.2.1). Forecast manual, § 8."),
        [L("1ª zona di Fresnel", "1st Fresnel zone")] = L("Raggio F1 = √(λ·d1·d2/d); libera se lo spazio sopra il terreno è almeno 0,6 F1. Ostacoli: parametro ν e perdita J(ν) del bordo a coltello, ITU-R P.526 eq. 31. Manuale delle previsioni, § 8.", "Radius F1 = √(λ·d1·d2/d); clear if the space above ground is at least 0.6 F1. Obstacles: ν and knife-edge loss J(ν), ITU-R P.526 eq. 31. Forecast manual, § 8."),
        [L("Spazio libero", "Free space")] = L("Lfs = 92,44 + 20 log f(GHz) + 20 log d(km), ITU-R P.525. Manuale delle previsioni, § 8.", "Lfs = 92.44 + 20 log f(GHz) + 20 log d(km), ITU-R P.525. Forecast manual, § 8."),
        [L("Diffrazione (Bullington)", "Diffraction (Bullington)")] = L("Bullington sul profilo reale più la correzione di terra sferica «delta-Bullington» (ITU-R P.452-16 § 4.2, eq. 161–164) con la perdita sferica di ITU-R P.526 § 3. Manuale delle previsioni, § 8.", "Bullington on the real profile plus the spherical-earth delta-Bullington correction (ITU-R P.452-16 § 4.2, eq. 161–164) with ITU-R P.526 § 3 spherical loss. Forecast manual, § 8."),
        [L("Troposcatter (P.452)", "Troposcatter (P.452)")] = L("ITU-R P.452-16 eq. 45 al 50% del tempo, con distanza angolare θ dagli orizzonti, N0 dai profili GFS e perdita d'accoppiamento d'apertura dai guadagni DL6WU. Manuale delle previsioni, § 8.", "ITU-R P.452-16 eq. 45 at 50% of time, angular distance θ from the horizons, N0 from GFS profiles and aperture coupling loss from DL6WU gains. Forecast manual, § 8."),
        [L("Troposcatter, altri modelli", "Troposcatter, other models")] = L("NBS TN101 § 9 (Rice, Longley, Norton e Barsis, 1967: funzione d'attenuazione F(θd), funzione di guadagno in frequenza H0, Ns dei profili GFS, orizzonti dal profilo reale), ITU-R P.617-5 (mediana) con N0 e ΔN presi ogni ora dai profili GFS invece che dalle mappe climatologiche, e la formula del VHF/UHF Handbook RSGB (DL2FZN). La differenza fra i quattro modelli, P.452 compreso, è mostrata come incertezza, come fa TropoLink. Solo confronto. Manuale delle previsioni, § 8 bis.", "NBS TN101 § 9 (Rice, Longley, Norton and Barsis, 1967: attenuation function F(θd), frequency gain function H0, Ns from GFS profiles, horizons from the real profile), ITU-R P.617-5 (median) with N0 and ΔN taken hourly from GFS profiles instead of the climatological maps, and the RSGB VHF/UHF Handbook formula (DL2FZN). The spread of the four models, P.452 included, is shown as uncertainty, as TropoLink does. Check only. Forecast manual, § 8 bis."),
        [L("Meteo lungo la tratta", "Weather along path")] = L("Subsidenza: aria che scende (velocità verticale GFS a 850 e 700 hPa sotto −1 cm/s) con inversione o forte calo di K, +1,5 dB (Moler e Holden, J. Res. NBS 64D, 1960); aria in salita oltre +5 cm/s, −2 dB. Stabilità di Misme: ΔW del primo km rispetto all'atmosfera standard (Bean e Dutton cap. 6), solo senza condotto. Scirocco: vento da SE–S a 850 hPa di almeno 7 m/s con T850 ≥ 16 °C sul Mediterraneo (ARRL Handbook § 19.4). Aria-mare (sul mare): θ a 925 hPa oltre la SST di 4 K +1 dB, di 7 K +2 dB, +1 se il mare si è raffreddato di 1,5 °C nelle 72 ore prima; mare più caldo dell'aria a 2 m di 2 °C −1,5 dB, di 4 °C −3 dB (§ 9 quater). Condotto morbido: strato che non intrappola la banda ma con λmax almeno un terzo della lunghezza d'onda (Kerr, Hepburn). Persistenza: ore delle 24 precedenti sopra 13 dB, fino a +2 dB (VHF/UHF DX Book; Biancomano e Leyshon). Manuale delle previsioni, § 9 bis e 10.", "Subsidence: sinking air (GFS vertical velocity at 850 and 700 hPa below −1 cm/s) with an inversion or a strong K drop, +1.5 dB (Moler & Holden, J. Res. NBS 64D, 1960); rising air above +5 cm/s, −2 dB. Misme stability: first-km ΔW against the standard atmosphere (Bean & Dutton ch. 6), only without a duct. Scirocco: SE–S wind at 850 hPa of at least 7 m/s with T850 ≥ 16 °C over the Mediterranean (ARRL Handbook § 19.4). Forecast manual, § 9 bis."),
        [L("Probabilità per periodo", "Probability per period")] = L("Probabilità che un periodo (una trasmissione FT8, un cambio in SSB) superi la soglia del modo, con l'evanescenza entro l'ora come distribuzione normale: Φ(margine/σ). Bray (QST, novembre 1961, p. 39): oltre circa 100 miglia l'affievolimento entro l'ora ha un'ampiezza di 13,5 dB, cioè circa 7 dB sotto e 7 sopra la media; sotto le 100 miglia cala quasi in linea retta (3,5 dB a 50 miglia). Preso ±7 dB come ±2σ: σ = 3,4 dB oltre 160 km, proporzionale alla distanza sotto. Per un collegamento «solido» Bray toglie 7 dB dal bilancio (qui circa 98%). Non comprende l'incertezza del modello, che è più grande. Manuale delle previsioni, § 12.", "Probability that a period (one FT8 transmission, one SSB over) exceeds the mode threshold, with within-the-hour fading as a normal distribution: Φ(margin/σ). Bray (QST, November 1961, p. 39): beyond about 100 miles the within-the-hour fade amplitude is 13.5 dB, i.e. about 7 dB below and 7 above the average; below 100 miles it drops almost linearly (3.5 dB at 50 miles). Taking ±7 dB as ±2σ: σ = 3.4 dB beyond 160 km, proportional to distance below. For «solid» copy Bray subtracts 7 dB from the budget (about 98% here). Model uncertainty, which is larger, is not included. Forecast manual, § 12."),

        [L("Puntamento consigliato", "Recommended heading")] = L("Dove puntare l'antenna quando il corrispondente non si raggiunge bene in diretta. Il programma fa il giro dell'orizzonte ogni 5° e prende in ogni direzione il punto del terreno illuminato dall'antenna (sopra 100 m, fra 1 e 60 km); con una stima rapida sceglie i 4 più promettenti e per questi calcola per intero la tratta dal diffusore al corrispondente. Se la via migliore costa meno del diretto, indica quell'azimut. Stima grossolana (±10 dB): da verificare in aria. Manuale delle previsioni, § 10 bis.", "Where to point the antenna when the other station cannot be reached well directly. The program sweeps the horizon every 5° and in each direction takes the terrain point lit by the antenna (above 100 m, 1–60 km); a quick estimate picks the 4 most promising and for these the full path from the scatterer to the other station is computed. If the best way costs less than direct, that azimuth is shown. Rough estimate (±10 dB): check on air. Forecast manual, § 10 bis."),
        [L("Via monte", "Via mountain")] = L("Con il corrispondente chiuso dietro l'orizzonte, si possono puntare le antenne su un rilievo vicino ben visibile: il versante illuminato diffonde il segnale. Tratta 1 stazione → rilievo nello spazio libero; tratta 2 dal rilievo al corrispondente, calcolata come se il rilievo trasmettesse (stessa previsione); conversione con l'equazione del radar bistatico, σ = σ0·A con σ0 = −15 dB e A l'area illuminata dal fascio (al massimo 20 km²). Si prova tutto il giro dell'orizzonte ogni 5°: i 4 punti più promettenti (sopra 100 m, fra 1 e 60 km) si calcolano per intero. Stima grossolana: ±10 dB. Manuale delle previsioni, § 10 bis.", "With the other station closed behind the horizon, the antennas can be aimed at a nearby, clearly visible mountain: the lit slope scatters the signal. Leg 1 station → mountain in free space; leg 2 from the mountain to the other station, computed as if the mountain transmitted (same forecast); conversion with the bistatic radar equation, σ = σ0·A with σ0 = −15 dB and A the area lit by the beam (at most 20 km²). The whole horizon is swept every 5°: the 4 most promising points (above 100 m, 1–60 km) are computed in full. Rough estimate: ±10 dB. Forecast manual, § 10 bis."),
        [L("ITM (Longley-Rice)", "ITM (Longley-Rice)")] = L("Secondo calcolo indipendente della perdita in atmosfera normale, con il modello NTIA Irregular Terrain Model 1.2.2 (codice ufficiale del governo USA tradotto in C#) sullo stesso profilo DEM 30 m: vista con riflessione dal suolo, diffrazione (spigolo e terra sferica pesati sulla rugosità Δh) e troposcatter, con il clima radio del TN101 scelto dai dati ERA5 (riga «Clima radio») e N0 dalla rifrattività media del luogo, polarizzazione orizzontale. Perdita superata nel 50% del tempo, e quella che si ha nel 10% e nell'1% del tempo migliore. Non modella i condotti: la differenza con P.452 dà un'idea dell'incertezza della linea di base. Manuale delle previsioni, § 10 quater.", "Second independent loss calculation in a normal atmosphere, with the NTIA Irregular Terrain Model 1.2.2 (official US government code translated to C#) on the same DEM 30 m profile: line of sight with ground reflection, diffraction (knife edge and spherical earth weighted by roughness Δh) and troposcatter, with the TN101 radio climate chosen from ERA5 data («Radio climate» line) and N0 from the local mean refractivity, horizontal polarisation. Loss for 50% of the time, and the one reached in the best 10% and 1% of the time. It does not model ducts: the difference with P.452 hints at the uncertainty of the baseline. Forecast manual, § 10 quater."),
        [L("Clima radio (TN101)", "Radio climate (TN101)")] = L("Clima radio della tratta secondo NBS TN101 § 10.2, scelto dal punto medio con tre anni di dati giornalieri della rianalisi ERA5 (Open-Meteo): rifrattività al suolo Ns media e sua escursione nell'anno, umidità, pioggia, latitudine, mare sulla tratta e orizzonti sul mare. Y è la variabilità nel tempo del TN101 § 10 rispetto alla mediana (curve dell'ITM): quanti dB si guadagnano nel 10% e nell'1% del tempo migliore e quanti se ne perdono nel 90%. È statistica di lungo periodo: non cambia la perdita prevista, che segue il tempo di oggi. I dati si scaricano una volta per ogni cella di 0,5° (cartella Dati/CLIMA); senza rete si usa una regola di riserva con latitudine e mare. Manuale delle previsioni, § 10 sexies.", "Radio climate of the path according to NBS TN101 § 10.2, chosen at the midpoint from three years of daily ERA5 reanalysis data (Open-Meteo): mean surface refractivity Ns and its yearly swing, humidity, rain, latitude, sea along the path and horizons on the sea. Y is the TN101 § 10 time variability relative to the median (ITM curves): how many dB are gained in the best 10% and 1% of the time and how many are lost in 90%. It is long-term statistics: it does not change the predicted loss, which follows today's weather. Data are downloaded once per 0.5° cell (Dati/CLIMA folder); without network a fallback rule with latitude and sea is used. Forecast manual, § 10 sexies."),
        [L("Dal monte, senza perdita", "From the peak, lossless")] = L("Opzione «Via monte senza perdita fino al monte»: la tua stazione è portata sul punto migliore trovato nel giro d'orizzonte (antenna a 10 m sopra la cima, stessa potenza, antenna e cavo) e l'abbattimento fra te e il punto è considerato nullo. Conta solo la tratta dal punto al corrispondente, calcolata con lo stesso modello (strati, condotti, diffrazione, ITM). È un limite ottimistico: dice se la direzione si apre quando il monte rilancia bene il segnale. Locatore del punto a 10 caratteri. Manuale delle previsioni, § 10 bis.", "«Via mountain lossless to the peak» option: your station is moved to the best point found in the horizon sweep (antenna 10 m above the summit, same power, antenna and cable) and the loss between you and the point is taken as zero. Only the leg from the point to the other station counts, computed with the same model (layers, ducts, diffraction, ITM). It is an optimistic bound: it tells whether the direction opens if the mountain relaunches the signal well. 10-character locator of the point. Forecast manual, § 10 bis."),
        [L("Rilievi vicini (tetto 6 dB)", "Nearby terrain (6 dB cap)")] = L("Criterio dell'autore: i rilievi entro 20 km da ciascuna stazione, visti in ottica, possono aggiungere al troposcatter al massimo 6 dB. L'angolo d'orizzonte dovuto a loro si limita a quello dei rilievi lontani più 10,5 mrad (P.452 conta 0,573 dB per mrad). La riga dice quanti dB si sono tolti rispetto a P.452 puro. Manuale delle previsioni, § 8.", "Author's rule: terrain within 20 km of each station, seen in line of sight, can add at most 6 dB to troposcatter. Its horizon angle is limited to that of distant terrain plus 10.5 mrad (P.452 counts 0.573 dB per mrad). The line shows how many dB were removed versus plain P.452. Forecast manual, § 8."),
        [L("Uscita dal condotto", "Duct exit")] = L("Quando il condotto che intrappola la banda finisce prima del corrispondente: dal punto d'uscita, con un'antenna virtuale a metà del condotto, il tratto finale fino al corrispondente si calcola con l'ITM (eccesso sopra lo spazio libero, 50% del tempo). Totale: spazio libero + aggancio del TX (o diffrazione d'ingresso) + attenuazione residua γd nel condotto + tratto finale. Se è più bassa della perdita prevista diventa il meccanismo. Manuale delle previsioni, § 10 quater.", "When the duct trapping the band ends before the other station: from the exit point, with a virtual antenna at mid-duct, the final leg to the other station is computed with ITM (excess over free space, 50% of the time). Total: free space + TX coupling (or entry diffraction) + residual attenuation γd in the duct + final leg. If lower than the predicted loss it becomes the mechanism. Forecast manual, § 10 quater."),
        [L("Ingresso nel condotto", "Duct entry")] = L("Quando il condotto che intrappola la banda comincia lontano, oltre l'orizzonte della stazione: perdita per portare il segnale fino al suo inizio, a metà del condotto, per diffrazione (spigolo principale del terreno DEM 30 m con il parametro di Fresnel ν, ITU-R P.526, e terra sferica liscia: il peggiore dei due), più il percorso dentro il condotto (spazio libero, attenuazione residua γd di P.452 e accoppiamento del corrispondente). Se è più bassa della perdita prevista diventa il meccanismo. Manuale delle previsioni, § 10 ter.", "When the duct trapping the band starts far away, beyond the station horizon: loss to bring the signal to its start, at mid-duct, by diffraction (main DEM 30 m terrain edge with Fresnel parameter ν, ITU-R P.526, and smooth spherical earth: the worse of the two), plus the path inside the duct (free space, P.452 residual attenuation γd and coupling of the other station). If lower than the predicted loss it becomes the mechanism. Forecast manual, § 10 ter."),
        [L("Modi digitali", "Digital modes")] = L("S/N in 2500 Hz confrontato con le soglie misurate al 50% di decodifica, senza informazione a priori: FT8 −21 dB e FT4 −17,5 dB; in troposcatter, con l'evanescenza, FT8 −18,6 e FT4 −15,2 dB (Franke, Somerville e Taylor, QEX 2020). Q65-15C −22,2, Q65-30B −24,8, Q65-60A −27,6 dB (K1JT e altri, guida rapida di Q65, 2021): le lettere B e C hanno toni 2 e 4 volte più larghi, con la stessa soglia quando l'allargamento Doppler è piccolo; in aircraft scatter, dove il Doppler supera i toni di 60A (1,7 Hz), sono meglio 30B o 15C. JT65A −25 dB (W3SZ 2019). La decodifica AP (nominativo già noto o fine QSO) dà circa 2 dB in più per FT8 e da 1,5 a 2,6 dB per Q65: non è compresa nella soglia. ✓ sopra la soglia, ✗ sotto. Manuale delle previsioni, § 12.", "S/N in 2500 Hz against thresholds measured at 50% decoding, without a priori information: FT8 −21 dB and FT4 −17.5 dB; in troposcatter, with fading, FT8 −18.6 and FT4 −15.2 dB (Franke, Somerville & Taylor, QEX 2020). Q65-15C −22.2, Q65-30B −24.8, Q65-60A −27.6 dB (K1JT et al., Q65 quick-start guide, 2021): letters B and C have tones 2 and 4 times wider, with the same threshold when Doppler spread is small; in aircraft scatter, where Doppler exceeds the 60A tones (1.7 Hz), 30B or 15C are better. JT65A −25 dB (W3SZ 2019). AP decoding (call already known or end of QSO) gives about 2 dB more for FT8 and 1.5 to 2.6 dB for Q65: it is not included in the threshold. ✓ above, ✗ below. Forecast manual, § 12."),
        [L("Sorgente dei dati", "Data source")] = L("Modello e servizio che hanno dato i profili: GFS da Open-Meteo o da NOMADS (NOAA, file GRIB2), ICON-EU (DWD) o ECMWF IFS da Open-Meteo, oppure l'archivio delle previsioni per i casi storici. Manuale delle previsioni, § 3 bis.", "Model and service that supplied the profiles: GFS from Open-Meteo or NOMADS (NOAA, GRIB2 files), ICON-EU (DWD) or ECMWF IFS from Open-Meteo, or the forecast archive for historical cases. Forecast manual, § 3 bis."),
        [L("Troposcatter pomeridiano", "Afternoon troposcatter")] = L("Di giorno sulla terra il sole rimescola l'aria e alla cima dello strato limite l'aria umida incontra quella secca: lì la turbolenza dell'indice di rifrazione è massima. Se quella cima arriva entro 500 m dalla base del volume comune, il troposcatter guadagna fino a 3 dB (a metà fra 500 e 1000 m). Solo con rilievi lungo la tratta, volume comune sulla terra e sole alto. Dalle osservazioni di IK3XTV sulle aperture transalpine pomeridiane; valore provvisorio. Manuale delle previsioni, § 8 ter.", "By day over land the sun mixes the air, and at the top of the boundary layer moist air meets dry air: refractive-index turbulence peaks there. If that top comes within 500 m of the common-volume base, troposcatter gains up to 3 dB (half between 500 and 1000 m). Only with relief along the path, common volume over land and high sun. From IK3XTV's afternoon trans-Alpine observations; provisional value. Forecast manual, § 8 ter."),
        [L("Volume comune", "Common volume")] = L("Base del volume di scatter: dove si incrociano i raggi radenti delle due stazioni, con gli angoli d'orizzonte dal profilo DEM 30 m e il raggio equivalente k·6371 km. Con orizzonti piatti vale d²/(8·ae): circa 1,3 km a 300 km, 3,7 km a 500 km, 9,4 km a 800 km; più è alto, più l'aria è secca e rarefatta e lo scatter è debole. Accanto: rifrattività, gradiente e umidità del GFS a quella quota, e la distanza equivalente di Bray (QST, novembre 1961: ogni grado d'orizzonte vale circa 111 km). Manuale delle previsioni, § 8 bis.", "Base of the scatter volume: where the grazing rays of the two stations cross, using DEM 30 m horizon angles and the effective radius k·6371 km. With flat horizons it is d²/(8·ae): about 1.3 km at 300 km, 3.7 km at 500 km, 9.4 km at 800 km; the higher, the drier and thinner the air and the weaker the scatter. Also: GFS refractivity, gradient and humidity at that height, and Bray's equivalent distance (QST, November 1961: each degree of horizon is worth about 111 km). Forecast manual, § 8 bis."),
        [L("Equazione parabolica", "Parabolic equation")] = L("Calcolo di campo con l'equazione parabolica (split-step di Fourier, come PETOOL e il framework wave-propagation di M. Lytaev, MIT): l'onda avanza lungo la tratta nel profilo di rifrattività modificata M del GFS, punto per punto, con i salti stimati dei condotti potenziali, sopra il terreno DEM 30 m a gradini. Vede da sé condotti, condotti che perdono e diffrazione; il troposcatter si somma a parte. «Guadagno del profilo» = stessa tratta con atmosfera standard meno profilo previsto. Solo confronto. Manuale delle previsioni, § 11 bis.", "Field calculation with the parabolic equation (split-step Fourier, as in PETOOL and M. Lytaev's wave-propagation framework, MIT): the wave advances along the path through the GFS modified-refractivity profile M, point by point, with the estimated jumps of potential ducts, over stepped DEM 30 m terrain. It captures ducts, leaky ducts and diffraction by itself; troposcatter is added separately. «Profile gain» = same path in a standard atmosphere minus the forecast profile. Check only. Forecast manual, § 11 bis."),
        [L("Senza tropo", "Without tropo")] = L("Somma delle potenze di diffrazione e troposcatter, mai sotto lo spazio libero: la perdita con atmosfera normale. Manuale delle previsioni, § 8.", "Power sum of diffraction and troposcatter, never below free space: loss in a normal atmosphere. Forecast manual, § 8."),
        [L("Strato fondante", "Governing layer")] = L("Lo strato di pressione che resta continuo più a lungo lungo la tratta, con condotti di almeno 40 m (Indermuehle e Suzuki, PASA 2026). Soglie per strato: Bean e Dutton, NBS Monograph 92, tab. 6.5. Manuale delle previsioni, § 9.", "The pressure layer that stays continuous longest along the path, with ducts at least 40 m thick (Indermuehle & Suzuki, PASA 2026). Layer thresholds: Bean & Dutton, NBS Monograph 92, table 6.5. Forecast manual, § 9."),
        [L("Continuità sulla tratta", "Continuity along path")] = L("Tratto più lungo in cui lo stesso strato è presente su punti GFS consecutivi; la frazione moltiplica il guadagno. Manuale delle previsioni, § 9.", "Longest stretch where the same layer is present at consecutive GFS points; the fraction multiplies the gain. Forecast manual, § 9."),
        [L("Terra coperta dallo strato", "Land covered by layer")] = L("Sul mare il condotto c'è quasi sempre: decide il tratto di terra (Indermuehle e Suzuki 2026, ricezioni AIS a 162 MHz: frazione di terra in condotto +67%). Se la terra supera il 10% si usa il minimo fra continuità e copertura della terra. Manuale delle previsioni, § 9.", "Over sea a duct is almost always there: the land part decides (Indermuehle & Suzuki 2026, AIS at 162 MHz: land duct fraction +67%). With more than 10% land the minimum of continuity and land coverage is used. Forecast manual, § 9."),
        [L("Quota della cima", "Top height")] = L("Cima e base dello strato lungo il tratto continuo, dai livelli GFS 1000–500 hPa con le quote ipsometriche (temperatura virtuale). Manuale delle previsioni, § 9.", "Layer top and base along the continuous stretch, from GFS 1000–500 hPa levels with hypsometric heights (virtual temperature). Forecast manual, § 9."),
        [L("Inclinazione", "Tilt")] = L("Pendenza della cima dello strato lungo la tratta, regressione lineare in m/km. Manuale delle previsioni, § 9.", "Slope of the layer top along the path, linear regression in m/km. Forecast manual, § 9."),
        [L("Deficit / λ massima", "Deficit / max λ")] = L("Deficit di M del condotto e lunghezza d'onda massima intrappolata, Kerr 1951 eq. 17 (λmax ≈ 2√2·(2/3)·√(ΔM·10⁻⁶)·d). Una banda resta nel condotto solo se λ ≤ λmax. Manuale delle previsioni, § 10.", "Duct M deficit and maximum trapped wavelength, Kerr 1951 eq. 17 (λmax ≈ 2√2·(2/3)·√(ΔM·10⁻⁶)·d). A band stays in the duct only if λ ≤ λmax. Forecast manual, § 10."),
        [L("Calcolo A (GFS, salto in 50 m)", "Calc A (GFS, 50 m jump)")] = L("Condotto potenziale: il calo di N oltre il normale fra due livelli GFS concentrato in 50 m, se l'aria è stabile (gradiente < 3 K/km) e più secca sopra (rapporto di umidità < 0,8). Manuale delle previsioni, § 10.", "Potential duct: the excess N drop between two GFS levels concentrated in 50 m, if the air is stable (lapse < 3 K/km) and drier above (humidity ratio < 0.8). Forecast manual, § 10."),
        [L("Calcolo B (P.453, spessore", "Calc B (P.453, thickness")] = L("Stesso salto distribuito sullo spessore climatologico dei condotti di ITU-R P.453 (mappe digitali a 1,5°, © ITU, uso personale e non commerciale). Manuale delle previsioni, § 10.", "Same jump spread over the ITU-R P.453 climatological duct thickness (1.5° digital maps, © ITU, personal non-commercial use). Forecast manual, § 10."),
        [L("Usato il peggiore", "Worst used")] = L("Per deficit e λmax si tiene il valore più basso fra A e B. Anomalia = deficit A / intensità tipica P.453 del punto. Manuale delle previsioni, § 10.", "For deficit and λmax the lower of A and B is kept. Anomaly = deficit A / typical P.453 strength at the point. Forecast manual, § 10."),
        [L("Terreno dentro lo strato", "Terrain inside layer")] = L("Chilometri in cui il terreno DEM 30 m sale sopra la base dello strato: lì il condotto è interrotto o deviato. Manuale delle previsioni, § 9.", "Kilometres where DEM 30 m terrain rises above the layer base: the duct is broken or deflected there. Forecast manual, § 9."),
        [L("Antenne e condotto", "Antennas vs duct")] = L("Posizione delle antenne rispetto al condotto: dentro 3 dB, fuori 3 dB più 1 dB ogni 10 m, al massimo 40 dB. Stima empirica dell'accoppiamento. Manuale delle previsioni, § 10.", "Antenna position relative to the duct: inside 3 dB, outside 3 dB plus 1 dB per 10 m, at most 40 dB. Empirical coupling estimate. Forecast manual, § 10."),
        [L("Attenuazione residua", "Residual attenuation")] = L("Attenuazione nel condotto γd = 5·10⁻⁵·ae·f^(1/3) dB/mrad sulla distanza angolare, ITU-R P.452-16 eq. 49. Manuale delle previsioni, § 10.", "In-duct attenuation γd = 5·10⁻⁵·ae·f^(1/3) dB/mrad over the angular distance, ITU-R P.452-16 eq. 49. Forecast manual, § 10."),
        [L("Affidabilità", "Confidence")] = L("Quanto fidarsi del guadagno previsto: alta, media o bassa. È una somma di punti, non una probabilità: accordo fra i modelli (perdita prevista contro P.452 con i condotti ed equazione parabolica, linea di base contro ITM: fino a 3 dB +1, oltre 8 dB −1), anticipo (entro 24 ore +1, oltre 72 −1), continuità dello strato sulla tratta (70% +1, sotto il 30% −1) e sua persistenza (+1), verifica del GFS con il radiosondaggio più vicino (±1) e conferme dal vivo lungo la tratta nell'ultima ora e mezza (cluster, PSKReporter, APRS, FM-DX: 1–2 +1, 3 o più +2; aperture con un guadagno previsto quasi nullo −1). Alta da 3 punti, media da 0 a 2, bassa sotto lo zero. Manuale delle previsioni, § 10 septies.", "How far to trust the predicted gain: high, medium or low. It is a sum of points, not a probability: model agreement (predicted loss against P.452 with ducts and the parabolic equation, baseline against ITM: within 3 dB +1, over 8 dB −1), lead time (within 24 hours +1, over 72 −1), layer continuity along the path (70% +1, under 30% −1) and its persistence (+1), GFS check against the nearest radiosonde (±1) and live confirmations along the path in the last hour and a half (cluster, PSKReporter, APRS, FM-DX: 1–2 +1, 3 or more +2; openings with an almost nil predicted gain −1). High from 3 points, medium from 0 to 2, low below zero. Forecast manual, § 10 septies."),
        [L("Verifica con radiosonde", "Radiosonde check")] = L("Confronto fra i radiosondaggi reali della stazione più vicina (archivio IGRA v2 della NOAA, lanci delle 00 e 12 UTC degli ultimi 15 giorni; l'archivio si aggiorna ogni pochi giorni) e il GFS d'archivio alla stessa ora e nello stesso punto (Open-Meteo, previsioni storiche), con la stessa analisi del programma: quante volte il GFS ha visto un condotto osservato (M che cala con la quota sotto i 3000 m, almeno 2 unità M), i falsi allarmi e lo scarto medio del gradiente di rifrattività nel primo km. Dice quanto il modello vede bene i condotti qui, in questi giorni. Dati nella cartella Dati/IGRA. Manuale delle previsioni, § 10 septies.", "Comparison of the real radiosonde launches of the nearest station (NOAA IGRA v2 archive, 00 and 12 UTC launches of the last 15 days; the archive is updated every few days) with archived GFS at the same time and place (Open-Meteo historical forecasts), with the program's own analysis: how often GFS saw an observed duct (M decreasing with height below 3000 m, at least 2 M units), the false alarms and the mean error of the refractivity gradient in the first km. It tells how well the model sees ducts here, these days. Data in the Dati/IGRA folder. Forecast manual, § 10 septies."),
        [L("Guadagno tropo", "Tropo gain")] = L("Guadagno dello strato (10–25 dB secondo Bean e Dutton e il deficit del condotto) per la frazione usata; −10 dB con sub-rifrazione diffusa. Manuale delle previsioni, § 9.", "Layer gain (10–25 dB from Bean & Dutton and the duct deficit) times the fraction used; −10 dB with widespread sub-refraction. Forecast manual, § 9."),
        [L("Stima prudente / aggressiva", "Cautious / aggressive estimate")] = L("Prudente: soglia di super-rifrazione di Bean e Dutton (100 N/km nello strato 1000–850 hPa). Aggressiva: soglia classica di super-rifrazione (79 N/km, k ≈ 2). Con un condotto che intrappola la banda le due stime coincidono. Manuale delle previsioni, § 9 ter.", "Cautious: Bean and Dutton super-refraction threshold (100 N/km in the 1000–850 hPa layer). Aggressive: classic super-refraction threshold (79 N/km, k ≈ 2). With a duct trapping the band both are equal. Forecast manual, § 9 ter."),
        [L("Correzioni 1.3.2", "1.3.2 corrections")] = L("Peso del mare (μ1 di ITU-R P.452: più lungo il tratto continuo di terra, meno condotti; × 0,8–1,2), quota delle stazioni rispetto al condotto anche quando copre solo parte della tratta, cima dello strato limite del GFS sopra le creste (IT9GSF, +1,5 dB al massimo), alta pressione estesa con vento debole (+1 dB). Manuale delle previsioni, § 9 ter.", "Sea weight (ITU-R P.452 μ1: the longer the continuous land section, the fewer ducts; × 0.8–1.2), station height vs duct also when it covers only part of the path, GFS boundary-layer top above the ridges (IT9GSF, up to +1.5 dB), broad high pressure with light wind (+1 dB). Forecast manual, § 9 ter."),
        [L("Perdita prevista", "Predicted loss")] = L("Perdita senza tropo meno il guadagno tropo, oppure la perdita nel condotto se lo strato copre almeno l'80% della tratta; mai sotto lo spazio libero. Manuale delle previsioni, § 8–10.", "Loss without tropo minus tropo gain, or the in-duct loss if the layer covers at least 80% of the path; never below free space. Forecast manual, § 8–10."),
        [L("Confronto P.452 (p 20%)", "P.452 check (p 20%)")] = L("ITU-R P.452-16 § 4.5 (condotti e riflessione su strati) con il ΔN mediano del GFS e p = 20% come costante di calibrazione, come in Indermuehle e Suzuki 2026. Include Alf, l'accoppiamento empirico sotto 0,5 GHz. Solo confronto. Manuale delle previsioni, § 11.", "ITU-R P.452-16 § 4.5 (ducting and layer reflection) with GFS median ΔN and p = 20% as calibration constant, as in Indermuehle & Suzuki 2026. Includes Alf, the empirical coupling loss below 0.5 GHz. Check only. Forecast manual, § 11."),
        [L("Tempo di risposta", "Response time")] = L("Tempo dal clic al risultato, per tappe: profili GFS, terreno DEM 30 m, calcolo. Il dettaglio è nel registro alle righe TEMPI. Manuale delle previsioni, § 13.", "Time from click to result, by stage: GFS profiles, DEM 30 m terrain, computation. Details in the log lines TEMPI. Forecast manual, § 13."),
        [L("EIRP", "EIRP")] = L("Potenza meno perdita del cavo più guadagno dell'antenna TX (Yagi DL6WU: circa 9,4 + 7,8 log(boom/λ) dBd, cioè 2,35 dB per raddoppio del boom, VHF Communications 3/1982). Manuale delle previsioni, § 12.", "Power minus cable loss plus TX antenna gain (DL6WU Yagi: about 9.4 + 7.8 log(boom/λ) dBd, i.e. 2.35 dB per boom doubling, VHF Communications 3/1982). Forecast manual, § 12."),
        [L("Antenne TX / RX", "Antennas TX / RX")] = L("Guadagno delle Yagi DL6WU dalla lunghezza del boom (in dBi = dBd + 2,15). È una stima prudente: le Yagi ottimizzate misurate dal NBS (Viezbicke, TN 688, 1976) danno 1–1,7 dB in più fra 0,8 e 4,2 λ di boom. Manuale delle previsioni, § 12.", "DL6WU Yagi gain from boom length (dBi = dBd + 2.15). A conservative estimate: optimised Yagis measured by NBS (Viezbicke, TN 688, 1976) give 1–1.7 dB more between 0.8 and 4.2 λ of boom. Forecast manual, § 12."),
        [L("Segnale ricevuto", "Received signal")] = L("EIRP − perdita prevista + guadagno RX − cavo RX, all'ingresso del ricevitore. S-meter IARU VHF/UHF: S9 = −93 dBm, 6 dB per unità (IARU R1, raccomandazione sugli S-meter). Manuale delle previsioni, § 12.", "EIRP − predicted loss + RX gain − RX cable, at the receiver input. IARU VHF/UHF S-meter: S9 = −93 dBm, 6 dB per unit (IARU R1 S-meter recommendation). Forecast manual, § 12."),
        [L("Rumore (P.372)", "Noise (P.372)")] = L("Rumore esterno ITU-R P.372: galattico Fa = 52 − 23 log f, artificiale Fa = c − d log f secondo l'ambiente; Tsys = Ta + Tpre + [290(Lc−1) + 290(Fr−1)Lc]/Gpre ai morsetti d'antenna, con il preamplificatore in antenna fisso (NF 0,8 dB, guadagno 20 dB) davanti al cavo e alla radio (NF Fr, di base 6 dB). Manuale delle previsioni, § 12.", "External noise ITU-R P.372: galactic Fa = 52 − 23 log f, man-made Fa = c − d log f by environment; Tsys = Ta + Tpre + [290(Lc−1) + 290(Fr−1)Lc]/Gpre at the antenna terminals, with the fixed mast-head preamplifier (NF 0.8 dB, gain 20 dB) ahead of the cable and the radio (NF Fr, 6 dB by default). Forecast manual, § 12."),
        [L("Rumore in SSB", "SSB noise")] = L("k·Tsys·B nella banda SSB impostata (k = 1,38·10⁻²³ J/K). Manuale delle previsioni, § 12.", "k·Tsys·B in the set SSB bandwidth (k = 1.38·10⁻²³ J/K). Forecast manual, § 12."),
        ["S/N"] = L("Rapporto segnale/rumore ai morsetti d'antenna nella banda di ogni modo, confrontato con la soglia impostata: verde sopra, rosso sotto. Soglie tipiche: SSB 6 dB, CW 0 dB in 500 Hz, FT8 −21 dB in 2500 Hz (WSJT-X). Manuale delle previsioni, § 12.",
                    "Signal-to-noise at the antenna terminals in each mode's bandwidth, against the set threshold: green above, red below. Typical: SSB 6 dB, CW 0 dB in 500 Hz, FT8 −21 dB in 2500 Hz (WSJT-X). Forecast manual, § 12."),
    };

    /// <summary>1.4 — Testo della riga «Affidabilità»: grado e indizi che lo hanno deciso.</summary>
    public static string ConfidenceText(ConfidenceResult c)
    {
        var g = c.Grade == 2 ? L("alta", "high") : c.Grade == 1 ? L("media", "medium") : L("bassa", "low");
        var p = new List<string>();
        foreach (var (k, pts) in c.Parts)
        {
            string s = k switch
            {
                "models" => L("modelli d'accordo entro {0:0.0} dB", "models agree within {0:0.0} dB", c.ModelSpreadDb),
                "lead" => c.LeadHours <= 24 ? L("entro 24 ore", "within 24 hours") : L("{0:0} ore d'anticipo", "{0:0} hours ahead", c.LeadHours),
                "layer" => L("strato sul {0:0}% della tratta", "layer over {0:0}% of path", c.LayerFrac * 100),
                "persist" => L("strato persistente", "persistent layer"),
                "sonde" => L("radiosonde", "radiosondes"),
                "live" => c.LiveContradicts ? L("aperture in corso non previste", "openings in progress not forecast") : L("{0} conferme dal vivo", "{0} live confirmations", c.Live),
                _ => k
            };
            if (k == "models" && pts < 0) s = L("modelli in disaccordo ({0:0.0} dB)", "models disagree ({0:0.0} dB)", c.ModelSpreadDb);
            p.Add(s + $" ({pts:+0;-0})");
        }
        return g + $" ({c.Score:+0;-0;0})" + (p.Count > 0 ? " · " + string.Join(" · ", p) : "");
    }

    /// <summary>1.4 — Testo della riga «Verifica con radiosonde».</summary>
    public static string SondeText(SondeReport s)
    {
        int n = s.Hits + s.Misses + s.FalseAlarms + s.BothNo;
        return L("{0} a {1:0} km, {2} lanci: condotti osservati {3}, visti dal GFS {4}, falsi allarmi {5} · gradiente GFS − sonda {6:+0.0;-0.0} N/km (RMS {7:0.0})",
                 "{0} at {1:0} km, {2} launches: observed ducts {3}, seen by GFS {4}, false alarms {5} · GFS − sonde gradient {6:+0.0;-0.0} N/km (RMS {7:0.0})",
                 s.StationName, s.Km, n, s.Hits + s.Misses, s.Hits, s.FalseAlarms, s.DnBias, s.DnRms);
    }

    /// <summary>Intestazione dei risultati.</summary>
    public static string Header(LinkResult r, DateTime t) => L("Risultato", "Result") + $" · {r.FreqMHz:0.#} MHz · {t:dd/MM HH}:00 UTC";

    /// <summary>Riga della sorgente dei dati (da mettere in testa ai risultati).</summary>
    public static (string Label, string Value) SourceLine(OwnForecast own) =>
        (L("Sorgente dei dati", "Data source"), own == null ? "—" :
            (own.Hist != null ? L("archivio Open-Meteo, caso ", "Open-Meteo archive, case ") + own.Hist.Name + " · " : "") + WxSources.Name(own.UsedSource) + (own.UsedDetail != "" ? $" ({own.UsedDetail})" : ""));

    /// <summary>Righe dei risultati (etichetta, valore, tono, grassetto) uguali per tutte le finestre; le note hanno l'etichetta vuota.</summary>
    public static List<(string Label, string Value, FcTone Tone, bool Bold)> Lines(LinkResult r, double reqSsb, double reqCw, double reqFt8, OwnForecast own = null, ConfidenceResult conf = null)
    {
        var res = new List<(string, string, FcTone, bool)>();
        void Line(string a, string b, FcTone c = FcTone.Normal, bool bold = false) => res.Add((a, b, c, bold));
        void Note(string n) => res.Add(("", n, FcTone.Muted, false));
        if (own != null && r.ForecastUsed) { var (sl, sv) = SourceLine(own); Line(sl, sv, own.Hist != null ? FcTone.Accent : FcTone.Normal); }
        Line(L("Distanza / azimut", "Distance / azimuth"), $"{r.DistKm:0.0} km / {r.AzDeg:0}°");
        Line(L("Antenne sul mare TX / RX", "Antennas above sea TX / RX"), $"{r.HtxAsl:0} m / {r.HrxAsl:0} m");
        Line(L("Raggio equivalente k", "Effective radius k"), $"{r.K:0.00}" + (r.ForecastUsed ? " (GFS)" : " (4/3)"));
        Line(L("In vista ottica", "Line of sight"), r.Los ? L("sì", "yes") : L("no (ostacolato)", "no (obstructed)"));
        Line(L("1ª zona di Fresnel", "1st Fresnel zone"), double.IsNaN(r.FresnelMinRatio) ? "—" : (r.FresnelMinRatio >= 0.6 ? L("libera", "clear") : L("invasa", "obstructed")) + $" ({L("minimo", "min")} {r.FresnelMinRatio:0.0} F1)");
        foreach (var ob in r.Obstacles)
            Line("  " + (ob.hM < 1 ? L("curvatura (mare)", "earth bulge (sea)") : L("ostacolo", "obstacle")) + $" {ob.km:0.0} km",
                 (ob.hM < 1 ? L("rigonfiamento della terra", "earth bulge") : $"{ob.hM:0} m") + $" · {ob.ratio:0.0} F1 · ν {ob.nu:0.0}");
        Line(L("Spazio libero", "Free space"), $"{r.LfsDb:0.0} dB");
        Line(L("Diffrazione (Bullington)", "Diffraction (Bullington)"), $"{Db(r.LdiffDb)} dB (+{Db(r.LbullDb)})");
        Line(L("Troposcatter (P.452)", "Troposcatter (P.452)"), $"{Db(r.LscatDb)} dB (θ {r.ThetaMrad:0.0} mrad)" + (r.ThetaMrad > 300 ? L(" · orizzonte molto alto: un rilievo vicino chiude la direzione", " · very high horizon: nearby terrain blocks this direction") : ""));
        if (!double.IsNaN(r.NearTxMrad) || !double.IsNaN(r.NearRxMrad))
            Line(L("Rilievi vicini (tetto 6 dB)", "Nearby terrain (6 dB cap)"), string.Join(" · ", new[] {
                double.IsNaN(r.NearTxMrad) ? null : L("TX a {0:0.0} km, {1:0} mrad: −{2:0.0} dB", "TX at {0:0.0} km, {1:0} mrad: −{2:0.0} dB", r.NearTxKm, r.NearTxMrad, r.NearTxSavedDb),
                double.IsNaN(r.NearRxMrad) ? null : L("RX a {0:0.0} km, {1:0} mrad: −{2:0.0} dB", "RX at {0:0.0} km, {1:0} mrad: −{2:0.0} dB", r.NearRxKm, r.NearRxMrad, r.NearRxSavedDb) }.Where(x => x != null)));
        if (!double.IsNaN(r.RsgbDb))
            Line(L("Troposcatter, altri modelli", "Troposcatter, other models"), (double.IsNaN(r.Tn101Db) ? "" : $"TN101 {r.Tn101Db:0.0} · ") + (double.IsNaN(r.P617Db) ? "" : $"P.617 {r.P617Db:0.0} · ") + $"RSGB {r.RsgbDb:0.0} dB · " + L("incertezza", "uncertainty") + $" ±{r.ScatSpreadDb / 2:0.0} dB");
        if (!double.IsNaN(r.CvHeightM))
            Line(L("Volume comune", "Common volume"), $"{r.CvHeightM / 1000:0.0} km " + L("di quota", "high") + $", {r.CvKm:0} km " + L("dal TX", "from TX") +
                 (double.IsNaN(r.CvGrad) ? "" : $" · N {r.CvN:0}, −dN/dh {r.CvGrad:0} N/km, UR {r.CvRH:0}%") + $" · d eq. {r.DeqKm:0} km");
        if (r.MixScatterDb > 0) Line(L("Troposcatter pomeridiano", "Afternoon troposcatter"), L("cima dello strato rimescolato a {0:0} m, volume comune a {1:0} m: −{2:0.0} dB sul troposcatter", "mixed-layer top at {0:0} m, common volume at {1:0} m: −{2:0.0} dB on troposcatter", r.MixTopM, r.CvHeightM, r.MixScatterDb), FcTone.Accent);
        Line(L("Senza tropo", "Without tropo"), $"{Db(r.LbaseDb)} dB");
        if (r.ForecastUsed)
        {
            if (r.LayerName != "")
            {
                Line(L("Strato fondante", "Governing layer"), $"{r.LayerName} · " + (r.LayerTraps ? L("condotto", "duct") : L("super-rifrattivo", "super-refractive")), FcTone.Strong, true);
                Line(L("Continuità sulla tratta", "Continuity along path"), $"{r.LayerFromKm:0}–{r.LayerToKm:0} km ({r.LayerFrac * 100:0}%)");
                if (!double.IsNaN(r.LandCov)) Line(L("Terra coperta dallo strato", "Land covered by layer"), $"{r.LandInDuctKm:0} / {r.LandKm:0} km ({r.LandCov * 100:0}%) · " + L("frazione usata", "fraction used") + $" {r.FracUsed * 100:0}%");
                Line(L("Quota della cima", "Top height"), $"{r.TopMean:0} m ({r.TopMin:0}–{r.TopMax:0}), " + L("base", "base") + $" {r.BaseMean:0} m");
                Line(L("Inclinazione", "Tilt"), $"{Sg(r.TiltMkm):+0.0;-0.0} m/km");
                if (r.LayerTraps) Line(L("Deficit / λ massima", "Deficit / max λ"), $"{r.DeficitMean:0.0} M / {r.LambdaMin:0.00} m");
                if (r.DualN > 0)
                {
                    Line(L("Calcolo A (GFS, salto in 50 m)", "Calc A (GFS, 50 m jump)"), $"{r.DeficitMeanA:0.0} M / {r.LambdaMinA:0.00} m");
                    Line(L("Calcolo B (P.453, spessore", "Calc B (P.453, thickness") + $" {r.ClimThickMean:0} m)", $"{r.DeficitMeanB:0.0} M / {r.LambdaMinB:0.00} m");
                    Line(L("Usato il peggiore", "Worst used"), (r.DualChosenB * 2 >= r.DualN ? "B" : "A") + $" ({r.DualChosenB}/{r.DualN} " + L("punti B", "points B") + ") · " + L("anomalia", "anomaly") + $" {r.AnomalyMean:0.0}×");
                }
                if (r.TerrainInDuctKm > 0) Line(L("Terreno dentro lo strato", "Terrain inside layer"), $"{r.TerrainInDuctKm:0} km");
                if (r.TxVsDuct != "") Line(L("Antenne e condotto", "Antennas vs duct"), $"TX {r.TxVsDuct}, RX {r.RxVsDuct}");
                if (r.ResidualDb > 0) Line(L("Attenuazione residua", "Residual attenuation"), $"{r.ResidualDb:0.0} dB (+ {r.CouplingTxDb + r.CouplingRxDb:0.0} dB " + L("accoppiamento", "coupling") + ")");
            }
            else Line(L("Strato fondante", "Governing layer"), L("nessuno strato continuo", "no continuous layer"));
            Line(L("Guadagno tropo", "Tropo gain"), $"{Sg(r.TropoGainDb):+0.0;-0.0} dB");
            if (conf != null) Line(L("Affidabilità", "Confidence"), ConfidenceText(conf), conf.Grade == 2 ? FcTone.Ok : conf.Grade == 0 ? FcTone.Bad : FcTone.Accent, true);
            if (conf?.Sonde != null) Line(L("Verifica con radiosonde", "Radiosonde check"), SondeText(conf.Sonde));
            var wx = new List<string>();
            if (r.SubsFrac > 0) wx.Add(L("subsidenza", "subsidence") + $" {r.SubsFrac * 100:0}%");
            if (r.AscentFrac > 0) wx.Add(L("aria in salita", "rising air") + $" {r.AscentFrac * 100:0}%");
            if (r.SciroccoFrac > 0) wx.Add(L("scirocco", "scirocco") + $" {r.SciroccoFrac * 100:0}%");
            wx.Add("Misme " + $"{Sg(r.StabDbMean):+0.0;-0.0} dB" + (Refractivity.UseCorrections ? "" : L(" (spento)", " (off)")));
            if (Math.Abs(r.SeaAirDbMean) >= 0.05) wx.Add(L("aria-mare", "air-sea") + $" {Sg(r.SeaAirDbMean):+0.0;-0.0} dB");
            if (r.SoftN > 0) wx.Add(L("condotto morbido", "soft duct") + $" {r.SoftN} " + L("punti", "pts") + $" ({r.SoftMax:0.00})");
            if (!double.IsNaN(r.PersistFrac)) wx.Add(L("persistenza", "persistence") + $" {r.PersistFrac * 100:0}%");
            Line(L("Meteo lungo la tratta", "Weather along path"), string.Join(" · ", wx), r.SciroccoFrac > 0 || r.SubsFrac > 0.3 ? FcTone.Accent : FcTone.Normal);
            if (!double.IsNaN(r.PDuctMean))
                Line(L("Probabilità di condotto", "Duct probability"), L("{0:0}% (al suolo {1:0}%, sopraelevato {2:0}%; clima {3:0}%)", "{0:0}% (surface {1:0}%, elevated {2:0}%; climate {3:0}%)",
                     r.PDuctMean * 100, r.PDuctSurfMean * 100, r.PDuctElevMean * 100, DuctModel.Totale_Clima * 100) + (Math.Abs(r.DuctStatDb) >= 0.05 ? $" · {Sg(r.DuctStatDb):+0.0;-0.0} dB" : "") + (Refractivity.UseDuctStat ? "" : L(" (solo informazione)", " (information only)")),
                     r.PDuctMean >= 0.6 ? FcTone.Accent : FcTone.Normal);
            if (r.LocalText != "") Line(L("Meteo locale", "Local weather") + (r.LocalModels != "" ? $" ({r.LocalModels})" : ""), r.LocalText + (r.LocalDb > 0 ? $" · {Sg(r.LocalDb):+0.0} dB" : ""), r.SeaAstd <= -2 || r.LocalDb > 0 ? FcTone.Accent : FcTone.Normal);
        }
        Line(L("Perdita prevista", "Predicted loss"), $"{Db(r.LpredDb)} dB · " + (r.LpredDb > 300 ? L("direzione chiusa da un ostacolo vicino", "direction blocked by nearby terrain") : r.Mechanism), FcTone.Strong, true);
        if (!double.IsNaN(r.ItmDb))
            Line(L("ITM (Longley-Rice)", "ITM (Longley-Rice)"), L("{0:0.0} dB al 50% del tempo, {1:0.0} al 10%, {2:0.0} all'1% · {3} · Δh {4:0} m · P.452 {5:0.0} dB ({6:+0.0;-0.0})",
                "{0:0.0} dB at 50% of time, {1:0.0} at 10%, {2:0.0} at 1% · {7} · Δh {4:0} m · P.452 {5:0.0} dB ({6:+0.0;-0.0})", r.ItmDb, r.Itm10Db, r.Itm1Db, r.ItmMode, r.ItmDeltaH, r.LbaseDb, Sg(r.LbaseDb - r.ItmDb), ItmModeEn(r.ItmMode)));
        if (r.RadioClim != null && !double.IsNaN(r.Y10Db))
            Line(L("Clima radio (TN101)", "Radio climate (TN101)"), ClimTr(RadioClimateName(r)) + " (" + ClimTr(r.RadioClim.Why) + ")" +
                 (r.RadioClim.FromEra5 ? $" · Ns {r.RadioClim.NsMean:0} ± {r.RadioClim.NsRange / 2:0}" : "") +
                 " · Y " + L("{0:+0.0;-0.0} dB nel 10% del tempo, {1:+0.0;-0.0} nell'1%, −{2:0.0} nel 90%", "{0:+0.0;-0.0} dB in 10% of time, {1:+0.0;-0.0} in 1%, −{2:0.0} in 90%", r.Y10Db, r.Y1Db, r.Y90Db));
        if (!double.IsNaN(r.LexitDb))
            Line(L("Uscita dal condotto", "Duct exit"), L("a {0:0} km, {1:0} m · tratto finale ITM {2:0.0} dB ({3}) · totale {4:0.0} dB",
                "at {0:0} km, {1:0} m · final leg ITM {2:0.0} dB ({5}) · total {4:0.0} dB", r.ExitKm, r.ExitHeightM, r.ItmTailDb, r.ItmTailMode, r.LexitDb, ItmModeEn(r.ItmTailMode)));
        if (!double.IsNaN(r.LentryDb))
            Line(L("Ingresso nel condotto", "Duct entry"), L("inizio a {0:0} km, {1:0} m · diffrazione {2:0.0} dB (ν {3:0.0} a {4:0} km) · totale {5:0.0} dB",
                                                              "starts at {0:0} km, {1:0} m · diffraction {2:0.0} dB (ν {3:0.0} at {4:0} km) · total {5:0.0} dB", r.EntryKm, r.EntryHeightM, r.EntryDiffDb, r.EntryNu, r.EntryNuKm, r.LentryDb));
        if (!double.IsNaN(r.LpredAggrDb))
            Line(L("Stima prudente / aggressiva", "Cautious / aggressive estimate"), $"{Db(r.LpredDb)} / {Db(r.LpredAggrDb)} dB" + (r.LpredAggrDb < r.LpredDb - 0.05 ? $" ({Sg(r.LpredAggrDb - r.LpredDb):+0.0;-0.0})" : " " + L("(uguali)", "(same)")));
        var extra = new List<string>();
        if (!double.IsNaN(r.Mu1)) extra.Add(L("mare μ1 {0:0.00} (× {1:0.00})", "sea μ1 {0:0.00} (× {1:0.00})", r.Mu1, r.SeaWeight));
        if (!double.IsNaN(r.DuctCouplingF)) extra.Add(L("stazioni e condotto × {0:0.00}", "stations vs duct × {0:0.00}", r.DuctCouplingF));
        if (r.RidgeN > 0 && r.RidgeMaxM >= 500) extra.Add(L("strato limite sopra {0}/{1} creste (+{2:0.0} dB)", "boundary layer above {0}/{1} ridges (+{2:0.0} dB)", r.RidgeCovered, r.RidgeN, r.BlhRidgeDb));
        if (r.EvapDuctM > 0) extra.Add(L("condotto d'evaporazione {0:0} m", "evaporation duct {0:0} m", r.EvapDuctM));
        if (r.DayMixFrac >= 0.3) extra.Add(L("giorno: rimescolamento su terra", "day: mixing over land"));
        if (r.NightRadFrac >= 0.3) extra.Add(L("notte: condotti da irraggiamento possibili", "night: radiation ducts possible"));
        if (r.HighPFrac > 0) extra.Add(L("alta pressione estesa {0:0}%", "broad high pressure {0:0}%", r.HighPFrac * 100));
        if (extra.Count > 0) Line(L("Correzioni 1.3.2", "1.3.2 corrections"), string.Join(" · ", extra));
        if (r.P452Ok) Line(L("Confronto P.452 (p 20%)", "P.452 check (p 20%)"), $"{Db(r.P452Lb)} dB ({Sg(r.P452Lb - r.LpredDb):+0.0;-0.0}) · ΔN {r.P452DeltaN:0} · Lba {Db(r.P452Lba)} dB" + (r.P452Alf > 0 ? $" (Alf {r.P452Alf:0.0})" : ""));
        if (!double.IsNaN(r.PeLossDb))
            Line(L("Equazione parabolica", "Parabolic equation"), $"{Db(r.PeTotalDb)} dB ({Sg(r.PeTotalDb - r.LpredDb):+0.0;-0.0}) · " + L("guadagno del profilo", "profile gain") + $" {Sg(r.PeGainDb):+0.0;-0.0} dB · " + L("solo campo", "field only") + $" {r.PeLossDb:0.0} dB");
        {
            var tot = r.Times.Laps.FirstOrDefault(x => x.Name == "TOTALE").Ms;
            var parts = r.Times.Laps.Where(x => x.Name != "TOTALE" && x.Ms >= 50).Select(x => $"{x.Name} {CalcLog.Dur(x.Ms)}");
            Line(L("Tempo di risposta", "Response time"), CalcLog.Dur(tot) + (parts.Any() ? " · " + string.Join(" · ", parts) : ""));
        }
        Line(L("EIRP", "EIRP"), $"{r.EirpDbm:0.0} dBm ({Math.Pow(10, (r.EirpDbm - 30) / 10):0} W)");
        Line(L("Antenne TX / RX", "Antennas TX / RX"), $"{r.GtxDbi:0.0} / {r.GrxDbi:0.0} dBi");
        Line(L("Segnale ricevuto", "Received signal"), (r.PrxDbm < -230 ? "< −230 dBm · S0" : $"{r.PrxDbm:0.0} dBm · {LinkResult.SMeter(r.PrxDbm)}"), FcTone.Accent, true);
        Line(L("Rumore (P.372)", "Noise (P.372)"), (r.TgalK > 0 ? $"{L("gal.", "gal.")} {r.TgalK:0} + {L("art.", "m-m")} {r.TmanK:0} = " : "") + $"Ta {r.TaK:0} K · Tsys {r.TsysK:0} K");
        Line(L("Rumore in SSB", "SSB noise"), $"{r.NoiseSsbDbm:0.0} dBm (" + L("ai morsetti d'antenna", "at antenna terminals") + ")");
        FcTone V(double snr, double req) => snr >= req ? FcTone.Ok : snr >= req - 6 ? FcTone.Warn : FcTone.Bad;
        Line("S/N SSB", (r.SnrSsb < -60 ? "< −60 dB" : $"{Sg(r.SnrSsb):+0.0;-0.0} dB"), V(r.SnrSsb, reqSsb), true);
        Line("S/N CW", (r.SnrCw < -60 ? "< −60 dB" : $"{Sg(r.SnrCw):+0.0;-0.0} dB"), V(r.SnrCw, reqCw), true);
        bool scatter = r.Mechanism == "troposcatter";
        double ft8 = scatter ? Math.Max(reqFt8, -18.6) : reqFt8;
        // soglie al 50% di decodifica in 2500 Hz, senza AP: FT4 e FT8 da QEX 2020 (tabella 6, con evanescenza «media latitudine
        // disturbato» in troposcatter); Q65 dalla Quick Start Guide di K1JT e altri (2021), sottomodo A: B e C hanno toni 2 e 4 volte
        // più larghi e, con l'allargamento Doppler piccolo della troposfera a 144 MHz, la stessa soglia
        double ft4 = scatter ? -15.2 : -17.5;
        Line("S/N FT8", (r.SnrFt8 < -60 ? "< −60 dB" : $"{Sg(r.SnrFt8):+0.0;-0.0} dB") + (scatter && ft8 > reqFt8 ? L(" (soglia −18,6 con evanescenza)", " (−18.6 threshold with fading)") : ""), V(r.SnrFt8, ft8), true);
        {
            string M(string n, double thr) => $"{n} {(r.SnrFt8 >= thr ? "✓" : "✗")}";
            bool any = r.SnrFt8 >= -27.6;
            Line(L("Modi digitali", "Digital modes"), string.Join(" · ", M("FT4", ft4), M("FT8", ft8), M("Q65-15C", -22.2), M("Q65-30B", -24.8), M("Q65-60A", -27.6), M("JT65", -25)), any ? FcTone.Ok : FcTone.Bad);
        }
        {
            // evanescenza (Bray, QST novembre 1961, p. 39): oltre circa 100 miglia l'affievolimento entro l'ora ha un'ampiezza di
            // 13,5 dB (circa 7 dB sotto e 7 sopra la media oraria); sotto cala quasi in linea retta (3,5 dB a 50 miglia).
            // Si prende ±7 dB ≈ ±2σ: σ = 3,4 dB oltre 160 km, proporzionale alla distanza sotto, almeno 0,5 dB
            double d = r.DistKm, sg = Math.Max(0.5, 3.4 * Math.Min(1, d / 160));
            static double Phi(double x) { double t = 1 / (1 + 0.2316419 * Math.Abs(x)); double y = 1 - 0.3989423 * Math.Exp(-x * x / 2) * t * (0.3193815 + t * (-0.3565638 + t * (1.781478 + t * (-1.821256 + t * 1.330274)))); return x >= 0 ? y : 1 - y; }
            string P(string n, double snr, double thr) => $"{n} {100 * Phi((snr - thr) / sg):0}%";
            Line(L("Probabilità per periodo", "Probability per period"), string.Join(" · ", P("SSB", r.SnrSsb, reqSsb), P("CW", r.SnrCw, reqCw), P("FT4", r.SnrFt8, ft4), P("FT8", r.SnrFt8, ft8), P("Q65-15C", r.SnrFt8, -22.2), P("Q65-30B", r.SnrFt8, -24.8), P("Q65-60A", r.SnrFt8, -27.6), P("JT65", r.SnrFt8, -25)) + $" (σ {sg:0.0} dB)");
        }
        if (r.Via.Count > 0)
        {
            bool ideal = Refractivity.ViaIdeal;
            var bestVia = r.Via.OrderBy(v => v.RankDb).First();
            bool viaWins = bestVia.RankDb < r.LpredDb;
            Line(L("Puntamento consigliato", "Recommended heading"), viaWins
                ? L("azimut {0:0}° verso {1} (non sul corrispondente, {2:0}°): {3} dB meglio del diretto", "azimuth {0:0}° towards {1} (not at the station, {2:0}°): {3} dB better than direct", bestVia.AzDeg, bestVia.Loc10, r.AzDeg, Db(r.LpredDb - bestVia.RankDb))
                : L("diretto, azimut {0:0}°", "direct, azimuth {0:0}°", r.AzDeg), viaWins ? FcTone.Ok : FcTone.Normal, true);
            if (ideal)
            {
                // stazione portata sul punto: perdita nulla fino al monte, conta la tratta dal monte al corrispondente
                double gain = r.LpredDb - bestVia.IdealDb;
                double prx = r.PrxDbm + gain, vSsb = r.SnrSsb + gain, vCw = r.SnrCw + gain, vFt8 = r.SnrFt8 + gain;
                Line(L("Dal monte, senza perdita", "From the peak, lossless"),
                    L("{0} ({1:0} m): {2} dB · {3} · {4} dBm · S/N SSB {5:+0.0;-0.0}, CW {6:+0.0;-0.0}, FT8 {7:+0.0;-0.0} dB",
                      "{0} ({1:0} m): {2} dB · {3} · {4} dBm · S/N SSB {5:+0.0;-0.0}, CW {6:+0.0;-0.0}, FT8 {7:+0.0;-0.0} dB", bestVia.Loc10, bestVia.HeightM, Db(bestVia.IdealDb), bestVia.Mechanism2, (prx < -230 ? "< −230" : prx.ToString("0.0")), Sg(vSsb), Sg(vCw), Sg(vFt8)),
                    V(vSsb, reqSsb), true);
            }
            foreach (var v in r.Via.OrderBy(v => v.RankDb))
                Line(L("Via monte", "Via mountain"), ideal
                    ? L("{0}, azimut {1:0}°, {2:0.0} km, {3:0} m → dal monte {4} dB ({5:+0.0;-0.0} sul diretto; con la diffusione {6} dB)",
                        "{0}, azimuth {1:0}°, {2:0.0} km, {3:0} m → from the peak {4} dB ({5:+0.0;-0.0} vs direct; with scattering {6} dB)", v.Loc10, v.AzDeg, v.DistKm, v.HeightM, Db(v.IdealDb), Sg(v.IdealDb - r.LpredDb), Db(v.TotalDb))
                    : L("{0}, azimut {1:0}°, {2:0.0} km, {3:0} m → {4} dB ({5:+0.0;-0.0} sul diretto)",
                        "{0}, azimuth {1:0}°, {2:0.0} km, {3:0} m → {4} dB ({5:+0.0;-0.0} vs direct)", v.Loc10, v.AzDeg, v.DistKm, v.HeightM, Db(v.TotalDb), Sg(v.TotalDb - r.LpredDb)),
                     v == bestVia && viaWins ? FcTone.Ok : FcTone.Normal);
        }
        foreach (var n in r.Notes) Note("• " + n);
        return res;
    }

    /// <summary>Righe della sintesi (sempre visibili); le altre compaiono con la casella «Tutte le righe del calcolo». Le note restano.</summary>
    static readonly HashSet<string> SummaryLabels = new()
    {
        "Distanza / azimut", "Distance / azimuth", "Strato fondante", "Governing layer", "Guadagno tropo", "Tropo gain", "Affidabilità", "Confidence",
        "Meteo lungo la tratta", "Weather along path", "Perdita prevista", "Predicted loss", "Segnale ricevuto", "Received signal",
        "S/N SSB", "S/N CW", "S/N FT8", "Modi digitali", "Digital modes", "Probabilità per periodo", "Probability per period",
        "Puntamento consigliato", "Recommended heading", "Dal monte, senza perdita", "From the peak, lossless"
    };
    public static bool IsSummary(string label) => label == "" || SummaryLabels.Contains(label);

    /// <summary>Fumetto per un'etichetta (o null).</summary>
    public static string Tip(string label) => TipsDict.FirstOrDefault(kv => label.TrimStart().StartsWith(kv.Key)).Value;
}

