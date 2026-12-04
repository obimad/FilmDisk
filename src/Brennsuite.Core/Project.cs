using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Brennsuite.Core;

public enum DiscFormat { Dvd, BluRay, Uhd }
public enum MediaRole { MainFilm, Bonus, Intro }
public enum EncodingPolicy { Automatic, Never, Always }
public enum OutputKind { Iso, Folder, Burn }
public enum ElementKind { Text, Image, Button }
public enum ButtonShape { Text, Rectangle, Rounded, Arrow, Thumbnail }
public enum ActionKind { PlayFilm, OpenMenu, Chapter, Back }
public enum RenderEngine { Automatic, Nvidia, Intel, Cpu }
public enum RenderQuality { Fast, Balanced, High }

public sealed class DiscProject
{
    public int Version { get; set; } = 1;
    public string Name { get; set; } = "Mein Filmabend";
    public DiscFormat Format { get; set; } = DiscFormat.Dvd;
    public EncodingPolicy EncodingPolicy { get; set; }
    public RenderEngine RenderEngine { get; set; }
    public RenderQuality Quality { get; set; } = RenderQuality.High;
    public bool LockIntro { get; set; } = true;
    public bool Pal { get; set; } = true;
    public double CapacityGb { get; set; } = 4.7;
    public string OutputFolder { get; set; } = "";
    public string WorkFolder { get; set; } = "";
    public ObservableCollection<MediaAsset> Media { get; set; } = [];
    public ObservableCollection<MenuPage> Menus { get; set; } = [];
    [JsonIgnore] public MediaAsset? Intro => Media.FirstOrDefault(x => x.Role == MediaRole.Intro);

    public static DiscProject CreateDefault()
    {
        var p = new DiscProject();
        var main = new MenuPage { Name = "Hauptmenü" };
        var bonus = new MenuPage { Name = "Bonusmaterial" };
        main.Elements.Add(new MenuElement { Kind = ElementKind.Text, Text = "MEIN FILMABEND", X = 140, Y = 140, Width = 1600, Height = 140, FontSize = 84, Bold = true });
        main.Elements.Add(new MenuElement { Text = "Film starten", X = 140, Y = 480, Width = 650, Height = 100 });
        main.Elements.Add(new MenuElement { Text = "Bonusmaterial", X = 140, Y = 620, Width = 650, Height = 100, Action = ActionKind.OpenMenu, TargetId = bonus.Id });
        bonus.Elements.Add(new MenuElement { Kind = ElementKind.Text, Text = "BONUSMATERIAL", X = 140, Y = 140, Width = 1600, Height = 140, FontSize = 76, Bold = true });
        bonus.Elements.Add(new MenuElement { Text = "Zurück", X = 140, Y = 840, Width = 440, Height = 90, Action = ActionKind.Back, TargetId = main.Id });
        p.Menus.Add(main); p.Menus.Add(bonus);
        return p;
    }
}

public sealed class MediaAsset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Film";
    public string Path { get; set; } = "";
    public MediaRole Role { get; set; }
    public MediaInfo? Info { get; set; }
    public ObservableCollection<Chapter> Chapters { get; set; } = [];
    public string ReturnMenuId { get; set; } = "";
    [JsonIgnore] public string Description => Info == null ? "Noch nicht analysiert" : $"{Info.Width} × {Info.Height} · {Info.Codec.ToUpperInvariant()} · {Info.Fps:0.###} fps · {TimeSpan.FromSeconds(Info.DurationSeconds):hh\\:mm\\:ss}";
    public override string ToString() => Name;
}

public sealed class Chapter
{
    public string Name { get; set; } = "Kapitel";
    public double Seconds { get; set; }
    public override string ToString() => $"{TimeSpan.FromSeconds(Math.Max(0, Seconds)):hh\\:mm\\:ss\\.fff}  {Name}";
}

public sealed class MediaInfo
{
    public double DurationSeconds { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Codec { get; set; } = "";
    public string Profile { get; set; } = "";
    public int Level { get; set; }
    public double Fps { get; set; }
    public string PixelFormat { get; set; } = "";
    public string DisplayAspectRatio { get; set; } = "";
    public long BitRate { get; set; }
    public string FieldOrder { get; set; } = "";
    public string ColorTransfer { get; set; } = "";
    public string ColorPrimaries { get; set; } = "";
    public string AudioCodec { get; set; } = "";
    public int AudioSampleRate { get; set; }
    public int AudioChannels { get; set; }
    public long AudioBitRate { get; set; }
    public List<AudioStreamInfo> AudioStreams { get; set; } = [];
    public bool HasAudio { get; set; }
    public bool HasHdrMetadata { get; set; }
    public bool HasDynamicHdr { get; set; }
    public int? MaxGop { get; set; }
    public bool FullScanCompleted { get; set; }
    public string ConformanceNote { get; set; } = "";
    public List<double> KeyframeSeconds { get; set; } = [];
    public long DeclaredPeakBitrate { get; set; }
}

public sealed class AudioStreamInfo
{
    public int Index { get; set; }
    public string Codec { get; set; } = "";
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public long BitRate { get; set; }
    public string Language { get; set; } = "und";
    public string Title { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class MenuPage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Menü";
    public string BackgroundColor { get; set; } = "#101D2C";
    public string BackgroundPath { get; set; } = "";
    public bool BackgroundIsVideo { get; set; }
    public double BackgroundStart { get; set; }
    public double DurationSeconds { get; set; } = 15;
    public string AudioPath { get; set; } = "";
    public ObservableCollection<MenuElement> Elements { get; set; } = [];
    public override string ToString() => Name;
}

public sealed class MenuElement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ElementKind Kind { get; set; } = ElementKind.Button;
    public string Text { get; set; } = "Neuer Button";
    public double X { get; set; } = 140;
    public double Y { get; set; } = 400;
    public double Width { get; set; } = 600;
    public double Height { get; set; } = 100;
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 42;
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public string TextAlignment { get; set; } = "Center";
    public string Color { get; set; } = "#FFFFFF";
    public string Fill { get; set; } = "#263B50";
    public string FocusColor { get; set; } = "#43D6BF";
    public string ActiveColor { get; set; } = "#F5C66C";
    public string ImagePath { get; set; } = "";
    public double Opacity { get; set; } = 1;
    public double TextOpacity { get; set; } = 1;
    public ButtonShape Shape { get; set; } = ButtonShape.Rounded;
    public ActionKind Action { get; set; }
    public string TargetId { get; set; } = "";
    public double ChapterSeconds { get; set; }
    public override string ToString() => Kind == ElementKind.Image ? $"Bild · {System.IO.Path.GetFileName(ImagePath)}" : Text;
}

public sealed class OutputRequest
{
    public BurnVerificationMode Verification { get; set; } = BurnVerificationMode.Quick;
    public OutputKind Kind { get; set; } = OutputKind.Iso;
    public string Path { get; set; } = "";
    public string Recorder { get; set; } = "";
    public bool Overwrite { get; set; }
    public string WorkDirectory { get; set; } = "";
}

public sealed record JobProgress(double Percent, string Message)
{
    public double? StagePercent {get;init;}
    public bool Indeterminate {get;init;}
}
public sealed record ScanProgress(double Fraction, string Stage, double Seconds = 0, double DurationSeconds = 0);
public sealed record HardwareCapabilities(bool NvidiaH264, bool NvidiaHevc, bool IntelMpeg2, string Summary, bool IntelH264 = false, bool IntelHevc = false);
