using System.Text.Json;

namespace Brennsuite.Core;

public sealed class SuiteService
{
    public ToolPaths Tools { get; } = new();
    public HardwareCapabilities Capabilities { get; private set; } = new(false,false,false,"Hardware wird geprüft …");
    public async Task<MediaInfo> ProbeAsync(string path,bool deep = false,CancellationToken cancellationToken = default,IProgress<ScanProgress>? progress=null)
    {
        var cache=new AnalysisCache();var cached=await cache.ReadAsync(path,deep,cancellationToken).ConfigureAwait(false);
        if(cached!=null){progress?.Report(new(1,"Gespeicherte Analyse wiederverwendet",cached.DurationSeconds,cached.DurationSeconds));return cached;}
        var fingerprint=await AnalysisCache.FingerprintAsync(path,cancellationToken).ConfigureAwait(false);
        var info=await new MediaProbe(Tools).ProbeAsync(path,deep,cancellationToken,progress).ConfigureAwait(false);
        await cache.SaveAsync(path,info,fingerprint,cancellationToken).ConfigureAwait(false);return info;
    }

    public async Task<HardwareCapabilities> DetectHardwareAsync(CancellationToken cancellationToken = default)
    {
        async Task<bool> Test(string size,string encoder,string[] extra)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(25));
                await ProcessRunner.RunAsync(Tools.Ffmpeg,new[]{"-hide_banner","-loglevel","error","-f","lavfi","-i",$"color=size={size}:rate=24","-t","0.2"}.Concat(extra).Concat(new[]{"-c:v",encoder,"-f","null","NUL"}),timeout.Token);
                return true;
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or System.ComponentModel.Win32Exception) { return false; }
        }
        var h264 = await Test("1920x1080","h264_nvenc",["-preset","p5","-bluray-compat","1"]);
        var hevc = await Test("3840x2160","hevc_nvenc",["-pix_fmt","p010le","-profile:v","main10","-preset","p5"]);
        var mpeg = await Test("720x576","mpeg2_qsv",["-vf","format=nv12"]);
        var intelAvc = await Test("1920x1080","h264_qsv",["-profile:v","high","-level:v","41","-g","24","-bf","3","-b:v","12M","-maxrate","38M","-bufsize","30M"]);
        var intelHevc = await Test("3840x2160","hevc_qsv",["-pix_fmt","p010le","-profile:v","main10","-level:v","51","-g","24","-bf","3","-b:v","12M","-maxrate","90M","-bufsize","90M"]);
        Capabilities = new(h264,hevc,mpeg,$"RTX / NVENC: {(h264 ? "H.264 ✓" : "nicht verfügbar")} · {(hevc ? "HEVC Main10 ✓" : "HEVC nicht verfügbar")} | Intel Quick Sync: {(mpeg ? "MPEG-2 ✓" : "MPEG-2 CPU")} · {(intelAvc?"H.264 ✓":"")} · {(intelHevc?"HEVC ✓":"")}",intelAvc,intelHevc);
        return Capabilities;
    }
    public async Task GenerateThumbnailAsync(string path,string output,double seconds = 0,CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        await ProcessRunner.RunAsync(Tools.Ffmpeg,["-hide_banner","-loglevel","error","-y","-ss",seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),"-i",path,"-frames:v","1","-vf","scale=w=trunc(iw*sar/2)*2:h=ih,setsar=1,scale=960:-1",output],cancellationToken);
    }
    public async Task<string[]> GetRecordersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return (await new NativeBurnerService().GetBurnersAsync(cancellationToken)).Select(x=>x.DisplayName).ToArray();
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception) { return []; }
    }
    public async Task<BurnResult?> ExportAsync(DiscProject p,OutputRequest request,Func<string,Task> renderMenus,IProgress<JobProgress> progress,CancellationToken cancellationToken = default,Func<BurnMediaPrompt,CancellationToken,Task<bool>>? requestMedia=null)
    {
        var dvdSafetyErrors=DvdSafetyPolicy.ValidateOutput(p,request);if(dvdSafetyErrors.Count>0)throw new InvalidDataException(string.Join("\n",dvdSafetyErrors));
        var errors = ProjectValidator.Validate(p);
        errors.AddRange(ProjectValidator.ValidateOutput(request,request.Kind == OutputKind.Burn ? await GetRecordersAsync(cancellationToken) : []));
        if (errors.Count > 0) throw new InvalidDataException(string.Join("\n",errors));
        var finalPath = Path.GetFullPath(request.Path);
        if (File.Exists(finalPath)&&!request.Overwrite) throw new IOException("Die Zieldatei existiert bereits. Bitte einen anderen Namen wählen.");
        var sourcePaths=p.Media.Select(x=>x.Path).Concat(p.Menus.SelectMany(x=>new[]{x.BackgroundPath,x.AudioPath}.Concat(x.Elements.Select(e=>e.ImagePath)))).Where(x=>!string.IsNullOrWhiteSpace(x));
        if(sourcePaths.Any(x=>Path.GetFullPath(x).Equals(finalPath,StringComparison.OrdinalIgnoreCase)))throw new IOException("Eine Quelldatei darf nicht als Ausgabe überschrieben werden.");
        if(request.Kind!=OutputKind.Folder&&!Path.GetExtension(finalPath).Equals(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Bitte für das Disc-Abbild einen Dateinamen mit .iso wählen.");
        if (Directory.Exists(finalPath) && Directory.EnumerateFileSystemEntries(finalPath).Any()) throw new IOException("Der Ausgabeordner muss leer sein.");
        var baseDir = request.Kind == OutputKind.Folder ? Path.GetDirectoryName(finalPath)! : Path.GetDirectoryName(finalPath)!;
        Directory.CreateDirectory(baseDir);
        var workBase=string.IsNullOrWhiteSpace(request.WorkDirectory)?(string.IsNullOrWhiteSpace(p.WorkFolder)?baseDir:p.WorkFolder):request.WorkDirectory;
        Directory.CreateDirectory(workBase);
        var work = Path.Combine(Path.GetFullPath(workBase),"Brennsuite-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(work);
        var menuDir = Path.Combine(work,"menus"); Directory.CreateDirectory(menuDir);
        var logPath = finalPath.TrimEnd(Path.DirectorySeparatorChar) + ".brennsuite.log";
        using var log = new StreamWriter(logPath,false,System.Text.Encoding.UTF8) { AutoFlush = true };
        progress.Report(new(0,"Projekt und Quelldateien prüfen …"));
        var scanWeights=p.Media.Select(x=>Math.Max(1,x.Info?.DurationSeconds??1)).ToArray();var scanTotal=scanWeights.Sum();double scanDone=0;
        for(var mediaIndex=0;mediaIndex<p.Media.Count;mediaIndex++)
        {
            var media=p.Media[mediaIndex];var index=mediaIndex;
            cancellationToken.ThrowIfCancellationRequested();
            var scanStart=scanDone;var scanWeight=scanWeights[index];
            progress.Report(new(1+8d*scanStart/scanTotal,$"Kurzanalyse {index+1}/{p.Media.Count}: {media.Name} …"));
            var selected = media.Info?.AudioStreams.ToDictionary(x=>x.Index,x=>x.Enabled);
            media.Info = await ProbeAsync(media.Path,false,cancellationToken);
            if(AnalysisPolicy.NeedsFullScan(media.Info,p.Format,p.EncodingPolicy,p.Pal))
            {
                var name=media.Name;
                var detailProgress=new Progress<ScanProgress>(s=>progress.Report(new(1+8d*(scanStart+scanWeight*s.Fraction)/scanTotal,$"{s.Stage}: {name} · {s.Fraction:P0} · {TimeSpan.FromSeconds(Math.Max(0,s.Seconds)):hh\\:mm\\:ss} / {TimeSpan.FromSeconds(Math.Max(0,s.DurationSeconds)):hh\\:mm\\:ss}"){StagePercent=s.Fraction*100}));
                media.Info=await ProbeAsync(media.Path,true,cancellationToken,detailProgress);
            }
            else progress.Report(new(1+8d*(scanStart+scanWeight)/scanTotal,$"{media.Name}: {(media.Info.FullScanCompleted?"Gespeicherte Vollanalyse übernommen":"Vollprüfung übersprungen; Umwandlung anhand des Zielformats festgelegt")}."));
            scanDone+=scanWeight;
            if(selected!=null) foreach(var track in media.Info.AudioStreams) if(selected.TryGetValue(track.Index,out var enabled))track.Enabled=enabled;
            var d = Compatibility.Decide(media.Info,p.Format,p.EncodingPolicy,p.Pal);
            log.WriteLine($"{media.Name}: {d.VideoReason} | {d.AudioReason}");
            if (p.EncodingPolicy == EncodingPolicy.Never && d.NeedsEncoding && media.Role != MediaRole.Intro) throw new InvalidDataException($"{media.Name}: Keine Neukodierung erlaubt. {d.VideoReason} {d.AudioReason}");
        }
        var currentErrors=ProjectValidator.Validate(p);
        if(currentErrors.Count>0)throw new InvalidDataException(string.Join("\n",currentErrors));
        progress.Report(new(9,"Menügrafiken rendern …"));
        var sourceBytes = p.Media.Sum(x => new FileInfo(x.Path).Length);
        var drive = new DriveInfo(Path.GetPathRoot(work)!);
        if (drive.AvailableFreeSpace < Math.Max(512L*1024*1024,sourceBytes*2)) throw new IOException("Nicht genügend freier Speicher für Arbeitsdateien und Disc-Image.");
        await renderMenus(menuDir);
        var decisions = p.Media.ToDictionary(x=>x.Id,x=>Compatibility.Decide(x.Info!,p.Format,p.EncodingPolicy,p.Pal));
        var payload = new { project = p, output = request, work, menuDir, ffmpeg = Tools.Ffmpeg, ffprobe = Tools.Ffprobe, capabilities = Capabilities, decisions };
        var input = Path.Combine(work,"job.json"); await File.WriteAllTextAsync(input,JsonSerializer.Serialize(payload,ProjectStore.Options),cancellationToken);
        try
        {
            await ProcessRunner.RunAsync(Tools.Node,[Path.Combine(Tools.Root,"backend/bridge.cjs"),input],cancellationToken,line =>
            {
                lock(log) log.WriteLine(line);
                try
                {
                    using var data=JsonDocument.Parse(line);var e=data.RootElement;
                    if(e.TryGetProperty("message",out var msg)&&e.TryGetProperty("percent",out var percent)&&percent.ValueKind==JsonValueKind.Number&&percent.TryGetDouble(out var value)&&double.IsFinite(value))
                    {
                        double? stage=null;if(e.TryGetProperty("stagePercent",out var sp)&&sp.ValueKind==JsonValueKind.Number&&sp.TryGetDouble(out var s)&&double.IsFinite(s))stage=Math.Clamp(s,0,100);
                        progress.Report(new(Math.Clamp(value,0,100)*(request.Kind==OutputKind.Burn?.90:1),msg.GetString()??""){StagePercent=stage});
                    }
                }catch(JsonException){}
            },Tools.Root,new Dictionary<string,string>{{"NODE_PATH",Path.Combine(Tools.Root,"backend/node_modules")}});
            if (request.Kind == OutputKind.Iso && !File.Exists(finalPath)) throw new IOException("Das Backend hat keine ISO-Datei erzeugt.");
            BurnResult? burnResult=null;
            if (request.Kind == OutputKind.Burn)
            {
                // This path is entered only after the user explicitly selects Burn and starts the job in the app.
                burnResult=await new NativeBurnerService().BurnIsoAsync(finalPath,request.Recorder,new Progress<JobProgress>(s=>progress.Report(s with { Percent = 90 + s.Percent * .10 })),cancellationToken,verification:request.Verification,requestMedia:requestMedia);
            }
            try
            {
                var library=await DiscLibraryStore.LoadAsync();
                library.RemoveAll(x=>x.Path.Equals(finalPath,StringComparison.OrdinalIgnoreCase));var finalArtifact=await new ExistingDiscService().InspectAsync(finalPath,cancellationToken);finalArtifact.Name=p.Name;library.Add(finalArtifact);
                if(request.Kind!=OutputKind.Folder){var discArtifact=await new ExistingDiscService().InspectAsync(Path.Combine(work,"authored"),cancellationToken);discArtifact.Name=p.Name+" – Disc-Dateien";library.Add(discArtifact);}
                await DiscLibraryStore.SaveAsync(library);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){progress.Report(new(100,"Ausgabe erstellt; Archiv konnte nicht aktualisiert werden: "+ex.Message));}
            progress.Report(new(100,$"Disc-Dateien gespeichert: {Path.Combine(work,"authored")}"));
            progress.Report(new(100,$"Fertig: {finalPath}"));
            return burnResult;
        }
        catch (OperationCanceledException) { progress.Report(new(0,"Abgebrochen. Arbeitsdateien bleiben zur Prüfung erhalten.")); throw; }
        // Keep job metadata and work files for reproducibility; no recursive deletion of user output.
    }
}
