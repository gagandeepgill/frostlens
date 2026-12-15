using System;
using System.IO;
using System.Threading;

static class GearLabChecks {
    public static void Run(Model model,Action<bool,string> expect){
        var early=Build.Defaults()[0];
        Func<string,GearScore> score=text=>GearScore.Rate(GearLab.Read(model,early,text),early);
        string bow=GearLab.Example;
        var fit=score(bow);
        expect(fit!=null && fit.Points==87 && fit.Grade=="S","weighted Ice Shot bow goals");
        expect(score(bow.Replace("150%","75%")).Points==62,"weaker physical scaling");
        expect(score(bow+"\r\n15% increased Attack Speed").Points==87,"duplicate cap");
        expect(score(bow.Replace("150%","300%")).Points==87,"over cap");
        expect(score(bow+"\r\n-20% to Fire Resistance")==null,"withhold penalties");
        expect(score(bow+"\r\nUnidentified")==null,"reject unidentified");
        expect(score(bow+"\r\n"+bow)==null,"reject multiple items");
        expect(score(bow.Replace("Greatbow","Greatbov"))==null,"reject fuzzy bases");
        expect(score(bow.Replace("15% ",""))==null,"withhold unclear");
        expect(GearScore.Rate(GearLab.Read(model,early,bow),new Build("custom"){Custom=true})==null,"no invented custom weights");
        foreach(var build in Build.Defaults())
            foreach(var lines in Examples.Items){
                var item=model.Read(lines,build);
                if(item==null || !Targets.Supports(item.Slot))continue;
                var result=GearScore.Rate(item,build);
                expect(result==null || (result.Points>=0 && result.Points<=100),"preset score range");
            }
    }

    public static void Integration(Action<bool,string> expect){
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,PobSwap.Release,
            "fixtures","builds","public_corpus","core04_bow_quiver.xml");
        string request=path+"\nMAP\nWeapon 1\n"+GearLab.Example;
        var answer=PobSwap.Run(request,CancellationToken.None);
        Console.WriteLine(answer);
        expect(answer.Contains("Ice Shot") && answer.Contains("-75.61%"),"real Ice Shot swap");
        expect(PobSwap.Run(request.Replace("Weapon 1","Boots"),CancellationToken.None)
            .Contains("Check the slot"),"reject incompatible slot");
        using(var stop=new CancellationTokenSource(200)){
            try{PobSwap.Run(request,stop.Token);expect(false,"cancelled worker returned");}
            catch(OperationCanceledException){expect(stop.IsCancellationRequested,"only cancel owned worker");}
        }
    }
}
