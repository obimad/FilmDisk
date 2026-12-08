using System.Text;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed class DiscArtifactInfo
{
    public string Path {get;set;}="";
    public string Name {get;set;}="";
    public string Kind {get;set;}="";
    public long SizeBytes {get;set;}
    public DateTime ModifiedUtc {get;set;}
    public override string ToString()=>$"{Name} · {Kind} · {SizeBytes/1e9:0.00} GB";
}
public static class DiscLibraryStore
{
    private static readonly SemaphoreSlim Gate=new(1,1);
    private static string StorePath=>System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Brennsuite","disc-library.json");
    public static async Task<List<DiscArtifactInfo>> LoadAsync()
    {
        await Gate.WaitAsync();try{return File.Exists(StorePath)?JsonSerializer.Deserialize<List<DiscArtifactInfo>>(await File.ReadAllTextAsync(StorePath),ProjectStore.Options)??[]:[];}catch(JsonException){return [];}finally{Gate.Release();}
    }
    public static async Task SaveAsync(IEnumerable<DiscArtifactInfo> entries)
    {
        await Gate.WaitAsync();var temp=StorePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StorePath)!);await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(entries.DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase),ProjectStore.Options));File.Move(temp,StorePath,true);}finally{if(File.Exists(temp))File.Delete(temp);Gate.Release();}
    }
}
public sealed class ExistingDiscService
{
    public Task<DiscArtifactInfo> InspectAsync(string path,CancellationToken cancellationToken=default)=>Task.Run(()=>Inspect(path,cancellationToken),cancellationToken);
    private static DiscArtifactInfo Inspect(string path,CancellationToken ct)
    {
        path=System.IO.Path.GetFullPath(path);ct.ThrowIfCancellationRequested();
        if(File.Exists(path))
        {
            var file=new FileInfo(path);
            if(!file.Extension.Equals(".iso",StringComparison.OrdinalIgnoreCase)||file.Length<32768||file.Length%2048!=0)throw new InvalidDataException("Bitte eine gültige ISO-Abbilddatei wählen.");
            using var stream=File.OpenRead(path);stream.Position=32768;var bytes=new byte[(int)Math.Min(64*1024,file.Length-32768)];stream.ReadExactly(bytes);var header=Encoding.ASCII.GetString(bytes);
            if(!header.Contains("CD001")&&!header.Contains("NSR02")&&!header.Contains("NSR03"))throw new InvalidDataException("Kein ISO9660-/UDF-Dateisystem im Abbild gefunden.");
            return new(){Path=path,Name=System.IO.Path.GetFileNameWithoutExtension(path),Kind="ISO",SizeBytes=file.Length,ModifiedUtc=file.LastWriteTimeUtc};
        }
        if(!Directory.Exists(path))throw new DirectoryNotFoundException("Die gespeicherte Disc-Datei bzw. der Ordner ist nicht mehr vorhanden: "+path);
        if(System.IO.Path.GetFileName(path.TrimEnd('\\','/')).Equals("VIDEO_TS",StringComparison.OrdinalIgnoreCase)||System.IO.Path.GetFileName(path.TrimEnd('\\','/')).Equals("BDMV",StringComparison.OrdinalIgnoreCase))path=Directory.GetParent(path)!.FullName;
        string kind;
        if(File.Exists(System.IO.Path.Combine(path,"VIDEO_TS","VIDEO_TS.IFO")))kind="DVD-Ordner";
        else if(File.Exists(System.IO.Path.Combine(path,"BDMV","index.bdmv")))kind="Blu-ray/UHD-Ordner";
        else throw new InvalidDataException("Kein fertiger VIDEO_TS- oder BDMV-Disc-Ordner gefunden.");
        long size=0;foreach(var file in Directory.EnumerateFiles(path,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint})){ct.ThrowIfCancellationRequested();size+=new FileInfo(file).Length;}
        return new(){Path=path,Name=new DirectoryInfo(path).Name,Kind=kind,SizeBytes=size,ModifiedUtc=Directory.GetLastWriteTimeUtc(path)};
    }
    public async Task CreateIsoAsync(string folder,string isoPath,IProgress<JobProgress> progress,CancellationToken cancellationToken=default)
    {
        var source=await InspectAsync(folder,cancellationToken);
        if(source.Kind=="ISO")throw new InvalidOperationException("Diese Datei ist bereits ein ISO-Abbild.");
        if(source.Kind=="DVD-Ordner"&&source.SizeBytes>DvdSafetyPolicy.SingleLayerLimit)throw new InvalidDataException("Große DVD-Ordner benötigen eine geprüfte Layer-Break-Planung. Im FilmDisk-Projekt einen DVD-DL-Master als ISO erstellen; ISO und .dvd-master.json gemeinsam zum Brennen verwenden.");
        isoPath=System.IO.Path.GetFullPath(isoPath);
        if(isoPath.StartsWith(source.Path.TrimEnd('\\','/')+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Bitte die ISO außerhalb des fertigen Disc-Ordners speichern.");
        if(File.Exists(isoPath))throw new IOException("Die Zieldatei existiert bereits. Bitte einen anderen Namen wählen.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(isoPath)!);
        var tools=new ToolPaths();var jobDir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Brennsuite-Disc-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(jobDir);
        var job=System.IO.Path.Combine(jobDir,"iso.json");await File.WriteAllTextAsync(job,JsonSerializer.Serialize(new{source=source.Path,destination=isoPath,label=source.Name,kind=source.Kind=="DVD-Ordner"?"dvd":"bd"}),cancellationToken);
        await ProcessRunner.RunAsync(tools.Node,[System.IO.Path.Combine(tools.Root,"backend/disc-tools.cjs"),job],cancellationToken,line=>
        {
            try{using var doc=JsonDocument.Parse(line);var e=doc.RootElement;if(e.TryGetProperty("message",out var msg))progress.Report(new(e.TryGetProperty("percent",out var pc)?pc.GetDouble():0,msg.GetString()??"ISO erstellen"));}catch(JsonException){}
        },tools.Root,new Dictionary<string,string>{{"NODE_PATH",System.IO.Path.Combine(tools.Root,"backend/node_modules")}});
        if(!File.Exists(isoPath))throw new IOException("Es wurde keine ISO-Datei erzeugt.");
        var entries=await DiscLibraryStore.LoadAsync();entries.RemoveAll(x=>x.Path.Equals(isoPath,StringComparison.OrdinalIgnoreCase));entries.Add(await InspectAsync(isoPath,cancellationToken));await DiscLibraryStore.SaveAsync(entries);
    }
}
