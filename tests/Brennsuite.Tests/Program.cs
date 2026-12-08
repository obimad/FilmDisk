using System.Reflection;
using System.Text.Json;
using Brennsuite.Core;
if (args is ["--callback-child"]) { Console.WriteLine(Environment.ProcessId); for (var index = 0; index < 100_000; index++) Console.WriteLine("callback-child-data"); return; }
var failures = new List<string>();
void Check(string name, bool pass) { Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}"); if (!pass) failures.Add(name); }
var core = Assembly.Load("Brennsuite.Core");
Check("Projektmodell vorhanden", core.GetType("Brennsuite.Core.DiscProject") != null);
Check("ISO-Ausgabe separat vorhanden", core.GetType("Brennsuite.Core.ProjectValidator") != null);
Check("Konservative Streamcopy-Prüfung vorhanden", core.GetType("Brennsuite.Core.Compatibility") != null);
Check("Kapitelmarken besitzen gemeinsame Regeln für die visuelle Bearbeitung",core.GetType("Brennsuite.Core.ChapterEditing")!=null);
Check("Brennstart besitzt einen vorbereitenden Rohlingdialog statt sofortigem Abbruch",core.GetType("Brennsuite.Core.BurnMediaPreparation")!=null);
await BurnMediaChecks.Run(Check);
await ChapterChecks.Run(Check);
Check("Vollprüfung besitzt eine ausdrückliche Anzeige ohne vorgetäuschten Lesefortschritt", core.GetType("Brennsuite.Core.BurnProgressTracker") != null && typeof(JobProgress).GetProperty("Indeterminate") != null);
BurnProgressChecks.Run(Check);
BurnVerificationChecks.Run(Check);
DvdSafetyChecks.Run(Check);
DvdBurnPlanChecks.Run(Check);
BurnMessageChecks.Run(Check);
if(args is ["--dvd-verification-helper",var verificationHelper])await DvdVerificationAgreementChecks.Run(verificationHelper,Check);
if(args is ["--dvd-dl-plan",var dvdMaster])
{
    var plan=await DvdSafetyPolicy.ValidateImageAsync(dvdMaster,new Progress<JobProgress>());
    Check("Tatsächliche Master-ISO liefert den geprüften DVD-DL-Brennplan",plan!=null&&plan.Arguments(new FileInfo(dvdMaster).Length).Length==4);
    using var metadata=JsonDocument.Parse(await File.ReadAllTextAsync(dvdMaster+".dvd-master.json"));
    Check("Sektorzahl und Prüfsumme überstehen Node-Core-Übergabe unverändert",plan?.L0Sectors==metadata.RootElement.GetProperty("l0Sectors").GetInt64()&&plan.Sha256==metadata.RootElement.GetProperty("sha256").GetString());
}
if (args is ["--dvd-safety", var acceptedDvd, var rejectedDvd])
{
    var fileProgress = new Progress<JobProgress>();
    await DvdSafetyPolicy.ValidateImageAsync(acceptedDvd, fileProgress);
    Check("Ausgelieferter Node-Dateiprüfer bestätigt korrigierte DVD ohne Recorder", true);
    var refusedDvd = false;
    try { await DvdSafetyPolicy.ValidateImageAsync(rejectedDvd, fileProgress); }
    catch (InvalidDataException ex) { refusedDvd = ex.Message.Contains("Dual-Layer") || ex.Message.Contains("Sequenzheader"); }
    Check("Dateiprüfer übermittelt DVD-Sperre sauber an Core ohne Recorder", refusedDvd);
}
var fastDvdInput=new MediaInfo{Codec="h264",Width=1920,Height=1080,Fps=25,PixelFormat="yuv420p",BitRate=22_000_000,ColorTransfer="bt709"};
var probePolicy=core.GetType("Brennsuite.Core.AnalysisPolicy");
Check("Vollprüfung wird für ohnehin umzukodierende SDR-Dateien geplant übersprungen",probePolicy!=null && (bool)probePolicy.GetMethod("NeedsFullScan")!.Invoke(null,[fastDvdInput,DiscFormat.Dvd,EncodingPolicy.Automatic,true])! == false);
var output = new OutputRequest { Kind = OutputKind.Iso, Path = "D:/Film.iso" };
Check("ISO ohne angeschlossenen Brenner", ProjectValidator.ValidateOutput(output,[]).Count == 0);
output.Kind = OutputKind.Burn;
Check("Brennen ohne Laufwerk wird zurückgewiesen", ProjectValidator.ValidateOutput(output,[]).Count == 1);
var project = DiscProject.CreateDefault();
var main = new MediaAsset { Name = "Hauptfilm", Role = MediaRole.MainFilm, Path = "D:/Film.mp4", Info = new MediaInfo { DurationSeconds = 120 } };
main.Chapters.Add(new Chapter { Name = "Mitte", Seconds = 60 }); project.Media.Add(main);
project.Menus[0].Elements.First(x=>x.Kind==ElementKind.Button).TargetId=main.Id;
var file = Path.Combine(Path.GetTempPath(),"brennsuite-test-"+Guid.NewGuid().ToString("N")+".json");
await ProjectStore.SaveAsync(project,file);var restored=await ProjectStore.LoadAsync(file);File.Delete(file);
Check("Projekt mit Untermenü, Typografie und Kapiteln bleibt erhalten",restored.Menus.Count==2&&restored.Media[0].Chapters[0].Seconds==60&&restored.Menus[0].Elements[0].FontSize==84);
Check("Vollständiges Projekt ohne verwaiste Ziele",ProjectValidator.Validate(restored,false).Count==0);
restored.Menus[0].Elements.First(x=>x.Kind==ElementKind.Button).TargetId="missing";
Check("Verwaister Button verhindert Ausgabe",ProjectValidator.Validate(restored,false).Any(x=>x.Contains("Zielfilm")));
var unknown=new MediaInfo{Codec="h264",Width=1920,Height=1080,Fps=24,Profile="High",Level=41,PixelFormat="yuv420p",BitRate=12_000_000,HasAudio=true,AudioCodec="aac",AudioSampleRate=48000};
Check("Unbekannte GOP wird nicht als sichere Übernahme behandelt",!Compatibility.Decide(unknown,DiscFormat.BluRay,EncodingPolicy.Never).CopyVideo);
unknown.FullScanCompleted=true;unknown.MaxGop=24;unknown.ConformanceNote="bluray-verified";
var decision=Compatibility.Decide(unknown,DiscFormat.BluRay,EncodingPolicy.Automatic);
Check("Nur Ton umwandeln, Video unverändert",decision.CopyVideo&&!decision.CopyAudio);
unknown.AudioCodec="ac3";unknown.AudioChannels=2;unknown.AudioBitRate=640000;
Check("DVD übernimmt kein AC3 mit 640k",!Compatibility.Decide(unknown,DiscFormat.Dvd,EncodingPolicy.Automatic).CopyAudio);
unknown.AudioBitRate=448000;
Check("DVD übernimmt geprüftes AC3 mit 448k",Compatibility.Decide(unknown,DiscFormat.Dvd,EncodingPolicy.Automatic).CopyAudio);
unknown.AudioStreams.Add(new AudioStreamInfo{Index=1,Codec="ac3",Channels=2,SampleRate=48000,BitRate=448000,Language="deu"});
unknown.AudioStreams.Add(new AudioStreamInfo{Index=2,Codec="aac",Channels=2,SampleRate=48000,BitRate=256000,Language="eng"});
var multi=Compatibility.Decide(unknown,DiscFormat.BluRay,EncodingPolicy.Automatic);
Check("Jede Tonspur erhält eigene Entscheidung",multi.AudioStreams.Count==2&&multi.AudioStreams[0].Copy&&!multi.AudioStreams[1].Copy);
unknown.AudioStreams[1].Enabled=false;
Check("Abgewählte Tonspur wird nicht eingeplant",Compatibility.Decide(unknown,DiscFormat.BluRay,EncodingPolicy.Automatic).AudioStreams.Count==1);
var dvdInfo=new MediaInfo{Codec="mpeg2video",Width=720,Height=576,Fps=25,PixelFormat="yuv420p",BitRate=8_000_000,DeclaredPeakBitrate=9_000_000,FullScanCompleted=true,MaxGop=15,ConformanceNote="dvd-verified"};
for(int a=0;a<8;a++)dvdInfo.AudioStreams.Add(new AudioStreamInfo{Index=a+1,Codec="ac3",Channels=6,SampleRate=48000,BitRate=448000});
Check("DVD-Multiplexbudget schützt vor acht zu großen Tonspuren",!Compatibility.Decide(dvdInfo,DiscFormat.Dvd,EncodingPolicy.Never).CopyVideo);
Check("RX3090 nutzt NVENC für Blu-ray",Compatibility.ChooseEncoder(DiscFormat.BluRay,RenderEngine.Automatic,new(true,true,true,""))=="h264_nvenc");
Check("DVD nutzt Intel MPEG-2 statt H264",Compatibility.ChooseEncoder(DiscFormat.Dvd,RenderEngine.Automatic,new(true,true,true,""))=="mpeg2_qsv");
Check("Erzwungene CPU nutzt kein NVENC",Compatibility.ChooseEncoder(DiscFormat.Uhd,RenderEngine.Cpu,new(true,true,true,""))=="libx265");
Check("Automatik fällt auf Intel statt CPU zurück",Compatibility.ChooseEncoder(DiscFormat.BluRay,RenderEngine.Automatic,new(false,false,true,"",true,true))=="h264_qsv");
var candidate=new MediaInfo{Codec="h264",Width=1920,Height=1080,Fps=24,PixelFormat="yuv420p",Profile="High",Level=41,BitRate=12_000_000};
Check("Streamcopy-Kandidat behält Vollprüfung",AnalysisPolicy.NeedsFullScan(candidate,DiscFormat.BluRay,EncodingPolicy.Automatic));
Check("Erzwungene SDR-Neukodierung benötigt keine Vollprüfung",!AnalysisPolicy.NeedsFullScan(candidate,DiscFormat.BluRay,EncodingPolicy.Always));
candidate.HasHdrMetadata=true;
Check("HDR-Metadaten werden auch vor Umwandlung geprüft",AnalysisPolicy.NeedsFullScan(candidate,DiscFormat.Dvd,EncodingPolicy.Always));
var cacheFolder=Path.Combine(Path.GetTempPath(),"FilmDisk-cache-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cacheFolder);
var sourceFile=Path.Combine(cacheFolder,"source.bin");await File.WriteAllBytesAsync(sourceFile,new byte[100000]);
var cache=new AnalysisCache(Path.Combine(cacheFolder,"cache"));candidate.FullScanCompleted=true;candidate.AudioStreams.Add(new(){Index=1,Enabled=false});
await cache.SaveAsync(sourceFile,candidate);
var cached=await cache.ReadAsync(sourceFile,true);
Check("Vollanalyse ist formatunabhängig gespeichert",cached?.FullScanCompleted==true&&cached.Codec=="h264");
Check("Cache übernimmt keine Projekt-Tonspurabwahlen",cached?.AudioStreams[0].Enabled==true);
cached!.Codec="changed";
Check("Cache-Rückgabe ist von Projektänderungen unabhängig",(await cache.ReadAsync(sourceFile,false))?.Codec=="h264");
await File.AppendAllTextAsync(sourceFile,"changed");
Check("Veränderte Datei verwirft Analyse",await cache.ReadAsync(sourceFile,false)==null);
bool invalidIso=false;try{await new ExistingDiscService().InspectAsync(sourceFile);}catch(InvalidDataException){invalidIso=true;}
Check("Brennmodul weist ungeeignete Dateien vor Laufwerkszugriff ab",invalidIso);
foreach(var item in Directory.EnumerateFiles(cacheFolder,"*",SearchOption.AllDirectories))File.Delete(item);
foreach(var dir in Directory.EnumerateDirectories(cacheFolder))Directory.Delete(dir);Directory.Delete(cacheFolder);
if(args.Length==3&&args[0]=="--archive")
{
    var archive=new ExistingDiscService();var source=await archive.InspectAsync(args[1]);
    Check("Bestehender Disc-Ordner wird erkannt",source.Kind.EndsWith("-Ordner"));
    await archive.CreateIsoAsync(args[1],args[2],new Progress<JobProgress>(s=>Console.WriteLine($"{s.Percent:0.0}% {s.Message}")));
    Check("Archiv erzeugt ISO ohne Encoder",(await archive.InspectAsync(args[2])).Kind=="ISO");
    var devices=await new NativeBurnerService().GetBurnersAsync();
    Check("Brenner werden ohne Nero mit Windows abgefragt",devices.Count>0);
    Check("Export verwendet dieselben nativen Brenner",(await new SuiteService().GetRecordersAsync()).SequenceEqual(devices.Select(x=>x.DisplayName)));
}
if(args.Length==2&&args[0]=="--import-analysis")
{
    var jobTime=File.GetLastWriteTimeUtc(args[1]);
    using var job=System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(args[1]));
    var previous=System.Text.Json.JsonSerializer.Deserialize<DiscProject>(job.RootElement.GetProperty("project").GetRawText(),ProjectStore.Options)!;
    foreach(var media in previous.Media)
    {
        if(media.Info?.FullScanCompleted!=true||!File.Exists(media.Path)||File.GetLastWriteTimeUtc(media.Path)>jobTime)continue;
        var fingerprint=await AnalysisCache.FingerprintAsync(media.Path);
        await new AnalysisCache().SaveAsync(media.Path,media.Info,fingerprint);
        Check("Vorhandene Vollanalyse sicher übernommen: "+media.Name,(await new AnalysisCache().ReadAsync(media.Path,true))?.FullScanCompleted==true);
    }
}
if(args.Length==1&&args[0]=="--cancel")
{
    int childId=0;using var cancel=new CancellationTokenSource(2000);bool cancelled=false;
    try { await ProcessRunner.RunAsync("powershell.exe",["-NoProfile","-Command","$childProcess = Start-Process powershell.exe -ArgumentList '-NoProfile -Command Start-Sleep -Seconds 30' -PassThru -WindowStyle Hidden; Write-Output $childProcess.Id; Start-Sleep -Seconds 30"],cancel.Token,line=>{if(int.TryParse(line,out var id))childId=id;}); }
    catch(OperationCanceledException){cancelled=true;}
    bool childGone=false;try{childGone=System.Diagnostics.Process.GetProcessById(childId).HasExited;}catch(ArgumentException){childGone=true;}
    Check("Abbruch beendet auch gestarteten Kindprozess",cancelled&&childId>0&&childGone);
}
if(args.Length>=2&&args[0]=="--probe")
{
    var info=await new SuiteService().ProbeAsync(args[1],true);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(info,ProjectStore.Options));
    var targetFormat=args.Length>2?Enum.Parse<DiscFormat>(args[2]):DiscFormat.BluRay;
    var bdDecision=Compatibility.Decide(info,targetFormat,EncodingPolicy.Never);
    Check("Echte Videodatei nach Bitstreamprüfung ohne Neukodierung",bdDecision.CopyVideo);
}
Environment.ExitCode = failures.Count == 0 ? 0 : 1;
if (args is ["--analysis-regression", var analysisSource])
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
    try { var info = await new MediaProbe(new ToolPaths()).ProbeAsync(analysisSource, true, timeout.Token); Check("Echte vollständige Analyse endet mit Fortschritt ohne Überlauf oder blockierten Ausgabekanal", info.FullScanCompleted); }
    catch (Exception ex) { Console.WriteLine(ex.GetType().Name + ": " + ex.Message); Check("Echte vollständige Analyse endet mit Fortschritt ohne Überlauf oder blockierten Ausgabekanal", false); }
    using var callbackTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
    var clock = System.Diagnostics.Stopwatch.StartNew(); bool callbackFailed = false; var callbackChildId = 0;
    try { await ProcessRunner.RunAsync("dotnet", [typeof(DiscProject).Assembly.Location.Replace("Brennsuite.Core.dll", "Brennsuite.Tests.dll"), "--callback-child"], callbackTimeout.Token, value => { int.TryParse(value, out callbackChildId); throw new InvalidOperationException("callback-test-error"); }, captureOutput: false); }
    catch (InvalidOperationException ex) when (ex.Message == "callback-test-error") { callbackFailed = true; }
    Check("Fehler im Ausgabeparser beendet nur seinen Kindprozess sofort statt bis Timeout zu hängen", callbackFailed && clock.Elapsed < TimeSpan.FromSeconds(2));
    await Task.Delay(50); var callbackChildGone = false;
    try { callbackChildGone = System.Diagnostics.Process.GetProcessById(callbackChildId).HasExited; } catch (ArgumentException) { callbackChildGone = true; }
    Check("Abgebrochener Ausgabeparser hinterlässt keinen verwaisten Analyseprozess", callbackChildId > 0 && callbackChildGone);
    Environment.ExitCode = failures.Count == 0 ? 0 : 1;
}
