using System.Diagnostics;
using System.Text;

namespace Brennsuite.Core;

public static class ProcessRunner
{
    public static async Task<string> RunAsync(string executable, IEnumerable<string> args, CancellationToken ct = default, Action<string>? line = null, string? workingDirectory = null, IReadOnlyDictionary<string,string>? environment = null,bool captureOutput = true)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        if(Path.GetFileName(executable).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(executable).Equals("ffprobe.exe",StringComparison.OrdinalIgnoreCase)){start.ArgumentList.Add("-protocol_whitelist");start.ArgumentList.Add("file,pipe,data");}
        foreach (var arg in args) start.ArgumentList.Add(arg);
        if (workingDirectory != null) start.WorkingDirectory = workingDirectory;
        if (environment != null) foreach (var kv in environment) start.Environment[kv.Key] = kv.Value;
        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new IOException($"{executable} konnte nicht gestartet werden.");
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var registration = reading.Token.Register(() => { try { process.Kill(true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } });
        var output = new StringBuilder(); var errors = new StringBuilder();
        async Task Read(StreamReader reader, StringBuilder buffer, bool capture)
        {
            try
            {
                while (await reader.ReadLineAsync(reading.Token).ConfigureAwait(false) is { } value)
                {
                    if (capture) buffer.AppendLine(value);
                    else { buffer.AppendLine(value); if (buffer.Length > 32_000) buffer.Remove(0, buffer.Length - 24_000); }
                    line?.Invoke(value);
                }
            }
            catch { reading.Cancel(); throw; }
        }
        await Task.WhenAll(Read(process.StandardOutput, output, captureOutput), Read(process.StandardError, errors, false), process.WaitForExitAsync(reading.Token)).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (process.ExitCode != 0) throw new IOException($"{System.IO.Path.GetFileName(executable)} (Exit {process.ExitCode}):\n{errors}\n{output.ToString()[..Math.Min(output.Length, 2000)]}");
        return output.ToString();
    }
}
