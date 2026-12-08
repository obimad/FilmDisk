using System.Text.Json;
using Brennsuite.Core;

internal static class DvdVerificationAgreementChecks
{
    public static async Task Run(string helper,Action<string,bool> check)
    {
        foreach(var (sectors,l0) in new[]{(3169776L,1635648L),(2880000L,1600000L),(2400000L,1200000L),(2400000L,2086912L)})
        foreach(var mode in Enum.GetValues<BurnVerificationMode>())
        {
            var plan=new DvdBurnPlan(sectors*2048,l0,new string('a',64));
            var text=await ProcessRunner.RunAsync(helper,["dvd-dl-verification-plan",sectors.ToString(System.Globalization.CultureInfo.InvariantCulture),l0.ToString(System.Globalization.CultureInfo.InvariantCulture),..BurnVerification.Arguments(mode)]);
            using var doc=JsonDocument.Parse(text);var e=doc.RootElement;
            var actual=e.GetProperty("ranges").EnumerateArray().Select(r=>new DvdVerificationRange(r.GetProperty("first").GetInt64(),r.GetProperty("end").GetInt64()));
            check($"Native/Core identische Bereiche und Umfang: {sectors}/{l0}/{mode}",e.GetProperty("noDeviceAccess").GetBoolean()&&e.GetProperty("level").GetInt32()==(int)mode&&e.GetProperty("comparedSectors").GetInt64()==plan.ExpectedComparedSectors(mode)&&actual.SequenceEqual(plan.VerificationRanges(mode)));
        }
    }
}
