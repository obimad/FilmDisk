using Brennsuite.Core;

internal static class DvdSafetyChecks
{
    public static void Run(Action<string,bool> check)
    {
        var project=DiscProject.CreateDefault();project.CapacityGb=8.5;var output=new OutputRequest{Kind=OutputKind.Iso};
        check("DVD-DL wird vor langer Kodierung als ISO/Brennen gesperrt",DvdSafetyPolicy.ValidateOutput(project,output).Count==1);
        output.Kind=OutputKind.Folder;check("DVD-DL-Disc-Ordner bleibt für externes Mastering möglich",DvdSafetyPolicy.ValidateOutput(project,output).Count==0);
        output.Kind=OutputKind.Burn;check("Direktes DVD-DL-Brennen wird ebenfalls gesperrt",DvdSafetyPolicy.ValidateOutput(project,output).Count==1);
        project.Format=DiscFormat.BluRay;check("Blu-ray ist von der DVD-DL-Sperre nicht betroffen",DvdSafetyPolicy.ValidateOutput(project,output).Count==0);
        project.Format=DiscFormat.Dvd;project.CapacityGb=4.7;check("DVD 4,7 GB bleibt verfügbar",DvdSafetyPolicy.ValidateOutput(project,output).Count==0);
    }
}
