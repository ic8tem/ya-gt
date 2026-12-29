namespace YaGt.Core;

/// <summary>Riconoscimenti mostrati nella finestra About (uguali nelle due versioni) e nel README.</summary>
public static class Credits
{
    public static readonly (string text, string url)[] List =
    {
        ("PSKReporter — Philip Gladstone N1DQ: flusso MQTT (mqtt.pskreporter.info) e interfaccia HTTP", "https://pskreporter.info"),
        ("Reverse Beacon Network (telnet.reversebeacon.net)", "https://www.reversebeacon.net"),
        ("Cluster DM4X (dm4x.ddns.net:8500): spot PSKReporter in forma di cluster", ""),
        ("DXMAPS — Gabriel Sampol EA6VQ: secondo cluster con rete skimmer (dxmaps.com:7300)", "https://www.dxmaps.com"),
        ("prop.kc2g.com — Andrew Rodland KC2G: mappe di propagazione MUF/foF2 (GeoJSON)", "https://prop.kc2g.com"),
        ("NOAA Space Weather Prediction Center: modello OVATION Prime dell'ovale aurorale", "https://www.swpc.noaa.gov"),
        ("DVOACAP — Alex Shovkoplyas VE3NEA (MIT): motore VOACAP portato in C# per la linguetta Propagazione", "https://github.com/VE3NEA/DVOACAP"),
        ("VOACAP (NTIA/ITS, Voice of America; pubblico dominio) e voacapl di Jim Watson M0DNS: formato dei file d'antenna", "https://github.com/jawatson/voacapl"),
        ("Terreno reale: calcolo alla HFTA (R. D. Straw N6BV, ARRL Antenna Book) ripreso da YA-NEC (IC8TEM)", "https://github.com/ic8tem/YA-NEC"),
        ("Copernicus DEM GLO-30: © DLR e.V. 2010-2014 e © Airbus Defence and Space GmbH 2014-2018, forniti nell'ambito di COPERNICUS dall'Unione Europea e dall'ESA (AWS Open Data)", "https://registry.opendata.aws/copernicus-dem/"),
        ("Indici solari: eSSN di prop.kc2g.com; SSN previsto e Kp planetario del NOAA SWPC", "https://prop.kc2g.com"),
        ("ARRL Logbook of The World (LoTW): report ADIF delle conferme", "https://lotw.arrl.org"),
        ("QLog — Ladislav Foldyna OK1MLG: struttura del database qlog.db", "https://github.com/foldynl/QLog"),
        ("Log4OM 2 — Daniele Pistollato IW3HMH: log SQLite (tabella log, conferme qsoconfirmations)", "https://www.log4om.com"),
        ("N1MM Logger+, KLog (EA4K), MacLoggerDX, DXLab DXKeeper (AA6YQ), N3FJP ACLog, Swisslog, HRD Logbook, CQRLOG (OK2CQR): formati dei log", "https://n1mmwp.hamdocs.com"),
        ("Wavelog e Cloudlog (API get_contacts_adif); QRZ.com Logbook API", "https://github.com/wavelog/Wavelog/wiki/API"),
        ("MySqlConnector (MIT)", "https://mysqlconnector.net"),
        ("Verifica UDP: impostazioni ricavate dai sorgenti di WSJT-X, JTDX, MSHV (LZ2HV), MadModem (IZ6NNH), Aurora (IU3WJQ) e QLog", "https://github.com/wifi75/Aurora"),
        ("Protocollo UDP di WSJT-X (K1JT e WSJT Development Group); JTDX; MSHV (LZ2HV)", "https://wsjt.sourceforge.io"),
        ("CALL3.TXT: WSJT-X Improved (DG2YCB), CALL3 EME di W7GJ, grid_data.bin di JTDX, database di MSHV-IC8TEM e LIVETROPOVHF", ""),
        ("G7VRD: ricerca dei locatori per nominativo (api.g7vrd.co.uk)", "https://api.g7vrd.co.uk"),
        ("cty.dat — Jim Reisert AD1C (country-files.com): prefissi e paesi DXCC", "https://www.country-files.com"),
        ("Natural Earth: coste e confini (pubblico dominio)", "https://www.naturalearthdata.com"),
        ("Carattere Inter — Rasmus Andersson e Inter Project Authors (SIL Open Font License 1.1, licenza in licenses/Inter-OFL.txt)", "https://rsms.me/inter/"),
        ("Avalonia UI, MQTTnet, Microsoft.Data.Sqlite / SQLite", "https://avaloniaui.net"),
        ("Codice ripreso da LIVETROPOVHF e LoTW Grid Map v2 (IC8TEM)", ""),
        ("Strati tropo e linguetta Tropo: motore di LIVETROPOVHF (IC8TEM) — mappe tropo di W. R. Hepburn (DX Info Centre) e F5LEN; meteo NOAA GFS (NOMADS) e Open-Meteo; clima radio ECMWF ERA5 via Open-Meteo (Copernicus Climate Change Service, CC BY 4.0); NTIA/ITS Irregular Terrain Model; ITU-R P.452, P.617, P.453; NBS TN101", "https://github.com/ic8tem/LIVETROPOVHF"),
        ("Call area: confini amministrativi Natural Earth 10m admin-1 (pubblico dominio)", "https://www.naturalearthdata.com"),
        ("Grazie a IC8FAX per le idee degli strati tropo da LIVETROPOVHF e delle call area di tutti i prefissi", ""),
        ("Grazie a Paolo IK6BFH per le idee della banda «Auto» e del colore della banda sui fumetti", ""),
        ("Idee della base comune dei programmi IC8TEM (impostazioni che non perdono chiavi, controllo degli aggiornamenti, errori di rete nella barra, riconnessione, schermi piccoli) da JTDX-VU e MSHV per macOS di Manoj Kumar R VU2CPL (GPLv3): sono idee, il codice è scritto da capo", "https://github.com/vu2cpl"),
    };
}
