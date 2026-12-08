using Brennsuite.Core;

internal static class BurnMessageChecks
{
    public static void Run(Action<string,bool> check)
    {
        var state=new BurnMessageState(2048,BurnVerificationMode.Quick,null,new Progress<JobProgress>());
        state.ReadLine("not JSON");state.ReadLine("{\"type\":\"progress\",\"phase\":\"writing\",\"fraction\":0.5,\"bytesDone\":1024}");
        check("Fehlerhafte Statuszeile beendet die Verarbeitung nachfolgender Brennfortschritte nicht",state.Failure!=null&&state.CurrentProgress?.StagePercent==50);
        state.ReadLine("{\"type\":\"done\",\"ejected\":true}");
        check("Protokollfehler bleibt trotz späterer Fertigmeldung erhalten",state.Done&&state.ShouldReportCancellation(true,0)&&state.Failure!=null);
        var complete=new BurnMessageState(2048,BurnVerificationMode.Quick,null,new Progress<JobProgress>());
        complete.ReadLine("{\"type\":\"done\",\"ejected\":true}");
        check("Abbruchwunsch nach bestätigtem Erfolg verwirft den Erfolg nicht",complete.Done&&!complete.ShouldReportCancellation(true,0));
        check("Abbruch ohne erfolgreichen Prozessabschluss bleibt Abbruch",complete.ShouldReportCancellation(true,1));
        var dl=new BurnMessageState(6491701248,BurnVerificationMode.Full,new(6491701248,1635648,new string('a',64)),new Progress<JobProgress>());
        dl.ReadLine("{\"type\":\"done\",\"ejected\":true}");
        check("Unbestätigte DVD-DL-Fertigmeldung setzt den Abbruch nicht außer Kraft",!dl.LayerConfirmed&&dl.ShouldReportCancellation(true,0));
        check("DVD-DL hat keinen pauschalen Kill-Timer; Standardpfad bleibt getrennt",!dl.MayForceTerminate&&complete.MayForceTerminate);
        var missing=new BurnMessageState(2048,BurnVerificationMode.Quick,null,new Progress<JobProgress>());
        missing.ReadLine("{}");missing.ReadLine("{\"type\":\"progress\",\"phase\":\"writing\"}");missing.ReadLine("{\"type\":\"done\",\"ejected\":true}");
        check("Fehlende Pflichtfelder werden protokolliert, Prozessüberwachung läuft bis done weiter",missing.Failure!=null&&missing.Done);
        foreach(var mode in Enum.GetValues<BurnVerificationMode>())
        {
            var plan=new DvdBurnPlan(6491701248,1635648,new string('a',64));
            var success=new BurnMessageState(plan.ImageBytes,mode,plan,new Progress<JobProgress>());
            success.ReadLine(System.Text.Json.JsonSerializer.Serialize(new{type="done",layerBreakVerified=true,nwaVerified=true,speedVerified=true,discClosedVerified=true,verificationLevel=(int)mode,l0Sectors=1635648,comparedSectors=plan.ExpectedComparedSectors(mode),ejected=true}));
            check("Echte Meldungsverarbeitung akzeptiert bestätigte Auswahl "+mode,success.Done&&success.LayerConfirmed&&success.Failure==null&&!success.ShouldReportCancellation(true,0));
            check("Erfolgstext beschreibt tatsächlichen Prüfumfang "+mode,mode switch{BurnVerificationMode.None=>plan.Completion(mode).Contains("Ohne Datenprüfung"),BurnVerificationMode.Quick=>plan.Completion(mode).Contains("Stichprobe"),_=>plan.Completion(mode).Contains("Vollständiger Datenvergleich erfolgreich")});
        }
    }
}
