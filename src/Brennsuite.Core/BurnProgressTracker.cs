using System.Text.Json;

namespace Brennsuite.Core;

/// <summary>IMAPI's LastWrittenLba remains at the end during verification; it is not a read counter.</summary>
public sealed class BurnProgressTracker(long imageBytes, Func<DateTimeOffset>? clock = null, BurnVerificationMode verification = BurnVerificationMode.Quick)
{
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.UtcNow);
    private DateTimeOffset? _verificationStarted;
    private double _last;

    public JobProgress Read(JsonElement data)
    {
        var phase = data.GetProperty("phase").GetString(); var fraction = data.GetProperty("fraction").GetDouble();
        if (!double.IsFinite(fraction)) fraction = 0;
        fraction = Math.Clamp(fraction, 0, 1);
        var percent = phase switch { "writing" => 2 + fraction * 90, "finalizing" => 93, "verifying" => 96, "completed" => 99, _ => 1 };
        _last = Math.Max(_last, percent);
        var label = phase switch { "preparing" => "ISO und Brenner prüfen", "validating" => "Rohling prüfen", "formatting" => "Rohling vorbereiten", "initializing" => "Brenner vorbereiten", "calibrating" => "Laser kalibrieren", "writing" => "Disc schreiben", "finalizing" => "Disc abschließen", "verifying" => "Gebrannte Daten überprüfen", "completed" => "Brennvorgang abgeschlossen", _ => "Windows-Brennmodul arbeitet" };
        var detail = "";
        if (phase == "verifying")
        {
            _verificationStarted ??= _clock();
            var elapsed = TimeSpan.FromSeconds(Math.Max(0, (_clock() - _verificationStarted.Value).TotalSeconds));
            var kind = verification == BurnVerificationMode.Full ? "vollständige Leseprüfung" : "Schnellprüfung (Stichprobe)";
            detail = $" · {kind} seit {elapsed:hh\\:mm\\:ss} · Windows meldet keinen Lesefortschritt";
        }
        else if (phase == "writing" && data.TryGetProperty("bytesDone", out var bytes)) detail = $" · {bytes.GetInt64() / 1e9:0.00} / {imageBytes / 1e9:0.00} GB";
        return new(_last, label + detail) { Indeterminate = phase == "verifying", StagePercent = phase == "writing" ? fraction * 100 : null };
    }
}
