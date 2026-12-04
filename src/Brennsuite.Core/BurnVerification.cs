namespace Brennsuite.Core;

public enum BurnVerificationMode { None = 0, Quick = 1, Full = 2 }

public static class BurnVerification
{
    public static string[] Arguments(BurnVerificationMode mode) => ["--verification", mode switch
    {
        BurnVerificationMode.None => "none", BurnVerificationMode.Quick => "quick", BurnVerificationMode.Full => "full",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), "Unbekannte Prüfstufe.")
    }];

    public static string Label(BurnVerificationMode mode) => mode switch
    {
        BurnVerificationMode.None => "Keine Datenprüfung", BurnVerificationMode.Quick => "Schnellprüfung (Stichprobe)",
        BurnVerificationMode.Full => "Vollständige Datenprüfung", _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public static string Description(BurnVerificationMode mode) => mode switch
    {
        BurnVerificationMode.None => "Keine zusätzliche Leseprüfung nach dem Schreiben. Schreibfehler werden weiterhin gemeldet.",
        BurnVerificationMode.Quick => "Prüft Disc-Informationen und wenige Sektoren stichprobenartig. Kein vollständiger Dateivergleich.",
        BurnVerificationMode.Full => "Liest die gesamte geschriebene Sitzung zurück und vergleicht Prüfsummen. Kann deutlich länger dauern.",
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public static string Completion(BurnVerificationMode mode) => mode switch
    {
        BurnVerificationMode.None => "Disc geschrieben · ohne Datenprüfung.",
        BurnVerificationMode.Quick => "Disc geschrieben · Schnellprüfung erfolgreich (Stichprobe).",
        BurnVerificationMode.Full => "Disc geschrieben · vollständige Datenprüfung erfolgreich.",
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
}
