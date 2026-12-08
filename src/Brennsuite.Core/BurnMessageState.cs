using System.Text.Json;

namespace Brennsuite.Core;

/// <summary>Malformed status must never detach the app from an active burner process.</summary>
public sealed class BurnMessageState(long imageBytes,BurnVerificationMode verification,DvdBurnPlan? plan,IProgress<JobProgress> progress)
{
    private readonly BurnProgressTracker _tracker=new(imageBytes,verification:verification);
    public string? Failure {get;private set;}
    public bool Done {get;private set;}
    public bool LayerConfirmed {get;private set;}
    public bool Ejected {get;private set;}
    public string CompletionWarning {get;private set;}="";
    public JobProgress? CurrentProgress {get;private set;}
    public bool MayForceTerminate=>plan==null;
    public bool ShouldReportCancellation(bool requested,int exitCode)=>requested&&!(exitCode==0&&Done&&LayerConfirmed&&Failure==null);

    public void ReadLine(string line)
    {
        try
        {
            using var doc=JsonDocument.Parse(line);var e=doc.RootElement;
            var type=e.GetProperty("type").GetString();
            if(type=="error")Failure=(e.GetProperty("message").GetString()??"")+(e.TryGetProperty("code",out var code)?" · "+code.GetString():"");
            else if(type=="done")
            {
                var confirmed=plan?.Confirms(e,verification)??true;
                var warning=e.TryGetProperty("completionWarning",out var value)?value.GetString()??"":"";
                var ejected=e.TryGetProperty("ejected",out var opened)&&opened.ValueKind==JsonValueKind.True;
                if(!ejected&&warning.Length==0)warning="Die Schubladenöffnung wurde nicht bestätigt. Bitte manuell öffnen.";
                LayerConfirmed=confirmed;CompletionWarning=warning;Ejected=ejected;Done=true;
            }
            else if(type=="progress")
            {
                CurrentProgress=_tracker.Read(e);progress.Report(CurrentProgress);
            }
            else if(type is "log" or "warning")progress.Report(new(CurrentProgress?.Percent??0,e.GetProperty("message").GetString()??""){Indeterminate=CurrentProgress?.Indeterminate??false});
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            Failure??="Ungültige Statusmeldung des Brennmoduls. Der laufende Auftrag wird bis zum Prozessende weiter überwacht; kein Prüferfolg.";
        }
    }
}
