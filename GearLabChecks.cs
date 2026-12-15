using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text;
using System.Drawing;

static class GearLabChecks {
    public static void Run(Model model,Action<bool,string> expect){
        var early=Build.Defaults()[0];
        string bow="Winter Branch|Snakewood Shortbow|150% increased Physical Damage|Adds 20 to 40 Physical Damage|15% increased Attack Speed";
        Func<string,GearScore> score=text=>GearScore.Rate(model.Read(text.Split('|'),early),early);
        var fit=score(bow);
        expect(fit!=null && fit.Points==87 && fit.Grade=="S","weighted Ice Shot bow goals");
        expect(score(bow.Replace("150%","75%")).Points==62,"weaker physical scaling");
        expect(score(bow+"|15% increased Attack Speed").Points==87,"duplicate cap");
        expect(score(bow.Replace("150%","300%")).Points==87,"over cap");
        expect(score(bow+"|-20% to Fire Resistance")==null,"withhold penalties");
        expect(score(bow.Replace("Snakewood Shortbow","Greatbow"))==null,"missing implicit range penalty");
        expect(score(bow.Replace("15% ",""))==null,"withhold unclear");
        expect(GearScore.Rate(model.Read(bow.Split('|'),early),new Build("custom"){Custom=true})==null,"no invented custom weights");
        var old=model.Read(new[]{"Winter Step","Bound Boots","20% increased Movement Speed","+63 to maximum Life","+38% to Fire Resistance"},early);
        var next=model.Read(new[]{"Light Step","Bound Boots","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance"},early);
        early.PobPath="linked.xml";
        var compact=Comparison.Match(old,next,true,false,early,Rectangle.Empty);
        var detail=Comparison.Match(next,old,false,true,early,Rectangle.Empty,true,true);
        expect(compact.Checklist.Fit!=null && compact.Checklist.SwapRequest==null,"compact fit without PoB");
        expect(detail.Checklist.SwapRequest!=null && detail.Checklist.LeftFit==compact.Checklist.RightFit,"detail follows caption");
        expect(detail.Checklist.SwapRequest.IndexOf(old.Name)<detail.Checklist.SwapRequest.IndexOf(next.Name),"request order");
        using(var layer=detail.Render(new Size(500,410)))expect(layer.Height==410,"single detailed surface");
        using(var layer=compact.Render(new Size(500,compact.Verdict.Height)))
            expect(layer.Height==compact.Verdict.Height,"compact fit preserves banner height");
        var unknown=Comparison.Match(old,next,false,false,early,Rectangle.Empty,true,true);
        expect(unknown.Checklist.Fit==null && unknown.Checklist.SwapRequest==null,"unknown side");
        expect(Lens.SwapDeadline(8000,350,detail.Checklist)==20000,"allow a ten-second saved swap to finish");
        expect(Lens.SwapDeadline(8000,8000,detail.Checklist)==8000,"never revive an expired comparison");
        expect(Lens.SwapDeadline(8000,350,compact.Checklist)==8000 &&
            Lens.SwapDeadline(8000,350,unknown.Checklist)==8000,"ordinary and unsupported reads keep their timeout");
        early.SetImport("another set");
        expect(early.PobPath==null,"loadout change clears link");
        foreach(var build in Build.Defaults())
            foreach(var lines in Examples.Items){
                var item=model.Read(lines,build);
                if(item==null || !Targets.Supports(item.Slot))continue;
                var result=GearScore.Rate(item,build);
                expect(result==null || (result.Points>=0 && result.Points<=100),"preset score range");
            }
    }
    static Item Ring(string text){
        var lines=text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        var ring=new Item{Name=lines[1],Base=lines[2]};
        foreach(var line in lines.Skip(5))ring.Stats.Add(new Stat{Text=line});
        return ring;
    }
    public static void Integration(Action<bool,string> expect){
        string fixtures=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,PobSwap.Release,"fixtures");
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        string xml=File.ReadAllText(Path.Combine(fixtures,"builds","core04_player_ring.xml"));
        string raw=File.ReadAllText(Path.Combine(fixtures,"items","core04_offense_ring.txt")).Replace("Arcane Loop","Winter Loop");
        try{
            string extra="<Item id=\"41\">"+raw+"</Item>";
            File.WriteAllText(path,xml.Replace("<ItemSet ",extra+"<ItemSet "),new UTF8Encoding(false));
            var worn=Ring(File.ReadAllText(Path.Combine(fixtures,"items","core04_baseline_ring.txt")));
            var next=Ring(raw);
            string request=PobSwap.Request(path,worn,next);
            string answer=PobSwap.Run(request,CancellationToken.None);
            Console.WriteLine(answer);
            expect(answer.Contains("Spark") && answer.Contains("+20.6%"),"real saved pair");
            next.Stats.RemoveAt(0);
            expect(PobSwap.Run(PobSwap.Request(path,worn,next),CancellationToken.None)
                .Contains("unavailable"),"missing candidate line");
            using(var stop=new CancellationTokenSource(200)){
                try{PobSwap.Run(request,stop.Token);expect(false,"cancelled worker returned");}
                catch(OperationCanceledException){expect(stop.IsCancellationRequested,"cancel owned worker");}
            }
        }finally{File.Delete(path);}
    }
}
