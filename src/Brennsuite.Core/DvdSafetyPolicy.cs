using System.Text.Json;

namespace Brennsuite.Core;

public static class DvdSafetyPolicy
{
    public const long SingleLayerLimit=4_700_000_000;
    public const string DualLayerNotice="DVD-Dual-Layer ist für ISO/Brennen vorläufig gesperrt: Ein verlässlich gesteuerter physischer Layer-Break ist noch nicht abgenommen. DVD 4,7 GB wählen oder einen Disc-Ordner für externes Mastering ausgeben.";
    public static List<string> ValidateOutput(DiscProject project,OutputRequest output)=>project.Format==DiscFormat.Dvd&&project.CapacityGb>4.7&&output.Kind!=OutputKind.Folder?[DualLayerNotice]:[];

    public static async Task ValidateImageAsync(string path,IProgress<JobProgress> progress,CancellationToken cancellationToken=default)
    {
        var tools=new ToolPaths();bool done=false;string? refusal=null;
        try
        {
            await ProcessRunner.RunAsync(tools.Node,[Path.Combine(tools.Root,"backend/dvd-image-check.cjs"),path],cancellationToken,line=>
            {
                try
                {
                    using var data=JsonDocument.Parse(line);var value=data.RootElement;
                    if(!value.TryGetProperty("type",out var kind))return;
                    if(kind.GetString()=="done")done=true;
                    else if(kind.GetString()=="error")refusal=value.GetProperty("message").GetString();
                    else if(kind.GetString()=="progress")progress.Report(new(0,"DVD-Abbild vor dem Brennen auf Video-Einsprungpunkte prüfen …"){StagePercent=value.GetProperty("percent").GetDouble()});
                }
                catch(JsonException){ }
            },tools.Root);
        }
        catch(IOException) when(refusal!=null){throw new InvalidDataException(refusal);}
        if(!done)throw new InvalidDataException("Die DVD-Sicherheitsprüfung wurde nicht vollständig abgeschlossen. Kein Brennstart.");
    }
}
