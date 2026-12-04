namespace Brennsuite.Core;

public sealed class ToolPaths
{
    public string Root { get; }
    public string Ffmpeg { get; }
    public string Ffprobe { get; }
    public string Node { get; }
    public ToolPaths()
    {
        Root = FindRoot();
        Ffmpeg = Find("ffmpeg.exe", Path.Combine(Root, "tools/bin/ffmpeg/ffmpeg.exe"));
        Ffprobe = Find("ffprobe.exe", Path.Combine(Root, "tools/bin/ffmpeg/ffprobe.exe"));
        Node = Find("node.exe", Path.Combine(Root, "tools/bin/node.exe"));
    }
    public static string FindRoot()
    {
        var env = Environment.GetEnvironmentVariable("BRENNSUITE_HOME");
        if (env != null && File.Exists(Path.Combine(env, "backend/bridge.cjs"))) return env;
        foreach (var origin in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (var dir = new DirectoryInfo(origin); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "backend"))) return dir.FullName;
        throw new DirectoryNotFoundException("Brennsuite-Arbeitsordner mit backend-Verzeichnis fehlt. Bitte über Start-Brennsuite.cmd starten.");
    }
    public static string Find(string name, params string[] preferred)
    {
        foreach (var file in preferred) if (File.Exists(file)) return Path.GetFullPath(file);
        foreach (var part in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try { var file = Path.Combine(part.Trim('"'), name); if (File.Exists(file)) return file; } catch (ArgumentException) { }
        }
        return name;
    }
}
