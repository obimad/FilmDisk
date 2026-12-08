using System.Windows.Controls;
using Brennsuite.Core;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private void BurnVerificationChoice(StackPanel panel, bool compact = false)
    {
        var choices = new[]
        {
            new Option("Schnellprüfung · Serie (Vorgabe)", BurnVerificationMode.Quick),
            new Option("Vollständige Datenprüfung", BurnVerificationMode.Full),
            new Option("Keine Datenprüfung", BurnVerificationMode.None)
        };
        if (compact) CompactChoice(panel, "Prüfung nach dem Brennen", choices, _output.Verification, value => SetBurnVerification((BurnVerificationMode)value));
        else Choice(panel, "Prüfung nach dem Brennen", choices, _output.Verification, value => SetBurnVerification((BurnVerificationMode)value));
        Note(panel, BurnVerification.Description(_output.Verification)+" DVD-DL: Schichtgrenze und geschlossene Disc werden bei jeder Auswahl kontrolliert.");
    }

    private void SetBurnVerification(BurnVerificationMode mode, Action<UserSettings>? persist = null)
    {
        BurnVerification.Arguments(mode);
        var previous = _userSettings.BurnVerification;
        try
        {
            _userSettings.BurnVerification = mode; (persist ?? UserSettingsStore.Save)(_userSettings);
            _output.Verification = mode;
        }
        catch (Exception ex) { _userSettings.BurnVerification = previous; _status.Text = "Prüfstufe konnte nicht gespeichert werden: " + ex.Message; }
        OutputProperties(); ArchiveProperties();
    }
}
