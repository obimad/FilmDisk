using System.Text.Json;

namespace Brennsuite.Core;

public sealed class UserSettings
{
    public BurnVerificationMode BurnVerification {get;set;}=BurnVerificationMode.Quick;
    public string SurfaceTheme {get;set;}="NightBlue";
    public string DefaultOutputFolder {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Brennsuite","Exporte");
    public string DefaultWorkFolder {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Brennsuite","Disc-Dateien");
}
public static class UserSettingsStore
{
    private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Brennsuite","settings.json");
    public static UserSettings Load(){try{return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(FilePath),ProjectStore.Options)??new();}catch(Exception ex) when(ex is IOException or JsonException){return new();}}
    public static void Save(UserSettings settings){Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);var temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,JsonSerializer.Serialize(settings,ProjectStore.Options));File.Move(temp,FilePath,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
