using System.Text.Json;
using Brennsuite.Core;

internal static class DvdBurnPlanChecks
{
    public static void Run(Action<string,bool> check)
    {
        const long bytes=6_491_701_248;
        var plan=new DvdBurnPlan(bytes,1_635_648,new string('a',64));
        foreach(var burnPlan in new DvdBurnPlan?[]{null,plan})
        {
            var args=NativeBurnerService.BurnArguments("master.iso","selected-recorder",BurnVerificationMode.Quick,2705,burnPlan,bytes);
            check("App lässt nach Brennen und Prüfung automatisch auswerfen: "+(burnPlan==null?"Standard":"DVD-DL"),!args.Contains("--no-eject")&&args.Take(3).SequenceEqual(new[]{"burn","master.iso","selected-recorder"}));
            check("DVD-DL erzwingt Vollprüfung; andere Medien behalten Auswahl",args.Contains(burnPlan==null?"quick":"full")&&args.Contains("2705")&&(burnPlan==null||args.TakeLast(4).SequenceEqual(plan.Arguments(bytes))));
        }
        check("DVD-DL übergibt die geplante Sektorzahl und bindende SHA256 unverändert ans native Modul",plan.Arguments(bytes).SequenceEqual(new[]{"--dvd-l0-sectors","1635648","--expected-sha256",new string('a',64)}));
        bool Refused(DvdBurnPlan invalid,long actual)
        {
            try{invalid.Arguments(actual);return false;}catch(InvalidDataException){return true;}
        }
        check("DVD-DL weist veränderte ISO-Größe vor dem Brennstart ab",Refused(plan,bytes+2048));
        check("DVD-DL weist nicht ausgerichtete oder zu kleine Layer 0 zurück",Refused(plan with{L0Sectors=1_584_895},bytes)&&Refused(plan with{L0Sectors=1_500_000},bytes));
        check("DVD-DL benötigt eine vollständige SHA256",Refused(plan with{Sha256="ungültig"},bytes));
        bool Confirms(string json)
        {
            using var receipt=JsonDocument.Parse(json);return plan.Confirms(receipt.RootElement);
        }
        check("Altes Brennmodul ohne physische Bestätigung kann DVD-DL nicht erfolgreich melden",!Confirms("{\"type\":\"done\"}"));
        check("Automatisch halbierte physische Schichtgrenze wird als Fehler erkannt",!Confirms("{\"layerBreakVerified\":true,\"l0Sectors\":1584896,\"comparedSectors\":1024}"));
        const string good="{\"layerBreakVerified\":true,\"l0Sectors\":1635648,\"comparedSectors\":1024}";
        check("DVD-DL akzeptiert keine Teilprüfung und erzwingt Vollprüfung auch bei Auswahl Keine",!Confirms(good)&&NativeBurnerService.BurnArguments("master.iso","selected",BurnVerificationMode.None,0,plan,bytes).Contains("full"));
        check("DVD-DL verlangt Vollprüfung und bestätigte Kontrollen",Confirms("{\"layerBreakVerified\":true,\"l0Sectors\":1635648,\"comparedSectors\":3169776,\"nwaVerified\":true,\"speedVerified\":true,\"verificationLevel\":2}"));
        check("Vollprüfung darf nicht durch kurze Stichprobe bestätigt werden",!Confirms(good));
        check("Physische Bestätigung mit unvollständiger Datenprüfung wird abgewiesen",!Confirms("{\"layerBreakVerified\":true,\"l0Sectors\":1635648,\"comparedSectors\":16}"));
        check("Fehlerhaft typisierte native Antwort wird nicht als Erfolg gewertet",!Confirms("{\"layerBreakVerified\":true,\"l0Sectors\":\"1635648\",\"comparedSectors\":1024}"));
        using var native=JsonDocument.Parse("{\"phase\":\"verifying\",\"fraction\":0.5,\"bytesRead\":1048576,\"bytesToVerify\":2097152}");
        var progress=new BurnProgressTracker(bytes).Read(native.RootElement);
        check("Eigener DVD-DL-Lesefortschritt zeigt echte gelesene Daten statt Windows-Aktivitätsanzeige",!progress.Indeterminate&&progress.StagePercent==50&&progress.Message.Contains("MB")&&!progress.Message.Contains("keinen Lesefortschritt"));
        using var oldHelper=JsonDocument.Parse("{\"type\":\"done\"}");
        check("Veralteter nativer Helfer wird bereits vor dem Brennstart abgewiesen",!NativeBurnerService.SupportsDvdDl(oldHelper.RootElement));
        using var previous=JsonDocument.Parse("{\"type\":\"dvd-dl-capabilities\",\"protocol\":1,\"fixedLayerBreak\":true,\"writeEngine\":true}");
        check("DVD-DL-Helfer vor Auswurf-/Abschlusskorrektur wird nicht mit neuer App vermischt",!NativeBurnerService.SupportsDvdDl(previous.RootElement));
        using var capable=JsonDocument.Parse("{\"type\":\"dvd-dl-capabilities\",\"protocol\":3,\"fixedLayerBreak\":true,\"writeEngine\":true,\"completionEject\":true,\"safetyChecks\":true}");
        check("Neue native DVD-DL-Fähigkeiten werden vor jedem DL-Brennlauf bestätigt",NativeBurnerService.SupportsDvdDl(capable.RootElement));
        using var incomplete=JsonDocument.Parse("{\"type\":\"dvd-dl-capabilities\",\"protocol\":2,\"fixedLayerBreak\":true,\"writeEngine\":true}");
        check("Fehlende Abschluss-/Auswurffähigkeit verhindert den neuen DL-Brennstart",!NativeBurnerService.SupportsDvdDl(incomplete.RootElement));
        using var v2=JsonDocument.Parse("{\"type\":\"dvd-dl-capabilities\",\"protocol\":2,\"fixedLayerBreak\":true,\"writeEngine\":true,\"completionEject\":true}");
        check("Auch vollständiger alter Vertrag 2 wird vor dem DL-Brennstart abgewiesen",!NativeBurnerService.SupportsDvdDl(v2.RootElement));
        const string complete="{\"layerBreakVerified\":true,\"l0Sectors\":1635648,\"comparedSectors\":3169776,\"nwaVerified\":true,\"speedVerified\":true,\"verificationLevel\":2}";
        check("Überzählige Prüfdaten können keinen Erfolg vortäuschen",!Confirms(complete.Replace("3169776","3169792")));
        foreach(var field in new[]{"nwaVerified","speedVerified"})check("Fehlende Kontrolle verhindert Erfolg: "+field,!Confirms(complete.Replace("\""+field+"\":true","\""+field+"\":false")));
    }
}
