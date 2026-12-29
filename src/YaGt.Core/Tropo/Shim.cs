// [Claude] Raccordo tra il motore di LIVETROPOVHF e YA-GT: cartelle e traduzioni di YA-GT al posto di quelle di LIVETROPOVHF.
namespace YaGt.Core.Tropo;

public static class Settings
{
    /// <summary>Cartella delle tarature di Hepburn e F5LEN (Dati\Tropo\Tarature).</summary>
    public static string AppDir => DataDir;
    /// <summary>Dati scaricati (GFS, terreno, mappe tropo): Dati\Tropo di YA-GT.</summary>
    public static string DataDir { get { var d = Path.Combine(YaGt.Core.Settings.DataDir, "Tropo"); try { Directory.CreateDirectory(d); } catch { } return d; } }
}

public static class Lang
{
    /// <summary>Lingua attuale (per rifare i fumetti quando cambia).</summary>
    public static string Current => L.Code;
    /// <summary>Testo dei risultati del motore: italiano, traduzione di YA-GT o inglese.</summary>
    public static string Tr(string it, string en, params object[] args)
    {
        // italiano com'è; nelle altre lingue la traduzione di YA-GT se c'è, altrimenti l'inglese di LIVETROPOVHF
        var fmt = L.Code == "it" ? it : L.Has(it) ? L.T(it) : (en ?? it);
        if (args == null || args.Length == 0) return fmt;
        try { return string.Format(L.Culture, fmt, args); } catch (FormatException) { return fmt; }
    }
}
