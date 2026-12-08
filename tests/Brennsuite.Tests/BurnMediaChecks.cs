using Brennsuite.Core;

internal static class BurnMediaChecks
{
    private static BurnerInfo Disc(bool present,bool blank=false,long free=0,bool known=true,string id="selected")=>new(){Id=id,Drive="TEST:",Name="Prüfbrenner",MediaPresent=present,MediaSupported=present,MediaStateKnown=known,IsBlank=blank,FreeBytes=free};
    public static async Task Run(Action<string,bool> check)
    {
        var empty=Disc(false);var ready=Disc(true,true,8_500_000_000);
        var access=new Fake([empty],[ready]);var prompts=0;var seenOpened=false;
        var actual=await BurnMediaPreparation.PrepareAsync(access,"TEST:",6_500_000_000,(prompt,_)=>{prompts++;seenOpened=prompt.TrayOpened;access.Events.Add("prompt");return Task.FromResult(true);},new Progress<JobProgress>());
        check("Leerer Brenner öffnet zuerst die Schublade und setzt denselben Auftrag nach Einlegen fort",actual.Id=="selected"&&prompts==1&&seenOpened&&access.Events.SequenceEqual(["query","eject:selected","prompt","query"]));

        access=new Fake([ready]);prompts=0;
        await BurnMediaPreparation.PrepareAsync(access,"selected",100,(_,_)=>{prompts++;return Task.FromResult(true);},new Progress<JobProgress>());
        check("Passender bereits eingelegter Rohling benötigt weder Auswurf noch Einlegedialog",prompts==0&&access.Ejected.Count==0&&access.Queries==1);

        var unsupported=Disc(true,true,8_500_000_000);unsupported.MediaSupported=false;access=new Fake([unsupported],[ready]);var unsupportedPrompt=false;
        await BurnMediaPreparation.PrepareAsync(access,"selected",100,(prompt,_)=>{unsupportedPrompt=prompt.Message.Contains("nicht beschreibbar");return Task.FromResult(true);},new Progress<JobProgress>());
        check("Nicht unterstütztes Medium wird vor Fortsetzung ausgetauscht",unsupportedPrompt&&access.Ejected.Count==0);

        access=new Fake([Disc(false,known:false)]);var cancelled=false;
        try{await BurnMediaPreparation.PrepareAsync(access,"selected",100,(_,_)=>Task.FromResult(false),new Progress<JobProgress>());}catch(OperationCanceledException){cancelled=true;}
        check("Noch nicht bereites Laufwerk wird nicht irrtümlich ausgeworfen",cancelled&&access.Ejected.Count==0);

        access=new Fake([Disc(true)],[Disc(true,true,4_700_000_000)],[ready]);var notices=new List<string>();
        actual=await BurnMediaPreparation.PrepareAsync(access,"selected",6_500_000_000,(prompt,_)=>{notices.Add(prompt.Message);return Task.FromResult(true);},new Progress<JobProgress>());
        check("Beschriebener und zu kleiner Rohling bleiben vor jedem Schreiben in der Einlegeprüfung",notices.Count==2&&notices[0].Contains("bereits beschrieben")&&notices[1].Contains("größeren")&&access.Ejected.Count==0&&actual.IsBlank);

        access=new Fake([Disc(false,id:"other"),empty],[Disc(false,id:"other"),ready]);
        await BurnMediaPreparation.PrepareAsync(access,"selected",100,(_,_)=>Task.FromResult(true),new Progress<JobProgress>());
        check("Nur der ausgewählte Brenner wird geöffnet",access.Ejected.SequenceEqual(["selected"]));

        access=new Fake([empty],[ready]){EjectFails=true};var manual=false;
        await BurnMediaPreparation.PrepareAsync(access,"selected",100,(prompt,_)=>{manual=prompt.Message.Contains("am Laufwerk öffnen")&&!prompt.TrayOpened;return Task.FromResult(true);},new Progress<JobProgress>());
        check("Fehlgeschlagener Auswurf bietet manuelles Einlegen statt Auftragsverlust",manual);

        using var cancel=new CancellationTokenSource();access=new Fake([empty],[ready]);cancelled=false;
        try{await BurnMediaPreparation.PrepareAsync(access,"selected",100,(_,_)=>{cancel.Cancel();return Task.FromResult(true);},new Progress<JobProgress>(),cancel.Token);}catch(OperationCanceledException){cancelled=true;}
        check("Abbruch im Einlegedialog beendet die Vorbereitung vor Fortsetzung",cancelled&&access.Queries==1);

        access=new Fake([empty],[]);var disconnected=false;
        try{await BurnMediaPreparation.PrepareAsync(access,"selected",100,(_,_)=>Task.FromResult(true),new Progress<JobProgress>());}catch(IOException){disconnected=true;}
        check("Abgezogenes Laufwerk führt nicht zum Brennen auf einem anderen Gerät",disconnected&&access.Ejected.SequenceEqual(["selected"]));

        access=new Fake([empty],[ready]);
        var prepared=await NativeBurnerService.PrepareImageForBurnAsync(access,"selected",100,(_,_)=>{access.Events.Add("prompt");return Task.FromResult(true);},new Progress<JobProgress>(),_=>{access.Events.Add("image-check");return Task.FromResult<DvdBurnPlan?>(null);});
        check("Schublade und Einlegedialog kommen vor der langen ISO-Prüfung",prepared.Device.Id=="selected"&&access.Events.SequenceEqual(["query","eject:selected","prompt","query","image-check"]));
        access=new Fake([empty]);var validated=false;cancelled=false;
        try{await NativeBurnerService.PrepareImageForBurnAsync(access,"selected",100,(_,_)=>Task.FromResult(false),new Progress<JobProgress>(),_=>{validated=true;return Task.FromResult<DvdBurnPlan?>(null);});}catch(OperationCanceledException){cancelled=true;}
        check("Abbruch beim Einlegen startet weder ISO-Prüfung noch Brennen",cancelled&&!validated&&access.Events.SequenceEqual(["query","eject:selected"]));
    }
    private sealed class Fake(params List<BurnerInfo>[] states):IBurnerMediaAccess
    {
        public readonly List<string> Events=[];public readonly List<string> Ejected=[];public int Queries;public bool EjectFails;
        public Task<List<BurnerInfo>> GetBurnersAsync(CancellationToken cancellationToken=default){cancellationToken.ThrowIfCancellationRequested();Events.Add("query");return Task.FromResult(states[Math.Min(Queries++,states.Length-1)]);}
        public Task EjectAsync(string recorderId,CancellationToken cancellationToken=default){cancellationToken.ThrowIfCancellationRequested();Events.Add("eject:"+recorderId);Ejected.Add(recorderId);if(EjectFails)throw new IOException("Testauswurf fehlgeschlagen");return Task.CompletedTask;}
    }
}
