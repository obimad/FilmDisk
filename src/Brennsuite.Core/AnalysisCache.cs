using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed class AnalysisCache
{
    public const int Schema = 2;
    private readonly string _directory;
    public AnalysisCache(string? directory = null) => _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Brennsuite","media-cache-v2");
    public static async Task<string> FingerprintAsync(string path,CancellationToken ct=default)
    {
        var file=new FileInfo(path); if(!file.Exists)throw new FileNotFoundException("Quelldatei fehlt.",path);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{Path.GetFullPath(path).ToUpperInvariant()}|{file.Length}|{file.LastWriteTimeUtc.Ticks}|{Schema}"));
        await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,true);
        var buffer=new byte[65536];var count=await stream.ReadAsync(buffer,ct);hash.AppendData(buffer.AsSpan(0,count));
        if(stream.Length>buffer.Length){stream.Position=Math.Max(0,stream.Length-buffer.Length);count=await stream.ReadAsync(buffer,ct);hash.AppendData(buffer.AsSpan(0,count));}
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    public async Task<MediaInfo?> ReadAsync(string path,bool full,CancellationToken ct=default)
    {
        var key=await FingerprintAsync(path,ct);var file=Path.Combine(_directory,key+".json");
        if(!File.Exists(file))return null;
        try
        {
            var entry=JsonSerializer.Deserialize<CacheEntry>(await File.ReadAllTextAsync(file,ct),ProjectStore.Options);
            if(entry?.Schema!=Schema || entry.Fingerprint!=key || entry.Info==null || full&&!entry.Info.FullScanCompleted)return null;
            return entry.Info;
        }
        catch(Exception ex) when(ex is JsonException or IOException){return null;}
    }
    public async Task SaveAsync(string path,MediaInfo info,string? expectedFingerprint=null,CancellationToken ct=default)
    {
        var key=await FingerprintAsync(path,ct);
        if(expectedFingerprint!=null&&expectedFingerprint!=key)throw new IOException("Die Quelldatei wurde während der Analyse verändert. Bitte erneut prüfen.");
        if(!info.FullScanCompleted && (await ReadAsync(path,true,ct)) is not null)return;
        var copy=JsonSerializer.Deserialize<MediaInfo>(JsonSerializer.Serialize(info,ProjectStore.Options),ProjectStore.Options)!;
        foreach(var track in copy.AudioStreams)track.Enabled=true;
        Directory.CreateDirectory(_directory);var dest=Path.Combine(_directory,key+".json");var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(new CacheEntry{Fingerprint=key,Info=copy},ProjectStore.Options),ct);File.Move(temp,dest,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    private sealed class CacheEntry { public int Schema {get;set;}=AnalysisCache.Schema;public string Fingerprint{get;set;}="";public MediaInfo? Info{get;set;} }
}
