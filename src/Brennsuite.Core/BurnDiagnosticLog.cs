using System.Text;

namespace Brennsuite.Core;

/// <summary>Local diagnostics must never interrupt a write because logging fails.</summary>
internal sealed class BurnDiagnosticLog : IDisposable
{
    private StreamWriter? _writer;
    public string? FilePath { get; private set; }
    public BurnDiagnosticLog()
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FilmDisk", "BurnLogs");
            Directory.CreateDirectory(folder);
            var filename = Path.Combine(folder, $"burn-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.log");
            _writer = new StreamWriter(filename, false, new UTF8Encoding(false)) { AutoFlush = true }; FilePath = filename;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
    public void Write(string line)
    {
        try { _writer?.WriteLine($"{DateTimeOffset.Now:O} {line}"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Dispose(); }
    }
    public void Dispose()
    {
        try { _writer?.Dispose(); } catch (IOException) { }
        _writer = null;
    }
}
