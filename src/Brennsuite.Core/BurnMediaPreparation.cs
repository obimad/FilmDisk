namespace Brennsuite.Core;

public interface IBurnerMediaAccess
{
    Task<List<BurnerInfo>> GetBurnersAsync(CancellationToken cancellationToken=default);
    Task EjectAsync(string recorderId,CancellationToken cancellationToken=default);
}

public sealed record BurnMediaPrompt(BurnerInfo Burner,string Message,bool TrayOpened);

/// <summary>Prepares a confirmed job without ever writing or erasing a disc.</summary>
public static class BurnMediaPreparation
{
    public static bool Matches(BurnerInfo burner,string selected)=>burner.Id==selected||burner.DisplayName==selected||burner.Drive.TrimEnd('\\').Equals(selected.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    public static async Task<BurnerInfo> PrepareAsync(IBurnerMediaAccess access,string recorderId,long imageBytes,
        Func<BurnMediaPrompt,CancellationToken,Task<bool>> requestMedia,IProgress<JobProgress> progress,CancellationToken cancellationToken=default)
    {
        string? fixedId=null;
        while(true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress.Report(new(0,"Rohling prüfen …"));
            var devices=await access.GetBurnersAsync(cancellationToken);
            var device=devices.FirstOrDefault(b=>fixedId==null?Matches(b,recorderId):b.Id==fixedId)
                ??throw new IOException("Der ausgewählte Brenner ist nicht angeschlossen. Bitte erneut verbinden und den Auftrag neu starten.");
            fixedId??=device.Id;
            string message;bool opened=false;
            if(!device.MediaStateKnown)message="Das Laufwerk ist noch nicht bereit. Bitte einen Moment warten und erneut prüfen.";
            else if(!device.MediaPresent)
            {
                try
                {
                    await access.EjectAsync(device.Id,cancellationToken);opened=true;
                    message="Die Schublade ist geöffnet. Bitte einen leeren, beschreibbaren Rohling einlegen, die Schublade schließen und erneut prüfen.";
                }
                catch(IOException)
                {
                    message="Die Schublade konnte nicht automatisch geöffnet werden. Bitte am Laufwerk öffnen, einen leeren Rohling einlegen, schließen und erneut prüfen.";
                }
            }
            else if(!device.MediaSupported)message="Der eingelegte Datenträger ist für diesen Brennvorgang nicht beschreibbar. Bitte einen passenden leeren Rohling einlegen.";
            else if(!device.IsBlank)message="Der eingelegte Datenträger ist bereits beschrieben. Bitte einen leeren Rohling einlegen. Vorhandene Daten werden nicht gelöscht.";
            else if(device.FreeBytes>0&&device.FreeBytes<imageBytes)message=$"Das ISO-Abbild benötigt {imageBytes/1e9:0.00} GB. Der Rohling hat nur {device.FreeBytes/1e9:0.00} GB frei. Bitte einen größeren passenden Rohling einlegen.";
            else return device;
            progress.Report(new(0,"Warte auf einen passenden Rohling …"));
            if(!await requestMedia(new(device,message,opened),cancellationToken))throw new OperationCanceledException("Brennvorbereitung abgebrochen.",cancellationToken);
        }
    }
}
