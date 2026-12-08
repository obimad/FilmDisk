using System.Globalization;
using System.Text.Json;

namespace Brennsuite.Core;

public sealed record DvdVerificationRange(long First,long End);

/// <summary>Comes only from a successfully checked DVD-DL image, not from UI values.</summary>
public sealed record DvdBurnPlan(long ImageBytes, long L0Sectors, string Sha256)
{
    public string[] Arguments(long actualBytes)
    {
        var sectors = ImageBytes / 2048;
        if (actualBytes != ImageBytes || ImageBytes <= DvdSafetyPolicy.SingleLayerLimit || ImageBytes % 2048 != 0
            || sectors % 16 != 0 || sectors > 4_173_824 || L0Sectors <= 0 || L0Sectors >= sectors
            || L0Sectors % 16 != 0 || L0Sectors > 2_086_912 || L0Sectors < sectors - L0Sectors
            || Sha256.Length != 64 || !Sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("DVD-DL: Kein gültiger, an das ISO gebundener Brennplan. Kein Brennstart.");
        return ["--dvd-l0-sectors", L0Sectors.ToString(CultureInfo.InvariantCulture), "--expected-sha256", Sha256.ToLowerInvariant()];
    }

    public IReadOnlyList<DvdVerificationRange> VerificationRanges(BurnVerificationMode verification)
    {
        _=Arguments(ImageBytes);_=BurnVerification.Arguments(verification);
        var sectors=ImageBytes/2048;
        if(verification==BurnVerificationMode.None)return [];
        if(verification==BurnVerificationMode.Full)return [new(0,sectors)];
        var ranges=new List<DvdVerificationRange>{new(Math.Max(0,L0Sectors-512),Math.Min(sectors,L0Sectors+512)),new(0,256),new(sectors-256,sectors)};
        for(var n=1;n<9;n++){var first=(sectors*n/9/16)*16;ranges.Add(new(first,Math.Min(sectors,first+16)));}
        var merged=new List<DvdVerificationRange>();
        foreach(var range in ranges.OrderBy(r=>r.First))
        {
            if(merged.Count>0&&range.First<=merged[^1].End)merged[^1]=merged[^1] with{End=Math.Max(merged[^1].End,range.End)};
            else merged.Add(range);
        }
        return merged;
    }
    public long ExpectedComparedSectors(BurnVerificationMode verification)=>VerificationRanges(verification).Sum(r=>r.End-r.First);
    public string Completion(BurnVerificationMode verification)=>$"DVD+R DL abgeschlossen · Schichtgrenze {L0Sectors:N0} Sektoren bestätigt. "+(verification switch
    {
        BurnVerificationMode.None=>"Ohne Datenprüfung; Filmdaten wurden nicht zurückgelesen.",
        BurnVerificationMode.Quick=>"Schnellprüfung erfolgreich (Stichprobe, kein vollständiger Datenvergleich).",
        BurnVerificationMode.Full=>"Vollständiger Datenvergleich erfolgreich.",
        _=>throw new ArgumentOutOfRangeException(nameof(verification))
    });
    public bool Confirms(JsonElement receipt,BurnVerificationMode verification)
    {
        return receipt.TryGetProperty("layerBreakVerified", out var confirmed) && confirmed.ValueKind == JsonValueKind.True
            && receipt.TryGetProperty("l0Sectors", out var layer) && layer.ValueKind==JsonValueKind.Number && layer.TryGetInt64(out var sectors) && sectors == L0Sectors
            && receipt.TryGetProperty("comparedSectors", out var compared) && compared.ValueKind==JsonValueKind.Number && compared.TryGetInt64(out var count)
            && count == ExpectedComparedSectors(verification)
            && receipt.TryGetProperty("nwaVerified",out var nwa)&&nwa.ValueKind==JsonValueKind.True
            && receipt.TryGetProperty("speedVerified",out var speed)&&speed.ValueKind==JsonValueKind.True
            && receipt.TryGetProperty("discClosedVerified",out var closed)&&closed.ValueKind==JsonValueKind.True
            && receipt.TryGetProperty("verificationLevel",out var level)&&level.ValueKind==JsonValueKind.Number&&level.TryGetInt32(out var value)&&value==(int)verification;
    }
}
