// Confronto del motore VOACAP di YA-GT (port in C# di DVOACAP) con l'uscita di riferimento di DVOACAP:
// Tangeri -> Belgrado, giugno, SSN 100, 500 kW, 24 ore x (9 frequenze + MUF) = 240 righe.
// Esce con codice 1 se una riga si scosta: SNR oltre 1 dB, affidabilità oltre 0,01, MUFday oltre 0,01, MUF oltre 0,01 MHz.
using System.Text.Json;
using YaGt.Core.Prop;

string dir = Path.Combine(AppContext.BaseDirectory, "dati");
var inp = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "input.json"))).RootElement;
var outp = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "output.json"))).RootElement.GetProperty("predictions").EnumerateArray().ToList();
var pm = inp.GetProperty("Params");
var args0 = inp.GetProperty("Arguments");
var freqs = args0.GetProperty("Freqs").EnumerateArray().Select(x => x.GetDouble()).ToArray();
var rx = args0.GetProperty("RxLocations")[0];
double d2r = Math.PI / 180;
int bad = 0, n = 0;
for (int h = 1; h <= 24; h++)
{
    var e = new VoacapEngine();
    e.Pm.Ssn = pm.GetProperty("Ssn").GetDouble();
    e.Pm.Month = pm.GetProperty("Month").GetInt32();
    e.Pm.TxPower = pm.GetProperty("TxPower").GetDouble();
    e.Pm.MinAngle = pm.GetProperty("MinAngle").GetDouble() * d2r;
    e.Pm.ManMadeNoiseAt3MHz = pm.GetProperty("ManMadeNoiseAt3MHz").GetDouble();
    e.Pm.RequiredSnr = pm.GetProperty("RequiredSnr").GetDouble();
    e.Pm.RequiredReliability = pm.GetProperty("RequiredReliability").GetDouble();
    e.Pm.MultipathPowerTolerance = pm.GetProperty("MultipathPowerTolerance").GetDouble();
    e.Pm.MaxTolerableDelay = pm.GetProperty("MaxTolerableDelay").GetDouble();
    e.Pm.LongPath = pm.GetProperty("LongPath").GetBoolean();
    var tx = pm.GetProperty("TxLoc");
    e.Pm.TxLoc = new GeoPoint(tx.GetProperty("Lat").GetDouble() * d2r, tx.GetProperty("Lon").GetDouble() * d2r);
    e.RxLoc = new GeoPoint(rx.GetProperty("Lat").GetDouble() * d2r, rx.GetProperty("Lon").GetDouble() * d2r);
    e.UtcTime = h / 24.0;
    e.Freqs = freqs.Concat(new[] { 0.0 }).ToArray();
    e.Predict();
    for (int f = 0; f < e.Freqs.Length; f++)
    {
        var r = e.Results[f];
        var x = outp[n++];
        double snr = x.GetProperty("SNR").GetDouble(), rel = x.GetProperty("REL").GetDouble(), mufday = x.GetProperty("MUFDAY").GetDouble();
        double fq = x.GetProperty("Freq").GetDouble();
        bool ok = Math.Abs(Math.Round(r.Sig.Snr_dB) - snr) <= 1 && Math.Abs(Math.Round(r.Sig.Reliability, 2) - rel) <= 0.011 &&
                  Math.Abs(Math.Round(r.Sig.MufDay, 2) - mufday) <= 0.011 && Math.Abs(Math.Round(e.Freqs[f], 2) - fq) <= 0.011;
        if (!ok)
        {
            bad++;
            Console.WriteLine($"ora {h,2} {fq,6:0.00} MHz: atteso SNR {snr} REL {rel} MUFday {mufday}, calcolato SNR {r.Sig.Snr_dB:0} REL {r.Sig.Reliability:0.00} MUFday {r.Sig.MufDay:0.00} f {e.Freqs[f]:0.00}");
        }
    }
}
Console.WriteLine($"VOACAP contro DVOACAP: {n - bad}/{n} righe uguali");
return bad == 0 && n == 240 ? 0 : 1;
