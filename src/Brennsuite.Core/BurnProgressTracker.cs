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
        bool measuredRead = phase == "verifying" && data.TryGetProperty("bytesToVerify",out var totalRead) && totalRead.TryGetInt64(out var readTotal) && readTotal>0;
        var percent = phase switch { "writing" => 2 + fraction * 90, "finalizing" => 93, "verifying" => measuredRead ? 96 + fraction * 3 : 96, "ejecting" => 99, "completed" => 99, _ => 1 };
        _last = Math.Max(_last, percent);
        var label = phase switch { "hashing" => "DVD-Master gegen Änderungen prüfen", "preparing" => "ISO und Brenner prüfen", "validating" => "Rohling prüfen", "formatting" => "Rohling vorbereiten", "initializing" => "Brenner vorbereiten", "boundary" => "DVD-Schichtgrenze setzen", "calibrating" => "Schichtgrenze setzen / Laser vorbereiten", "writing" => "Disc schreiben", "finalizing" => "Disc abschließen", "verifying" => "Gebrannte Daten überprüfen", "ejecting" => "Schublade öffnen", "completed" => "Brennvorgang abgeschlossen", _ => "Windows-Brennmodul arbeitet" };
        var detail = "";
        if(measuredRead)
        {
            label+=verification==BurnVerificationMode.Quick?" · Schnellprüfung (Stichprobe)":" · Vollprüfung";
            var readBytes=data.GetProperty("bytesRead").GetInt64();var readTotalBytes=data.GetProperty("bytesToVerify").GetInt64();
            detail=$" · {readBytes/1e6:0.0} / {readTotalBytes/1e6:0.0} MB · {fraction:P0}";
        }
        else if (phase == "verifying")
        {
            _verificationStarted ??= _clock();
            var elapsed = TimeSpan.FromSeconds(Math.Max(0, (_clock() - _verificationStarted.Value).TotalSeconds));
            var kind = verification == BurnVerificationMode.Full ? "vollständige Leseprüfung" : "Schnellprüfung (Stichprobe)";
            detail = $" · {kind} seit {elapsed:hh\\:mm\\:ss} · Windows meldet keinen Lesefortschritt";
        }
        else if (phase == "writing" && data.TryGetProperty("bytesDone", out var bytes)) detail = $" · {bytes.GetInt64() / 1e9:0.00} / {imageBytes / 1e9:0.00} GB";
        return new(_last, label + detail) { Indeterminate = phase == "verifying" && !measuredRead, StagePercent = phase is "writing" or "hashing" || measuredRead ? fraction * 100 : null };
    }
}
