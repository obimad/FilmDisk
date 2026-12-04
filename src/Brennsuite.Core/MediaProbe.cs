using System.Globalization;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed class MediaProbe(ToolPaths tools)
{
    static string S(JsonElement el, string key) => el.TryGetProperty(key, out var p) ? p.ToString() : "";
    static int I(JsonElement el, string key) => int.TryParse(S(el,key),out var n) ? n : 0;
    static double D(JsonElement el, string key) => double.TryParse(S(el,key),NumberStyles.Float,CultureInfo.InvariantCulture,out var n) ? n : 0;
    static double Rate(string s) { var a = s.Split('/'); return a.Length == 2 && double.TryParse(a[0],CultureInfo.InvariantCulture,out var n) && double.TryParse(a[1],CultureInfo.InvariantCulture,out var d) && d > 0 ? n/d : double.TryParse(s,CultureInfo.InvariantCulture,out n) ? n : 0; }
    public async Task<MediaInfo> ProbeAsync(string path, bool deep, CancellationToken ct,IProgress<ScanProgress>? progress=null)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Mediendatei fehlt.",path);
        using var doc = JsonDocument.Parse(await ProcessRunner.RunAsync(tools.Ffprobe,["-v","error","-show_streams","-show_format","-of","json",path],ct));
        var streams = doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        var v = streams.FirstOrDefault(x => S(x,"codec_type") == "video");
        if (v.ValueKind == JsonValueKind.Undefined) throw new InvalidDataException("Die Datei enthält keinen Videostream.");
        var a = streams.FirstOrDefault(x => S(x,"codec_type") == "audio");
        var format = doc.RootElement.GetProperty("format");
        var i = new MediaInfo { DurationSeconds = D(format,"duration"), Width = I(v,"width"), Height = I(v,"height"), Codec = S(v,"codec_name"), Profile = S(v,"profile"), Level = I(v,"level"), Fps = Rate(S(v,"avg_frame_rate")), PixelFormat = S(v,"pix_fmt"), BitRate = (long)D(v,"bit_rate"), FieldOrder = S(v,"field_order"), ColorTransfer = S(v,"color_transfer"), ColorPrimaries = S(v,"color_primaries"), HasAudio = a.ValueKind != JsonValueKind.Undefined };
        if (i.BitRate == 0) i.BitRate = (long)D(format,"bit_rate");
        i.DisplayAspectRatio=S(v,"display_aspect_ratio");
        foreach(var audio in streams.Where(x=>S(x,"codec_type")=="audio"))
        {
            var tags=audio.TryGetProperty("tags",out var audioTags)?audioTags:default;
            var codec=S(audio,"codec_name");var sample=I(audio,"sample_rate");var channels=I(audio,"channels");var bitrate=(long)D(audio,"bit_rate");
            if(bitrate==0&&codec.StartsWith("pcm_"))bitrate=(long)sample*channels*(codec.Contains("24")?24:16);
            i.AudioStreams.Add(new AudioStreamInfo{Index=I(audio,"index"),Codec=codec,SampleRate=sample,Channels=channels,BitRate=bitrate,Language=tags.ValueKind==JsonValueKind.Object?S(tags,"language"):"und",Title=tags.ValueKind==JsonValueKind.Object?S(tags,"title"):""});
        }
        if (i.HasAudio) { i.AudioCodec = S(a,"codec_name"); i.AudioSampleRate = I(a,"sample_rate"); i.AudioChannels = I(a,"channels");i.AudioBitRate=i.AudioStreams[0].BitRate; }
        i.HasHdrMetadata = i.ColorTransfer is "smpte2084" or "arib-std-b67";
        var json = doc.RootElement.GetRawText();
        i.HasDynamicHdr = json.Contains("DOVI",StringComparison.OrdinalIgnoreCase) || json.Contains("Dolby Vision",StringComparison.OrdinalIgnoreCase) || json.Contains("HDR10+",StringComparison.OrdinalIgnoreCase);
        if (deep)
        {
            var scanClock=System.Diagnostics.Stopwatch.StartNew();var lastReport=TimeSpan.FromSeconds(-1);
            progress?.Report(new(0,"Bildprüfung",0,i.DurationSeconds));
            var pts=new List<double>();double first=double.NaN,last=0;
            await ProcessRunner.RunAsync(tools.Ffprobe,["-v","error","-select_streams","v:0","-show_frames","-show_entries","frame=key_frame,best_effort_timestamp_time,pict_type:frame_side_data=side_data_type","-of","compact",path],ct,line=>
            {
                i.HasDynamicHdr |= line.Contains("HDR10+",StringComparison.OrdinalIgnoreCase)||line.Contains("2094-40",StringComparison.OrdinalIgnoreCase)||line.Contains("Dolby Vision",StringComparison.OrdinalIgnoreCase)||line.Contains("DOVI",StringComparison.OrdinalIgnoreCase);
                if(!line.StartsWith("frame|",StringComparison.Ordinal))return;
                var fields=line.Split('|');var stamp=fields.FirstOrDefault(x=>x.StartsWith("best_effort_timestamp_time="));
                if(stamp==null||!double.TryParse(stamp.Split('=')[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var at))return;
                if(double.IsNaN(first))first=at;last=Math.Max(last,at);
                if(fields.Contains("key_frame=1"))pts.Add(at);
                if(scanClock.Elapsed-lastReport>=TimeSpan.FromMilliseconds(500))
                {
                    lastReport=scanClock.Elapsed;var position=Math.Max(0,at-first);
                    progress?.Report(new(Math.Clamp(position/Math.Max(1,i.DurationSeconds),0,.99)*.85,"Bildprüfung",position,i.DurationSeconds));
                }
            },captureOutput:false);
            pts=pts.Select(x=>Math.Max(0,x-first)).OrderBy(x=>x).ToList();
            if (pts.Count > 0 && i.Fps > 0)
            {
                var max = 0d;
                for (int k = 1; k < pts.Count; k++) max = Math.Max(max,pts[k]-pts[k-1]);
                max = Math.Max(max,last-first+1/i.Fps-pts[^1]);
                i.MaxGop = (int)Math.Ceiling(max*i.Fps-.1);
                i.FullScanCompleted = true;
                i.KeyframeSeconds = pts;
                progress?.Report(new(.85,"Bitstream-/GOP-Prüfung",i.DurationSeconds,i.DurationSeconds));
                await BitstreamVerifier.VerifyAsync(tools,path,i,pts.Count,ct,progress);
            }
            progress?.Report(new(1,"Analyse abgeschlossen",i.DurationSeconds,i.DurationSeconds));
        }
        return i;
    }
}
