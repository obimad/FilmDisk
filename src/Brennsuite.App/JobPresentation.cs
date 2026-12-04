using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using Brennsuite.Core;

namespace Brennsuite.App;

public sealed class BoundedJobLog(int maximumLines = 1000, int maximumCharacters = 256 * 1024)
{
    private readonly Queue<string> _lines = new();
    private int _characters;
    public int Count => _lines.Count;
    public int Length => _characters;
    public void Clear() { _lines.Clear(); _characters = 0; }
    public void Append(string message)
    {
        foreach (var raw in message.Replace("\r", "").Split('\n'))
        {
            var line = raw[..Math.Min(raw.Length, Math.Min(4096, maximumCharacters - 1))] + "\n";
            _lines.Enqueue(line); _characters += line.Length;
            while (_lines.Count > maximumLines || _characters > maximumCharacters) _characters -= _lines.Dequeue().Length;
        }
    }
    public override string ToString() => string.Concat(_lines);
}

/// <summary>Coalesces worker reports before they can flood the dispatcher with posted callbacks.</summary>
public sealed class JobProgressInbox : IProgress<JobProgress>
{
    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _clock;
    private JobProgress? _latest;
    private readonly List<JobProgress> _entries = [];
    private string? _phase;
    private DateTimeOffset _loggedAt = DateTimeOffset.MinValue;
    private static readonly Regex Numbers = new(@"\d+(?:[.,:]\d+)*", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    public JobProgressInbox(Func<DateTimeOffset>? clock = null) => _clock = clock ?? (() => DateTimeOffset.UtcNow);
    public void Report(JobProgress value)
    {
        var now = _clock(); var phase = Numbers.Replace(value.Message.Split('·')[0], "#").Trim();
        lock (_gate)
        {
            _latest = value;
            if (phase != _phase || now - _loggedAt >= TimeSpan.FromSeconds(5) || value.Percent >= 100)
            {
                if (_entries.Count >= 32) _entries.RemoveAt(0);
                _entries.Add(value); _loggedAt = now; _phase = phase;
            }
        }
    }
    public (JobProgress? Latest, JobProgress[] Entries) Drain()
    {
        lock (_gate) { var result = (_latest, _entries.ToArray()); _latest = null; _entries.Clear(); return result; }
    }
}

public sealed class ThrottledJobProgress : IProgress<JobProgress>, IDisposable
{
    private readonly JobProgressInbox _inbox = new();
    private readonly DispatcherTimer _timer;
    private readonly Action<JobProgress?, JobProgress[]> _publish;
    public ThrottledJobProgress(Dispatcher dispatcher, Action<JobProgress?, JobProgress[]> publish)
    {
        _publish = publish; _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Flush(), dispatcher); _timer.Start();
    }
    public void Report(JobProgress value) => _inbox.Report(value);
    public void Flush() { var (latest, entries) = _inbox.Drain(); if (latest != null || entries.Length > 0) _publish(latest, entries); }
    public void Dispose() { _timer.Stop(); Flush(); }
}
