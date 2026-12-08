using System.Text.Json;

namespace Brennsuite.Core;

public static class DvdSafetyPolicy
{
    public const long SingleLayerLimit=4_700_000_000;
    public const string DualLayerNotice="DVD+R DL: FilmDisk setzt die Schichtgrenze aus der geprüften Master-ISO verbindlich und prüft sie nach dem Brennen. ISO und .dvd-master.json zusammen aufbewahren. Vor Serienkopien einen Prüfling auf dem Zielplayer testen.";
    public static List<string> ValidateOutput(DiscProject project,OutputRequest output)=>[];

    public static async Task<DvdBurnPlan?> ValidateImageAsync(string path,IProgress<JobProgress> progress,CancellationToken cancellationToken=default)
    {
        var tools=new ToolPaths();bool done=false,dvdDetected=false;string? refusal=null;DvdBurnPlan? plan=null;
        try
        {
            await ProcessRunner.RunAsync(tools.Node,[Path.Combine(tools.Root,"backend/dvd-image-check.cjs"),path,"--burn-plan"],cancellationToken,line=>
            {
                try
                {
                    using var data=JsonDocument.Parse(line);var value=data.RootElement;
                    if(!value.TryGetProperty("type",out var kind))return;
                    if(kind.GetString()=="done")
                    {
                        dvdDetected=value.TryGetProperty("dvd",out var dvd)&&dvd.ValueKind==JsonValueKind.True;
                        if(value.TryGetProperty("layerBreak",out var layer)&&layer.ValueKind==JsonValueKind.Object)
                            plan=new(value.GetProperty("bytes").GetInt64(),layer.GetProperty("l0Sectors").GetInt64(),value.GetProperty("masterSha256").GetString()??"");
                        done=true;
                    }
                    else if(kind.GetString()=="error")refusal=value.GetProperty("message").GetString();
                    else if(kind.GetString()=="progress")progress.Report(new(0,value.TryGetProperty("message",out var message)?message.GetString()??"DVD-Abbild prüfen":"DVD-Abbild prüfen"){StagePercent=value.GetProperty("percent").GetDouble()});
                }
                catch(JsonException){ }
            },tools.Root);
        }
        catch(IOException) when(refusal!=null){throw new InvalidDataException(refusal);}
        if(!done)throw new InvalidDataException("Die DVD-Sicherheitsprüfung wurde nicht vollständig abgeschlossen. Kein Brennstart.");
        if(dvdDetected&&new FileInfo(path).Length>SingleLayerLimit&&plan==null)throw new InvalidDataException("DVD-DL: Kein verbindlicher Master-Brennplan empfangen. Kein Brennstart.");
        if(plan!=null)plan.Arguments(new FileInfo(path).Length);
        return plan;
    }
}
