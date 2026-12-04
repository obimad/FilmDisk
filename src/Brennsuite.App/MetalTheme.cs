using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace Brennsuite.App;

/// <summary>Application chrome only; authored menu artwork keeps its project colours.</summary>
public static class MetalTheme
{
    private sealed class Paint : INotifyPropertyChanged
    {
        public Color Color {get;private set;}
        public Drawing Drawing {get;private set;}=new DrawingGroup();
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Set(string original)
        {
            var hex=Resolve(original);Color=Parse(hex);
            Drawing=Surface(original)?Brushed(hex):new GeometryDrawing(new SolidColorBrush(Color),null,new RectangleGeometry(new Rect(0,0,1,1)));
            PropertyChanged?.Invoke(this,new(nameof(Color)));PropertyChanged?.Invoke(this,new(nameof(Drawing)));
        }
    }
    private static readonly Dictionary<string,(Paint Paint,Brush Brush)> Paints=new(StringComparer.OrdinalIgnoreCase);
    private static string _theme="NightBlue";
    private static readonly DependencyProperty InstalledProperty=DependencyProperty.RegisterAttached("Installed",typeof(bool),typeof(MetalTheme),new PropertyMetadata(false));
    public static string Current=>_theme;
    private static Color Parse(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static bool Surface(string color)=>color.ToUpperInvariant() is "#101722" or "#0A111B" or "#192A3C" or "#263B50" or "#375871" or "#24453F";
    public static Brush Brush(string original)
    {
        if(Paints.TryGetValue(original,out var existing))return existing.Brush;
        var paint=new Paint();paint.Set(original);Brush brush;
        // A binding keeps these shared brushes live when WPF seals control styles.
        if(Surface(original))
        {
            var drawing=new DrawingBrush{TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1024,256),Stretch=Stretch.Fill};
            BindingOperations.SetBinding(drawing,DrawingBrush.DrawingProperty,new Binding(nameof(Paint.Drawing)){Source=paint});brush=drawing;
        }
        else
        {
            var solid=new SolidColorBrush();BindingOperations.SetBinding(solid,SolidColorBrush.ColorProperty,new Binding(nameof(Paint.Color)){Source=paint});brush=solid;
        }
        Paints.Add(original,(paint,brush));return brush;
    }
    private static string Resolve(string color)
    {
        var silver=_theme=="Silver";var black=_theme=="Black";
        return color.ToUpperInvariant() switch
        {
            "#101722"=>silver?"#C5CCD1":black?"#141719":"#172438",
            "#0A111B"=>silver?"#ADB6BF":black?"#0C0E10":"#101A28",
            "#0D1420" or "#111D2B"=>silver?"#EDF0F3":black?"#0B0E10":"#0D1624",
            "#192A3C" or "#263B50"=>silver?"#BDC6CD":black?"#252A2E":"#263B50",
            "#375871"=>silver?"#D7E0E5":black?"#394147":"#375871",
            "#24453F"=>silver?"#A7BBC5":black?"#333A3E":"#284953",
            "#E5EDF4" or "#F3F8FC"=>silver?"#18232C":"#EAF0F5",
            "#91ABBF" or "#9BB2C5" or "#8DABC1" or "#A9C0D1" or "#BDD0DE"=>silver?"#40515E":black?"#B5C0C7":"#A9BDCF",
            "#50D5C0" or "#76E3CF"=>silver?"#215D76":black?"#E7C68B":"#77D6DD",
            "#3A4B61" or "#304054" or "#314359" or "#3A5268" or "#4C657C"=>silver?"#8797A3":black?"#4D555B":"#50647B",
            "#DCE7EF"=>silver?"#F0F3F5":"#DCE7EF",
            _=>color
        };
    }
    private static Drawing Brushed(string hex)
    {
        var c=Parse(hex);
        Color Shift(int delta)=>Color.FromRgb((byte)Math.Clamp(c.R+delta,0,255),(byte)Math.Clamp(c.G+delta,0,255),(byte)Math.Clamp(c.B+delta,0,255));
        var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.15)};
        gradient.GradientStops.Add(new(Shift(-9),0));gradient.GradientStops.Add(new(Shift(13),.24));gradient.GradientStops.Add(new(Shift(-4),.48));gradient.GradientStops.Add(new(Shift(8),.76));gradient.GradientStops.Add(new(Shift(-9),1));
        var group=new DrawingGroup();group.Children.Add(new GeometryDrawing(gradient,null,new RectangleGeometry(new Rect(0,0,1024,256))));
        var random=new Random(42);
        for(double y=.5;y<256;y+=1.5)
        {
            var light=random.Next(2)==0;var alpha=(byte)random.Next(8,light?25:20);var pen=new Pen(new SolidColorBrush(Color.FromArgb(alpha,light?(byte)255:(byte)0,light?(byte)255:(byte)0,light?(byte)255:(byte)0)),random.Next(2)==0?.45:.7);
            group.Children.Add(new GeometryDrawing(null,pen,new LineGeometry(new Point(0,y),new Point(1024,y))));
        }
        group.Freeze();return group;
    }
    public static void Apply(Window window,string theme)
    {
        _theme=theme is "Silver" or "Black"?theme:"NightBlue";
        foreach(var entry in Paints)entry.Value.Paint.Set(entry.Key);
        var values=new Dictionary<string,string>{{"Face","#101722"},{"Key","#263B50"},{"KeyHover","#375871"},{"Ink","#E5EDF4"},{"Muted","#91ABBF"},{"Edge","#3A4B61"},{"Accent","#50D5C0"},{"Selected","#24453F"},{"Track","#0D1420"}};
        foreach(var item in values)window.Resources["Metal."+item.Key]=Brush(item.Value);
        window.Resources["Metal.Lip"]=new SolidColorBrush(_theme=="Silver"?Color.FromArgb(185,255,255,255):Color.FromArgb(60,220,235,245));
        if((bool)window.GetValue(InstalledProperty))return;
        var templates=(ResourceDictionary)XamlReader.Parse(Templates);
        foreach(var (type,key) in new[]{(typeof(Button),"MetalButton"),(typeof(CheckBox),"MetalSwitch"),(typeof(TabItem),"MetalTab")})
        {
            var style=new Style(type,window.Resources[type] as Style);style.Setters.Add(new Setter(Control.TemplateProperty,templates[key]));window.Resources[type]=style;
        }
        window.SetValue(InstalledProperty,true);
    }
    private const string Templates="""
    <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
      <ControlTemplate x:Key="MetalButton" TargetType="Button">
        <Border x:Name="Bezel" CornerRadius="5" Background="{TemplateBinding Background}" BorderBrush="{DynamicResource Metal.Edge}" BorderThickness="1,1,1,3" SnapsToDevicePixels="True">
          <Border CornerRadius="4" BorderBrush="{DynamicResource Metal.Lip}" BorderThickness=".7,.7,.7,0" Padding="{TemplateBinding Padding}">
            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" RecognizesAccessKey="True"/>
          </Border>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsPressed" Value="True"><Setter TargetName="Bezel" Property="BorderThickness" Value="1,3,1,1"/><Setter TargetName="Bezel" Property="Opacity" Value=".78"/></Trigger>
          <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Bezel" Property="BorderBrush" Value="{DynamicResource Metal.Accent}"/></Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Bezel" Property="Opacity" Value=".45"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
      <ControlTemplate x:Key="MetalSwitch" TargetType="CheckBox">
        <Border x:Name="Focus" BorderThickness="1" BorderBrush="Transparent" Padding="2" CornerRadius="4" Background="Transparent">
          <DockPanel LastChildFill="True">
            <Border Width="40" Height="22" CornerRadius="5" BorderThickness="1,2,1,1" BorderBrush="{DynamicResource Metal.Edge}" Background="{DynamicResource Metal.Track}" Margin="0,0,10,0" VerticalAlignment="Center">
              <Canvas Width="36" Height="18"><Border x:Name="Lever" Canvas.Left="1" Canvas.Top="1" Width="16" Height="16" CornerRadius="3" Background="{DynamicResource Metal.Key}" BorderBrush="{DynamicResource Metal.Lip}" BorderThickness=".7">
                <Border x:Name="Led" Width="3" Height="8" CornerRadius="1" Background="{DynamicResource Metal.Muted}"/>
              </Border></Canvas>
            </Border>
            <ContentPresenter VerticalAlignment="Center" RecognizesAccessKey="True"/>
          </DockPanel>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Lever" Property="Canvas.Left" Value="19"/><Setter TargetName="Led" Property="Background" Value="{DynamicResource Metal.Accent}"/></Trigger>
          <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Focus" Property="BorderBrush" Value="{DynamicResource Metal.Accent}"/></Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Focus" Property="Opacity" Value=".4"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
      <ControlTemplate x:Key="MetalTab" TargetType="TabItem">
        <Border x:Name="Bezel" BorderBrush="{DynamicResource Metal.Edge}" BorderThickness="1,1,1,3" Background="{TemplateBinding Background}" CornerRadius="5,5,0,0" Margin="0,0,3,0">
          <Grid><Border BorderBrush="{DynamicResource Metal.Lip}" BorderThickness=".6,.6,.6,0" Padding="{TemplateBinding Padding}"><ContentPresenter ContentSource="Header" HorizontalAlignment="Center" VerticalAlignment="Center"/></Border><Border x:Name="Indicator" Height="3" VerticalAlignment="Bottom" Margin="12,0,12,4" CornerRadius="1" Background="Transparent"/></Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsSelected" Value="True"><Setter TargetName="Indicator" Property="Background" Value="{DynamicResource Metal.Accent}"/><Setter TargetName="Bezel" Property="BorderThickness" Value="1,2,1,1"/></Trigger>
          <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Bezel" Property="BorderBrush" Value="{DynamicResource Metal.Accent}"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </ResourceDictionary>
    """;
}
