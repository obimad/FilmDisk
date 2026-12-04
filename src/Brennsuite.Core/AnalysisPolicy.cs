namespace Brennsuite.Core;

public static class AnalysisPolicy
{
    public static bool NeedsFullScan(MediaInfo info, DiscFormat format, EncodingPolicy policy, bool pal = true)
    {
        if (info.FullScanCompleted || info.HasDynamicHdr) return false;
        // HDR conversion must still inspect frame metadata so dynamic metadata cannot be silently lost.
        if (info.HasHdrMetadata) return true;
        return policy != EncodingPolicy.Always && VideoMismatch(info, format, pal) == null;
    }

    public static string? VideoMismatch(MediaInfo i, DiscFormat format, bool pal = true)
    {
        bool rate(double value) => Math.Abs(i.Fps-value)<.02;
        if (i.HasDynamicHdr) return "Dolby Vision/HDR10+ ist noch nicht sicher unterstützt.";
        if (i.BitRate <= 0) return "Die Videobitrate ist nicht ausreichend nachgewiesen.";
        switch(format)
        {
            case DiscFormat.Dvd:
                if(i.Codec!="mpeg2video")return $"DVD benötigt MPEG-2; Quelle ist {i.Codec}.";
                if(i.Width!=720 || i.Height!=(pal?576:480))return $"DVD benötigt 720 × {(pal?576:480)}; Quelle ist {i.Width} × {i.Height}.";
                if(!rate(pal?25:30000d/1001))return "Die Bildrate passt nicht zur gewählten DVD-Norm.";
                if(i.PixelFormat!="yuv420p" || i.BitRate>9_000_000)return "Pixelformat oder Bitrate passt nicht zum DVD-Profil.";
                return null;
            case DiscFormat.BluRay:
                if(i.Codec!="h264" || i.Width!=1920 || i.Height!=1080)return "Das Video passt nicht zum AVC-Full-HD-Blu-ray-Profil.";
                if(!(rate(24)||rate(24000d/1001)||(rate(25)||rate(30000d/1001))&&i.FieldOrder is "tt" or "bb" or "tb" or "bt"))return "Die Bildrate/Zeilenstruktur passt nicht zum Blu-ray-Profil.";
                if(i.Profile is not ("High" or "Main")||i.Level is <=0 or >41||i.PixelFormat!="yuv420p"||i.BitRate>38_000_000)return "AVC-Profil, Level, Pixelformat oder Bitrate erfordert eine Umwandlung.";
                return null;
            case DiscFormat.Uhd:
                if(i.Codec!="hevc"||i.Width!=3840||i.Height!=2160)return "UHD benötigt HEVC mit 3840 × 2160.";
                if(!(rate(24)||rate(24000d/1001)||rate(25)||rate(30)||rate(30000d/1001)||rate(50)||rate(60)||rate(60000d/1001)))return "Die Bildrate passt nicht zum UHD-Profil.";
                if(i.Profile!="Main 10"||i.Level is <=0 or >153||i.PixelFormat!="yuv420p10le"||i.BitRate>90_000_000)return "HEVC-Profil, Level, Farbtiefe oder Bitrate erfordert eine Umwandlung.";
                return null;
            default:return "Unbekanntes Disc-Format.";
        }
    }
}
