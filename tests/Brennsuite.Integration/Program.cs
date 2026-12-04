using System.IO;
using System.Text.Json;
using System.Windows;
using Brennsuite.Core;
using Brennsuite.App;

internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        int exit=1;
        var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        application.Startup+=async(_,_)=>
        {
            try
            {
                var renderOnly=args[0]=="--render-menus";
                using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(renderOnly?args[1]:args[0]));
                var p=JsonSerializer.Deserialize<DiscProject>(doc.RootElement.GetProperty("project").GetRawText(),ProjectStore.Options)!;
                if(renderOnly){await MenuRenderer.RenderAsync(p,Path.GetFullPath(args[2]));Console.WriteLine("PASS native Menüdateien gerendert");exit=0;return;}
                foreach(var option in args.Skip(1))
                {
                    if(option.StartsWith("--source="))foreach(var m in p.Media)m.Path=Path.GetFullPath(option[9..]);
                    if(option.StartsWith("--policy="))p.EncodingPolicy=Enum.Parse<EncodingPolicy>(option[9..]);
                }
                var target=Path.GetFullPath("artifacts/tests/service-"+p.Format+"-"+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+".iso");
                var service=new SuiteService();
                Console.WriteLine((await service.DetectHardwareAsync()).Summary);
                await service.ExportAsync(p,new OutputRequest{Kind=OutputKind.Iso,Path=target},folder=>MenuRenderer.RenderAsync(p,folder),new Progress<JobProgress>(x=>{if(x.Percent>=99)Console.WriteLine(x.Message);}));
                if(!File.Exists(target)||new FileInfo(target).Length<2048)throw new IOException("ISO fehlt");
                Console.WriteLine("PASS WPF-Renderer → SuiteService → Authoring → ISO: "+target);exit=0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);}
            finally{application.Shutdown();}
        };
        application.Run();return exit;
    }
}
