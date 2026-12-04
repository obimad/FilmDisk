using System.Text.Json;
using Brennsuite.Core;

internal static class BurnVerificationChecks
{
    public static void Run(Action<string, bool> check)
    {
        check("Neue Brennaufträge und alte Einstellungen ohne Prüfstufe verwenden Schnellprüfung",
            new OutputRequest().Verification == BurnVerificationMode.Quick && JsonSerializer.Deserialize<UserSettings>("{}", ProjectStore.Options)!.BurnVerification == BurnVerificationMode.Quick);
        foreach (var (mode, option) in new[] { (BurnVerificationMode.None, "none"), (BurnVerificationMode.Quick, "quick"), (BurnVerificationMode.Full, "full") })
        {
            check($"Prüfstufe {mode} gelangt ausdrücklich zum nativen Helper", BurnVerification.Arguments(mode).SequenceEqual(new[] { "--verification", option }));
            var settings = new UserSettings { BurnVerification = mode }; var restored = JsonSerializer.Deserialize<UserSettings>(JsonSerializer.Serialize(settings, ProjectStore.Options), ProjectStore.Options)!;
            check($"Prüfstufe {mode} übersteht Einstellungsserialisierung", restored.BurnVerification == mode);
        }
        check("Schnellprüfung wird im Erfolg ausdrücklich als Stichprobe bezeichnet", BurnVerification.Completion(BurnVerificationMode.Quick).Contains("Stichprobe") && !BurnVerification.Completion(BurnVerificationMode.Quick).Contains("vollständig"));
        check("Ohne Prüfung wird kein Prüferfolg behauptet", BurnVerification.Completion(BurnVerificationMode.None).Contains("ohne Datenprüfung") && !BurnVerification.Completion(BurnVerificationMode.None).Contains("überprüft"));
        check("Vollprüfung wird eindeutig benannt", BurnVerification.Completion(BurnVerificationMode.Full).Contains("vollständige"));
        var rejected = false; try { BurnVerification.Arguments((BurnVerificationMode)999); } catch (ArgumentOutOfRangeException) { rejected = true; }
        check("Ungültige Stufen werden vor Laufwerkszugriff abgewiesen", rejected);
        var invalidOutput = new OutputRequest { Kind = OutputKind.Burn, Path = "D:/FilmDisk/Test.iso", Recorder = "TEST", Verification = (BurnVerificationMode)999 };
        check("Ausgabevalidierung stoppt ungültige Prüfstufe vor Renderbeginn", ProjectValidator.ValidateOutput(invalidOutput, ["TEST"]).Any(error => error.Contains("Prüfstufe")));
        invalidOutput.Kind = OutputKind.Iso;
        check("Unbenutzte Brennprüfstufe blockiert keine ISO-Erstellung", ProjectValidator.ValidateOutput(invalidOutput, []).Count == 0);
        using var sample = JsonDocument.Parse("{\"phase\":\"verifying\",\"fraction\":1,\"bytesDone\":1234}");
        var quick = new BurnProgressTracker(1234, verification: BurnVerificationMode.Quick).Read(sample.RootElement);
        var full = new BurnProgressTracker(1234, verification: BurnVerificationMode.Full).Read(sample.RootElement);
        check("Prüfstatus unterscheidet Stichprobe und Vollprüfung ohne erfundene Prozentwerte", quick.Indeterminate && full.Indeterminate && quick.Message.Contains("Schnellprüfung") && !quick.Message.Contains("vollständige") && full.Message.Contains("vollständige"));
    }
}
