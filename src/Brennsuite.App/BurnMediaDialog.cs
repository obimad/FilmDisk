using System.Windows;
using System.Windows.Controls;
using Brennsuite.Core;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private Task<bool> RequestBurnMediaAsync(BurnMediaPrompt prompt,CancellationToken cancellationToken)
    {
        bool Show()
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dialog=CreateBurnMediaDialog(prompt,cancellationToken);
            using var registration=cancellationToken.Register(()=>Dispatcher.BeginInvoke(()=>{if(dialog.IsVisible)dialog.DialogResult=false;}));
            var accepted=dialog.ShowDialog()==true;cancellationToken.ThrowIfCancellationRequested();return accepted;
        }
        return Dispatcher.CheckAccess()?Task.FromResult(Show()):Dispatcher.InvokeAsync(Show).Task;
    }
    private Window CreateBurnMediaDialog(BurnMediaPrompt prompt,CancellationToken cancellationToken)
    {
        var dialog=new Window{Title="Rohling einlegen",Width=570,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=B("#101722"),Foreground=B("#E5EDF4"),FontFamily=FontFamily,FontSize=FontSize};
        if(IsVisible)dialog.Owner=this;
        if(Resources[typeof(Button)] is Style style)dialog.Resources[typeof(Button)]=style;
        var panel=new StackPanel{Margin=new Thickness(22)};dialog.Content=panel;
        panel.Children.Add(Heading("Rohling einlegen",prompt.Burner.DisplayName));
        var note=new TextBlock{Text=prompt.Message,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,18)};panel.Children.Add(note);
        var buttons=new WrapPanel();panel.Children.Add(buttons);
        var eject=new Button{Content="Schublade öffnen"};var retry=new Button{Content="Erneut prüfen",IsDefault=true};var cancel=new Button{Content="Abbrechen",IsCancel=true};
        eject.Click+=async(_,_)=>
        {
            eject.IsEnabled=false;retry.IsEnabled=false;
            try{await _nativeBurner.EjectAsync(prompt.Burner.Id,cancellationToken);note.Text="Bitte einen leeren Rohling einlegen, die Schublade schließen und erneut prüfen.";}
            catch(OperationCanceledException){if(dialog.IsVisible)dialog.DialogResult=false;}
            catch(Exception ex){note.Text="Die Schublade konnte nicht geöffnet werden. "+ex.Message;}
            finally{eject.IsEnabled=true;retry.IsEnabled=true;}
        };
        retry.Click+=(_,_)=>dialog.DialogResult=true;cancel.Click+=(_,_)=>dialog.DialogResult=false;
        buttons.Children.Add(eject);buttons.Children.Add(retry);buttons.Children.Add(cancel);
        MetalTheme.Apply(dialog,_userSettings.SurfaceTheme);return dialog;
    }
}
