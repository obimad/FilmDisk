using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brennsuite.Core;

public static class ProjectStore
{
    public static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static async Task SaveAsync(DiscProject project, string path)
    {
        path = System.IO.Path.GetFullPath(path);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(project, Options)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static async Task<DiscProject> LoadAsync(string path)
    {
        var p = JsonSerializer.Deserialize<DiscProject>(await File.ReadAllTextAsync(path), Options) ?? throw new InvalidDataException("Die Projektdatei ist leer.");
        if (p.Version != 1) throw new InvalidDataException($"Projektversion {p.Version} wird nicht unterstützt.");
        return p;
    }
}
