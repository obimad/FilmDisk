using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed class BurnerInfo
{
    public string Id {get;set;}="";public string Name {get;set;}="";public string Drive {get;set;}="";public string MediaName {get;set;}="";
    public long FreeBytes {get;set;} public bool IsBlank {get;set;} public List<int> Speeds {get;set;}=[];
    public bool MediaPresent {get;set;}
    public bool MediaSupported {get;set;}=true;
    public bool MediaStateKnown {get;set;}=true;
    public string DisplayName=>$"{Drive.TrimEnd('\\')} · {Name}";
    public override string ToString()=>DisplayName;
}
public sealed record BurnResult(string Message,bool Ejected,string CompletionWarning);
public sealed class NativeBurnerService : IBurnerMediaAccess
{
    private readonly string _helper;
    public NativeBurnerService()=>_helper=Path.Combine(new ToolPaths().Root,"tools/bin/dfburn.exe");
    public async Task<List<BurnerInfo>> GetBurnersAsync(CancellationToken cancellationToken=default)
    {
        if(!File.Exists(_helper))return [];
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        string output;
        try{output=await ProcessRunner.RunAsync(_helper,["list"],timeout.Token).ConfigureAwait(false);}
        catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested){throw new IOException("Die Brennerabfrage antwortet nicht. ISO-Ausgabe bleibt verfügbar; Laufwerk prüfen und später aktualisieren.");}
        foreach(var line in output.Split('\n'))
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            using var doc=JsonDocument.Parse(line);var e=doc.RootElement;
            if(!e.TryGetProperty("burners",out var array))continue;
            return array.EnumerateArray().Select(b=>new BurnerInfo{Id=b.GetProperty("id").GetString()??"",Name=b.GetProperty("name").GetString()??"",Drive=b.GetProperty("letter").GetString()??"",MediaName=b.GetProperty("mediaName").GetString()??"",FreeBytes=b.GetProperty("free").GetInt64(),IsBlank=b.GetProperty("blank").GetBoolean(),MediaPresent=b.TryGetProperty("mediaPresent",out var present)&&present.GetBoolean(),MediaSupported=!b.TryGetProperty("mediaSupported",out var supported)||supported.GetBoolean(),MediaStateKnown=!b.TryGetProperty("mediaStateKnown",out var known)||known.GetBoolean(),Speeds=b.GetProperty("speeds").EnumerateArray().Select(x=>x.GetInt32()).ToList()}).ToList();
        }
        return [];
    }
    public async Task EjectAsync(string recorderId,CancellationToken cancellationToken=default)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try{await ProcessRunner.RunAsync(_helper,["eject",recorderId],timeout.Token).ConfigureAwait(false);}
        catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested){throw new IOException("Die Schublade antwortet nicht. Bitte am Laufwerk öffnen.");}
    }
    public async Task<BurnResult> BurnIsoAsync(string isoPath,string recorderId,IProgress<JobProgress> progress,CancellationToken cancellationToken=default,BurnVerificationMode verification=BurnVerificationMode.Quick,int speed=0,Func<BurnMediaPrompt,CancellationToken,Task<bool>>? requestMedia=null)
    {
        _ = BurnVerification.Arguments(verification);
        var image=await new ExistingDiscService().InspectAsync(isoPath,cancellationToken);
        if(image.Kind!="ISO")throw new InvalidOperationException("Zum Brennen eine ISO-Datei auswählen.");
        await using var imageLock=new FileStream(image.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(imageLock.Length!=image.SizeBytes)throw new IOException("Das ISO wurde während der Vorbereitung verändert. Bitte erneut auswählen.");
        var (device,dvdPlan)=await PrepareImageForBurnAsync(this,recorderId,image.SizeBytes,requestMedia,progress,
            token=>DvdSafetyPolicy.ValidateImageAsync(image.Path,progress,token),cancellationToken);
        if(dvdPlan!=null)
        {
            verification=BurnVerificationMode.Full;
            var capabilities=await ProcessRunner.RunAsync(_helper,["dvd-dl-capabilities"],cancellationToken);
            using var capability=JsonDocument.Parse(capabilities);
            if(!SupportsDvdDl(capability.RootElement))throw new IOException("Das installierte Brennmodul unterstützt keine verbindliche DVD-DL-Schichtgrenze. FilmDisk vollständig aktualisieren; kein Brennstart.");
        }
        cancellationToken.ThrowIfCancellationRequested();
        var args=BurnArguments(image.Path,device.Id,verification,speed,dvdPlan,imageLock.Length);
        using var diagnostic = new BurnDiagnosticLog();
        diagnostic.Write($"ISO={image.Path}; bytes={image.SizeBytes}; recorder={device.Id}; verification={verification}; speedSectors={speed}");
        var start=new ProcessStartInfo(_helper){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var arg in args)start.ArgumentList.Add(arg);
        using var process=new Process{StartInfo=start};if(!process.Start())throw new IOException("Windows-Brennmodul konnte nicht gestartet werden.");
        var messages=new BurnMessageState(image.SizeBytes,verification,dvdPlan,progress);
        using var cancel=cancellationToken.Register(()=>
        {
            progress.Report(new(0,"Brenn-Abbruch angefordert; Windows schließt den Vorgang kontrolliert ab …"));
            try{process.StandardInput.WriteLine("cancel");process.StandardInput.Flush();}catch(IOException){}
            if(messages.MayForceTerminate)_=Task.Run(async()=>{await Task.Delay(120000);try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        });
        var errors=process.StandardError.ReadToEndAsync();
        while(await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is {} line)
        {
            diagnostic.Write(line);
            messages.ReadLine(line);
        }
        await process.WaitForExitAsync();var stderr=await errors;
        diagnostic.Write($"exit={process.ExitCode}; confirmedDone={messages.Done}; stderr={stderr}; protocolFailure={messages.Failure}");
        if(messages.ShouldReportCancellation(cancellationToken.IsCancellationRequested,process.ExitCode))throw new OperationCanceledException("Brennauftrag abgebrochen. Die Disc wurde nicht zur Verwendung freigegeben.",cancellationToken);
        var failure=messages.Failure;var done=messages.Done;var layerConfirmed=messages.LayerConfirmed;var ejected=messages.Ejected;var completionWarning=messages.CompletionWarning;var currentProgress=messages.CurrentProgress;
        if(dvdPlan!=null&&done&&!layerConfirmed)failure??="DVD-DL: Schichtgrenze und Wechselbereich wurden vom Brennmodul nicht verbindlich bestätigt. Disc nicht verwenden.";
        if(process.ExitCode!=0||failure!=null||!done)throw new IOException("Brennen fehlgeschlagen: "+(failure??stderr)
            + (currentProgress == null ? "" : "\nLetzter gemeldeter Schritt: " + currentProgress.Message)
            + (diagnostic.FilePath == null ? "" : "\nBrennprotokoll: " + diagnostic.FilePath));
        var completion=dvdPlan==null?BurnVerification.Completion(verification):$"DVD+R DL geschrieben · Schichtgrenze {dvdPlan.L0Sectors:N0} Sektoren und Wechselbereich geprüft. "+(verification==BurnVerificationMode.Full?"Vollständiger Datenvergleich erfolgreich.":"Player-Prüfung vor Serienkopien erforderlich.");
        var result=new BurnResult(completion+(completionWarning.Length==0?" Schublade geöffnet.":" Hinweis: "+completionWarning),ejected,completionWarning);
        progress.Report(new(100,result.Message));return result;
    }
    public static List<string> BurnArguments(string image,string recorder,BurnVerificationMode verification,int speed,DvdBurnPlan? plan,long imageBytes)
    {
        var args=new List<string>{"burn",image,recorder};args.AddRange(BurnVerification.Arguments(plan==null?verification:BurnVerificationMode.Full));
        if(speed>0)args.AddRange(["--speed-sectors",speed.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        if(plan!=null)args.AddRange(plan.Arguments(imageBytes));
        return args;
    }
    public static async Task<(BurnerInfo Device,DvdBurnPlan? Plan)> PrepareImageForBurnAsync(IBurnerMediaAccess access,string recorderId,long imageBytes,
        Func<BurnMediaPrompt,CancellationToken,Task<bool>>? requestMedia,IProgress<JobProgress> progress,
        Func<CancellationToken,Task<DvdBurnPlan?>> validateImage,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var device=requestMedia!=null
            ?await BurnMediaPreparation.PrepareAsync(access,recorderId,imageBytes,requestMedia,progress,cancellationToken)
            :(await access.GetBurnersAsync(cancellationToken)).FirstOrDefault(b=>BurnMediaPreparation.Matches(b,recorderId))??throw new IOException("Der ausgewählte Brenner ist nicht angeschlossen.");
        if(!device.MediaStateKnown)throw new IOException("Das ausgewählte Laufwerk ist noch nicht bereit. Bitte warten und erneut prüfen.");
        if(!device.MediaPresent||!device.MediaSupported||!device.IsBlank)throw new IOException("Bitte einen leeren, beschreibbaren Rohling einlegen. Vorhandene Daten werden nicht gelöscht.");
        if(device.FreeBytes>0&&device.FreeBytes<imageBytes)throw new IOException("Das ISO-Abbild passt nicht auf den eingelegten Rohling.");
        cancellationToken.ThrowIfCancellationRequested();
        return (device,await validateImage(cancellationToken));
    }
    public static bool SupportsDvdDl(JsonElement value)=>value.TryGetProperty("type",out var kind)&&kind.GetString()=="dvd-dl-capabilities"
        &&value.TryGetProperty("protocol",out var protocol)&&protocol.ValueKind==JsonValueKind.Number&&protocol.TryGetInt32(out var number)&&number==3
        &&value.TryGetProperty("safetyChecks",out var safety)&&safety.ValueKind==JsonValueKind.True
        &&value.TryGetProperty("fixedLayerBreak",out var fixedLayer)&&fixedLayer.ValueKind==JsonValueKind.True
        &&value.TryGetProperty("writeEngine",out var engine)&&engine.ValueKind==JsonValueKind.True
        &&value.TryGetProperty("completionEject",out var eject)&&eject.ValueKind==JsonValueKind.True;
}
