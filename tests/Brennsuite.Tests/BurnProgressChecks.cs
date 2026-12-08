using System.Text.Json;
using Brennsuite.Core;

internal static class BurnProgressChecks
{
    public static void Run(Action<string, bool> check)
    {
        var now = DateTimeOffset.UtcNow; var tracker = new BurnProgressTracker(6_490_000_000, () => now);
        JobProgress Event(string phase, double fraction, long bytes)
        {
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(new { phase, fraction, bytesDone = bytes }));
            return tracker.Read(json.RootElement);
        }
        var writing = Event("writing", .5, 3_245_000_000);
        check("Schreibphase besitzt echten Teilfortschritt und Bytezähler", writing.StagePercent == 50 && !writing.Indeterminate && writing.Message.Contains("GB"));
        Event("writing", 1, 6_490_000_000); Event("finalizing", 1, 6_490_000_000);
        var first = Event("verifying", 1, 6_490_000_000);
        check("Leseprüfung zeigt keine alten Schreibbytes und keinen vorgetäuschten Prozentsatz", first.Indeterminate && first.StagePercent == null && !first.Message.Contains("GB") && first.Message.Contains("keinen Lesefortschritt") && first.Percent < 100);
        now = now.AddMinutes(17).AddSeconds(12); var later = Event("verifying", 1, 6_490_000_000);
        check("Wiederholte Prüfmeldungen zeigen seit Beginn verstrichene Zeit", later.Message.Contains("00:17:12") && later.Indeterminate && later.Percent >= first.Percent);
        var ejecting=Event("ejecting",0,0);
        check("Auswurf wird als eigener Schritt unterhalb der bestätigten Fertigmeldung angezeigt",ejecting.Message=="Schublade öffnen"&&!ejecting.Indeterminate&&ejecting.StagePercent==null&&ejecting.Percent<100);
        var completed = Event("completed", 1, 6_490_000_000);
        check("Ende der Prüfung beendet Aktivitätsanzeige, Erfolgsbestätigung bleibt dem Prozessabschluss vorbehalten", !completed.Indeterminate && completed.Percent < 100);
    }
}
