using System.Globalization;
using System.Text.Json;

namespace Brennsuite.Core;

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

    public bool Confirms(JsonElement receipt, BurnVerificationMode verification)
    {
        return receipt.TryGetProperty("layerBreakVerified", out var confirmed) && confirmed.ValueKind == JsonValueKind.True
            && receipt.TryGetProperty("l0Sectors", out var layer) && layer.ValueKind==JsonValueKind.Number && layer.TryGetInt64(out var sectors) && sectors == L0Sectors
            && receipt.TryGetProperty("comparedSectors", out var compared) && compared.ValueKind==JsonValueKind.Number && compared.TryGetInt64(out var count)
            && count == ImageBytes / 2048
            && receipt.TryGetProperty("nwaVerified",out var nwa)&&nwa.ValueKind==JsonValueKind.True
            && receipt.TryGetProperty("speedVerified",out var speed)&&speed.ValueKind==JsonValueKind.True
            && receipt.TryGetProperty("verificationLevel",out var level)&&level.ValueKind==JsonValueKind.Number&&level.TryGetInt32(out var value)&&value==2;
    }
}
