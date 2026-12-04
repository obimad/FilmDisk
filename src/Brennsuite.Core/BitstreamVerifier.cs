using System.Text.RegularExpressions;

namespace Brennsuite.Core;

/// <summary>Conservative full-stream check: closed random access points and declared HRD bounds.
/// This deliberately accepts fewer streams than generic MP4 playback does.</summary>
public static partial class BitstreamVerifier
{
    [GeneratedRegex(@"\s(?<field>[a-zA-Z0-9_]+(?:\[\d+\])?)\s+[01.]+\s*=\s*(?<value>-?\d+)\s*$")]
    private static partial Regex HeaderField();
    public static async Task VerifyAsync(ToolPaths tools,string path,MediaInfo info,int keyframeCount,CancellationToken ct,IProgress<ScanProgress>? progress=null)
    {
        if(info.Codec=="mpeg2video") { await VerifyMpeg2Async(tools,path,info,ct,progress);return; }
        if(info.Codec is not ("h264" or "hevc")) return;
        int nal=0,randomFrames=0,refs=0,rateScale=0,sizeScale=0;
        long peak=0,cpb=0;bool hrd=false;
        var hevc=info.Codec=="hevc";
        var filter=hevc?"filter_units=pass_types=19|20|21|32|33|34,trace_headers":"filter_units=pass_types=5|7|8,trace_headers";
        await ProcessRunner.RunAsync(tools.Ffmpeg,["-progress","pipe:1","-stats_period","0.5","-nostats","-hide_banner","-nostdin","-loglevel","info","-i",path,"-map","0:v:0","-an","-sn","-dn","-c:v","copy","-bsf:v",filter,"-f","null","NUL"],ct,line=>
        {
            ReportPosition(line,info,progress);
            var m=HeaderField().Match(line); if(!m.Success||!long.TryParse(m.Groups["value"].Value,out var n))return;
            var field=m.Groups["field"].Value;
            if(field=="nal_unit_type")nal=(int)n;
            if(!hevc&&nal==5&&field=="first_mb_in_slice"&&n==0 || hevc&&nal is 19 or 20 or 21&&field=="first_slice_segment_in_pic_flag"&&n==1)randomFrames++;
            if(field is "max_num_ref_frames" or "sps_max_dec_pic_buffering_minus1[0]")refs=Math.Max(refs,(int)n+(hevc?1:0));
            if(field=="nal_hrd_parameters_present_flag"&&n==1)hrd=true;
            if(field=="bit_rate_scale")rateScale=(int)n;
            if(field=="cpb_size_scale")sizeScale=(int)n;
            if(field.StartsWith("bit_rate_value_minus1[",StringComparison.Ordinal))peak=Math.Max(peak,(long)((n+1)*Math.Pow(2,6+rateScale)));
            if(field.StartsWith("cpb_size_value_minus1[",StringComparison.Ordinal))cpb=Math.Max(cpb,(long)((n+1)*Math.Pow(2,4+sizeScale)));
        },captureOutput:false);
        info.DeclaredPeakBitrate=peak;
        if(keyframeCount>0&&randomFrames==keyframeCount&&hrd&&peak>0&&cpb>0&&refs>0&&refs<= (hevc?6:4))
        {
            if(!hevc&&peak<=40_000_000&&cpb<=30_000_000)info.ConformanceNote="bluray-verified";
            if(hevc&&peak<=100_000_000&&cpb<=100_000_000)info.ConformanceNote="uhd-verified";
        }
        else info.ConformanceNote=$"Bitstream-Nachweis unvollständig (Random Access {randomFrames}/{keyframeCount}, HRD {hrd}, Referenzen {refs}).";
    }
    private static async Task VerifyMpeg2Async(ToolPaths tools,string path,MediaInfo info,CancellationToken ct,IProgress<ScanProgress>? progress)
    {
        bool seen=false,valid=true;long peak=0;
        await ProcessRunner.RunAsync(tools.Ffmpeg,["-progress","pipe:1","-stats_period","0.5","-nostats","-hide_banner","-nostdin","-loglevel","info","-i",path,"-map","0:v:0","-an","-sn","-dn","-c:v","copy","-bsf:v","trace_headers","-f","null","NUL"],ct,line=>
        {
            ReportPosition(line,info,progress);
            var m=HeaderField().Match(line);if(!m.Success||!long.TryParse(m.Groups["value"].Value,out var n))return;
            switch(m.Groups["field"].Value)
            {
                case "profile_and_level_indication":seen=true;valid&=n==0x48;break;
                case "bit_rate_value":peak=Math.Max(peak,n*400);valid&=n>0&&n<=22500;break;
                case "bit_rate_extension":valid&=n==0;break;
                case "vbv_buffer_size_value":valid&=n>0&&n<=112;break;
                case "vbv_buffer_size_extension":valid&=n==0;break;
                case "aspect_ratio_information":valid&=n==3;break;
                case "closed_gop":valid&=n==1;break;
            }
        },captureOutput:false);
        info.DeclaredPeakBitrate=peak;
        if(seen&&valid&&peak>0&&info.DisplayAspectRatio=="16:9")info.ConformanceNote="dvd-verified";
    }
    private static void ReportPosition(string line,MediaInfo info,IProgress<ScanProgress>? progress)
    {
        if(line.StartsWith("out_time_us=",StringComparison.Ordinal)&&long.TryParse(line[12..],out var microseconds))
        {var seconds=Math.Max(0,microseconds/1e6);progress?.Report(new(.85+.149*Math.Clamp(seconds/Math.Max(1,info.DurationSeconds),0,1),"Bitstream-/GOP-Prüfung",seconds,info.DurationSeconds));}
    }
}
