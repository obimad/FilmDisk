using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed class BurnerInfo
{
    public string Id {get;set;}="";public string Name {get;set;}="";public string Drive {get;set;}="";public string MediaName {get;set;}="";
    public long FreeBytes {get;set;} public bool IsBlank {get;set;} public List<int> Speeds {get;set;}=[];
    public string DisplayName=>$"{Drive.TrimEnd('\\')} · {Name}";
    public override string ToString()=>DisplayName;
}
public sealed class NativeBurnerService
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
            return array.EnumerateArray().Select(b=>new BurnerInfo{Id=b.GetProperty("id").GetString()??"",Name=b.GetProperty("name").GetString()??"",Drive=b.GetProperty("letter").GetString()??"",MediaName=b.GetProperty("mediaName").GetString()??"",FreeBytes=b.GetProperty("free").GetInt64(),IsBlank=b.GetProperty("blank").GetBoolean(),Speeds=b.GetProperty("speeds").EnumerateArray().Select(x=>x.GetInt32()).ToList()}).ToList();
        }
        return [];
    }
    public async Task BurnIsoAsync(string isoPath,string recorderId,IProgress<JobProgress> progress,CancellationToken cancellationToken=default,bool verify=true,int speed=0)
    {
        var image=await new ExistingDiscService().InspectAsync(isoPath,cancellationToken);
        if(image.Kind!="ISO")throw new InvalidOperationException("Zum Brennen eine ISO-Datei auswählen.");
        var devices=await GetBurnersAsync(cancellationToken);
        var device=devices.FirstOrDefault(b=>b.Id==recorderId||b.DisplayName==recorderId||b.Drive.TrimEnd('\\').Equals(recorderId.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))??throw new IOException("Der ausgewählte Brenner ist nicht angeschlossen.");
        if(!device.IsBlank)throw new IOException("Bitte einen leeren, beschreibbaren Rohling einlegen. Vorhandene Daten werden nicht gelöscht.");
        if(device.FreeBytes>0&&device.FreeBytes<image.SizeBytes)throw new IOException("Das ISO-Abbild passt nicht auf den eingelegten Rohling.");
        var args=new List<string>{"burn",image.Path,device.Id,"--no-eject"};if(verify)args.Add("--verify");if(speed>0)args.AddRange(["--speed-sectors",speed.ToString()]);
        var start=new ProcessStartInfo(_helper){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var arg in args)start.ArgumentList.Add(arg);
        using var process=new Process{StartInfo=start};if(!process.Start())throw new IOException("Windows-Brennmodul konnte nicht gestartet werden.");
        using var cancel=cancellationToken.Register(()=>
        {
            progress.Report(new(0,"Brenn-Abbruch angefordert; Windows schließt den Vorgang kontrolliert ab …"));
            try{process.StandardInput.WriteLine("cancel");process.StandardInput.Flush();}catch(IOException){}
            _=Task.Run(async()=>{await Task.Delay(30000);try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        });
        string? failure=null;bool done=false;double last=0;
        var errors=process.StandardError.ReadToEndAsync();
        while(await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is {} line)
        {
            using var doc=JsonDocument.Parse(line);var e=doc.RootElement;var type=e.GetProperty("type").GetString();
            if(type=="error")failure=e.GetProperty("message").GetString();
            if(type=="done")done=true;
            if(type=="progress")
            {
                var phase=e.GetProperty("phase").GetString();var fraction=e.GetProperty("fraction").GetDouble();
                var pc=phase switch{"writing"=>2+fraction*90,"finalizing"=>93,"verifying"=>96,"completed"=>99,_=>1};last=Math.Max(last,pc);
                var label=phase switch{"preparing"=>"ISO und Brenner prüfen","validating"=>"Rohling prüfen","formatting"=>"Rohling vorbereiten","initializing"=>"Brenner vorbereiten","calibrating"=>"Laser kalibrieren","writing"=>"Disc schreiben","finalizing"=>"Disc abschließen","verifying"=>"Gebrannte Daten überprüfen","completed"=>"Brennvorgang abgeschlossen",_=>"Windows-Brennmodul arbeitet"};
                var detail=e.TryGetProperty("bytesDone",out var bytes)?$" · {bytes.GetInt64()/1e9:0.00} / {image.SizeBytes/1e9:0.00} GB":"";
                progress.Report(new(last,label+detail));
            }
            else if(type=="log")progress.Report(new(last,e.GetProperty("message").GetString()??""));
        }
        await process.WaitForExitAsync();var stderr=await errors;cancellationToken.ThrowIfCancellationRequested();
        if(process.ExitCode!=0||failure!=null||!done)throw new IOException("Brennen fehlgeschlagen: "+(failure??stderr));
        progress.Report(new(100,verify?"Disc gebrannt und mit Windows überprüft.":"Disc erfolgreich gebrannt."));
    }
}
