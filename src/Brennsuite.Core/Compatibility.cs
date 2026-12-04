namespace Brennsuite.Core;

public sealed record StreamDecision(bool CopyVideo, bool CopyAudio, string VideoReason, string AudioReason)
{
    public bool NeedsEncoding => !CopyVideo || !CopyAudio;
    public List<AudioDecision> AudioStreams { get; init; } = [];
}
public sealed record AudioDecision(int Index,bool Copy,string Reason);

public static class Compatibility
{
    public static StreamDecision Decide(MediaInfo i, DiscFormat format, EncodingPolicy policy, bool pal = true)
    {
        if (policy == EncodingPolicy.Always) return new(false, !i.HasAudio, "Neukodierung gewählt", i.HasAudio ? "Neukodierung gewählt" : "Keine Tonspur");
        bool rate(double f) => Math.Abs(i.Fps - f) < .02;
        var safeVideo = false;
        var reason = "Video entspricht nicht dem gewählten Disc-Profil.";
        var mismatch=AnalysisPolicy.VideoMismatch(i,format,pal);
        if(mismatch!=null)reason=mismatch;
        else if (!i.FullScanCompleted || i.MaxGop == null || i.BitRate <= 0) reason = "Vollständiger GOP-/Bitstream-Nachweis fehlt; sichere Übernahme nicht belegt.";
        else if (i.HasDynamicHdr) reason = "Dynamische HDR-Metadaten: unveränderte Disc-Übernahme noch nicht nachgewiesen.";
        else
        {
            safeVideo = format switch
            {
                DiscFormat.Dvd => i.Codec == "mpeg2video" && i.Width == 720 && i.Height == (pal ? 576 : 480) && rate(pal ? 25 : 30000d / 1001) && i.PixelFormat == "yuv420p" && i.MaxGop <= (pal ? 15 : 18) && i.BitRate <= 9_000_000 && i.ConformanceNote == "dvd-verified",
                DiscFormat.BluRay => i.Codec == "h264" && i.Width == 1920 && i.Height == 1080 && (rate(24) || rate(24000d / 1001) || (rate(25) || rate(30000d/1001)) && i.FieldOrder is "tt" or "bb" or "tb" or "bt") && i.Profile is "High" or "Main" && i.Level <= 41 && i.PixelFormat == "yuv420p" && i.MaxGop <= Math.Ceiling(i.Fps) && i.BitRate <= 38_000_000 && i.ConformanceNote == "bluray-verified",
                DiscFormat.Uhd => i.Codec == "hevc" && i.Width == 3840 && i.Height == 2160 && (rate(24) || rate(24000d / 1001) || rate(25) || rate(30) || rate(30000d / 1001) || rate(50) || rate(60) || rate(60000d / 1001)) && i.Profile == "Main 10" && i.Level <= 153 && i.PixelFormat == "yuv420p10le" && i.MaxGop <= Math.Ceiling(i.Fps) && i.BitRate <= 90_000_000 && i.ConformanceNote == "uhd-verified",
                _ => false
            };
            if (safeVideo) reason = "Video ohne Neukodierung übernehmen (Disc-Prüfung bestanden).";
        }
        var tracks = i.AudioStreams.Count > 0 ? i.AudioStreams.Where(x=>x.Enabled).ToList() : i.HasAudio ? [new AudioStreamInfo { Index = 1, Codec = i.AudioCodec, SampleRate = i.AudioSampleRate, Channels = i.AudioChannels, BitRate = i.AudioBitRate }] : new List<AudioStreamInfo>();
        var audioDecisions = tracks.Select(a=>
        {
            var copy = a.SampleRate == 48000 && a.Channels is >0 and <=8 && (a.Codec == "ac3" && a.BitRate > 0 && a.BitRate <= (format==DiscFormat.Dvd ? 448_000 : 640_000) || format!=DiscFormat.Dvd && a.Codec is "pcm_s16le" or "pcm_s24le" && a.BitRate>0 && a.BitRate<=9_216_000);
            return new AudioDecision(a.Index,copy,copy?$"Tonspur {a.Index} ({a.Language}): unverändert übernehmen.":$"Tonspur {a.Index} ({a.Codec}): nach AC-3 umwandeln; Disc-Kompatibilität nicht belegt.");
        }).ToList();
        var audio = audioDecisions.All(x=>x.Copy);
        if(format==DiscFormat.Dvd&&safeVideo)
        {
            var audioPeak=tracks.Count==0?192000:tracks.Sum(a=>audioDecisions.First(d=>d.Index==a.Index).Copy?a.BitRate:a.Channels>2?448000L:256000L);
            if(i.DeclaredPeakBitrate+audioPeak>9_500_000){safeVideo=false;reason="Video und ausgewählte Tonspuren überschreiten zusammen das sichere DVD-Multiplexbudget; Video-Bitrate muss reduziert werden.";}
        }
        return new(safeVideo,audio,reason,tracks.Count==0?"Keine ausgewählte Tonspur; neue Stille für Disc-Wiedergabe.":string.Join(" ",audioDecisions.Select(x=>x.Reason))) { AudioStreams = audioDecisions };
    }

    public static string ChooseEncoder(DiscFormat format, RenderEngine engine, HardwareCapabilities caps)
    {
        if (format == DiscFormat.Dvd) return engine != RenderEngine.Cpu && caps.IntelMpeg2 ? "mpeg2_qsv" : "mpeg2video";
        if ((engine == RenderEngine.Automatic || engine == RenderEngine.Nvidia) && (format == DiscFormat.Uhd ? caps.NvidiaHevc : caps.NvidiaH264)) return format == DiscFormat.Uhd ? "hevc_nvenc" : "h264_nvenc";
        if ((engine == RenderEngine.Intel || engine == RenderEngine.Automatic) && (format==DiscFormat.Uhd?caps.IntelHevc:caps.IntelH264)) return format==DiscFormat.Uhd?"hevc_qsv":"h264_qsv";
        return format == DiscFormat.Uhd ? "libx265" : "libx264";
    }
}
