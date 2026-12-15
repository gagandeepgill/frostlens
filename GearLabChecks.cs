using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Drawing;

static class GearLabChecks {
    public static void Run(Model model,Action<bool,string> expect){
        NewCandidate(model,expect);
        int pending=0;
        var hit=Lens.FirstFrame(Task.FromResult("result"),()=>pending++,CancellationToken.None);
        expect(hit.Result=="result" && pending==0,"instant result skips the pending label");
        Task.Run(async ()=>{
            var slow=new TaskCompletionSource<string>();
            var answer=await Lens.FirstFrame(slow.Task,()=>{pending++;slow.SetResult("finished");},CancellationToken.None);
            expect(answer=="finished" && pending==1,"ordinary comparison appears while waiting for PoB");
            using(var cancel=new CancellationTokenSource()){
                var delayed=new TaskCompletionSource<string>();
                var task=Lens.FirstFrame(delayed.Task,()=>pending++,cancel.Token);
                cancel.Cancel();
                await Task.Delay(40);
                delayed.SetResult("late");
                await task;
                expect(pending==1,"canceled hold skips pending label");
            }
        }).GetAwaiter().GetResult();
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
        var scan=Captured(model,early);
        expect(scan!=null && scan.Checklist.SwapRequest!=null &&
            scan.Checklist.SwapRequest.Contains("ring-v1"),"single generated frame through Windows OCR");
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
    static readonly string[] advanced={
        "Winter Loop","Sapphire Ring","Ring","Requires Level 65",
        "+30% (20-30) to Cold Resistance","+110 (100-119) to maximum Life",
        "+179 (165-179) to maximum Mana","30 (27-30)% increased Lightning Damage",
        "+45 (41-45)% to Fire Resistance","69 (60-69)% increased Mana Regeneration Rate",
        "+27 (24-27)% to Chaos Resistance"
    };
    static Item Detailed(Model model,string[] text,bool yellow=true,bool missed=false,bool clipped=false){
        var crop=new Rectangle(12,clipped?0:10,480,400);
        using(var frame=new Bitmap(510,430)){
            var rows=text.Select((s,i)=>new Fragment{Text=s,
                Box=new Rectangle(45,10+i*30,390,18)}).ToArray();
            using(var g=Graphics.FromImage(frame))
            using(var font=new Font("Arial",13,GraphicsUnit.Pixel)){
                g.Clear(Color.Black);
                g.TranslateTransform(crop.X,crop.Y);
                foreach(var r in rows)
                    g.DrawString(r.Text,font,yellow && r==rows[0]?Brushes.Yellow:Brushes.White,r.Box);
                if(missed)g.FillRectangle(Brushes.White,80,91,70,4);
            }
            Item item=model.Read(rows,Build.Defaults()[0]);
            model.VerifyRing(item,rows,frame,crop);
            return item;
        }
    }
    static Comparison Captured(Model model,Build build){
        using(var frame=new Bitmap(1920,1080))
        using(var g=Graphics.FromImage(frame))
        using(var font=new Font("Arial",20,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
        using(var blue=new SolidBrush(Color.FromArgb(163,163,255)))
        using(var edge=new Pen(Color.FromArgb(165,129,73)))
        using(var header=new SolidBrush(Color.FromArgb(54,42,28))){
            g.Clear(Color.FromArgb(29,27,26));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for(int n=0;n<2;n++){
                int x=n==0?630:1260;
                g.FillRectangle(Brushes.Black,x-300,294,600,375);
                g.FillRectangle(header,x-300,294,600,58);
                g.DrawRectangle(edge,x-300,294,600,375);
                g.DrawLine(edge,x-300,352,x+300,352);
                if(n==0)g.DrawString("EQUIPPED",font,Brushes.White,x,264,fmt);
                var rows=(string[])advanced.Clone();
                if(n==0){
                    rows[0]="Arcane Loop";
                    rows[3]="Requires Level 80";
                    rows[5]="+89 to maximum Energy Shield";
                }
                for(int i=0;i<rows.Length;i++)
                    g.DrawString(rows[i],font,i<2?Brushes.Yellow:i<4?Brushes.LightGray:blue,x,
                        i<2?300+25*i:365+30*(i-2),fmt);
            }
            g.Flush();
            return Comparison.Read(frame,new Point(1260,530),model,build,true,true).GetAwaiter().GetResult();
        }
    }
    static void NewCandidate(Model model,Action<bool,string> expect){
        Func<Item,bool> rejected=i=>i==null || i.VerifiedRingLevel==null;
        var fresh=Detailed(model,advanced);
        expect(!rejected(fresh) && fresh.VerifiedRingLevel=="65","complete advanced rare ring");
        for(int drop=0;drop<advanced.Length;drop++){
            if(drop==2)continue; // Optional class caption. The exact base is mandatory.
            expect(rejected(Detailed(model,advanced.Where((s,i)=>i!=drop).ToArray())),"missing ring row "+drop);
        }
        foreach(var extra in new[]{"Quality: +20%","Sockets: S","Rune: cold","-15% to Fire Resistance","Corrupted","Unidentified"})
            expect(rejected(Detailed(model,advanced.Concat(new[]{extra}).ToArray())),"unexpected candidate row "+extra);
        foreach(var change in new[]{"-110 (100-119) to maximum Life","+120 (100-119) to maximum Life",
            "+110 (90-120) to maximum Life","+110 to maximum Life"}){
            var rows=(string[])advanced.Clone();
            rows[5]=change;
            expect(rejected(Detailed(model,rows)),"uncertain explicit "+change);
        }
        var low=advanced.Take(3).Concat(new[]{"Item Level: 15"}).Concat(advanced.Skip(3)).ToArray();
        expect(rejected(Detailed(model,low)),"item level below roll tier");
        expect(rejected(Detailed(model,advanced,false)),"non-rare title");
        expect(rejected(Detailed(model,advanced,missed:true)),"unaccounted quality pixels");
        expect(rejected(Detailed(model,advanced,clipped:true)),"clipped tooltip");
        var generic=model.Read(new[]{"Winter Branch","Bow","+20% to Maximum Quality",
            "150% increased Physical Damage","Adds 20 to 40 Physical Damage","15% increased Attack Speed"},false);
        expect(generic!=null && !generic.ExactBase && generic.VerifiedRingLevel==null,"generic Bow cannot identify a Greatbow");
        var build=Build.Defaults()[0];
        build.PobPath="build.xml";
        var worn=model.Read(new[]{"Storm Branch","Snakewood Shortbow","60% increased Physical Damage",
            "Adds 10 to 20 Physical Damage","10% increased Attack Speed"},build);
        var pair=Comparison.Match(worn,generic,true,false,build,Rectangle.Empty,true,true);
        expect(pair==null || pair.Checklist.SwapRequest==null,"no PoB request for an omitted base");
    }
    static Item Ring(string text){
        var lines=text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        var ring=new Item{Name=lines[1],Base=lines[2]};
        foreach(var line in lines.Skip(5))ring.Stats.Add(new Stat{Text=line});
        return ring;
    }
    public static void Integration(Action<bool,string> expect){
        string fixtures=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,PobSwap.Release,"fixtures");
        // This XML contains only the equipped ring. Verify the actual detailed
        // comparison path before adding any saved candidate to the test copy.
        var model=new Model();
        var build=Build.Defaults()[0];
        build.PobPath=Path.Combine(fixtures,"builds","core04_player_ring.xml");
        string hash=PobSwap.Fingerprint(build.PobPath);
        var lines=File.ReadAllLines(Path.Combine(fixtures,"items","core04_baseline_ring.txt"));
        var old=model.Read(lines.Take(3).Concat(new[]{"Requires Level 80"}).Concat(lines.Skip(5)),build);
        var detail=Captured(model,build);
        expect(detail!=null && detail.Checklist.SwapRequest!=null &&
            detail.Checklist.SwapRequest.Contains("ring-v1"),"verified new ring reaches worker");
        string result,scratch;
        using(var session=new PobSession(build.PobPath,hash)){
            var warm=Task.Run(()=>session.Warm());
            using(var canceled=new CancellationTokenSource()){
                canceled.Cancel();
                try{session.Run(detail.Checklist.SwapRequest,canceled.Token);expect(false,"canceled waiter returned");}
                catch(OperationCanceledException){expect(true,"canceled waiter left warmup alone");}
            }
            expect(warm.Result=="ready","linked PoB prepared");
            scratch=session.TestScratch;
            expect(Directory.Exists(scratch),"isolated XML temp folder");
            File.WriteAllText(Path.Combine(scratch,"exilelens-build-interrupted.xml"),"<test/>");
            var sw=System.Diagnostics.Stopwatch.StartNew();
            result=session.Run(detail.Checklist.SwapRequest,CancellationToken.None);
            long first=sw.ElapsedMilliseconds;
            sw.Restart();
            var repeat=session.Run(detail.Checklist.SwapRequest,CancellationToken.None);
            Console.WriteLine("Prepared swap "+first+" ms, repeat "+sw.ElapsedMilliseconds+" ms");
            expect(repeat==result,"identical evidence gives the verified result again");
            var different=detail.Checklist.SwapRequest.Replace("ring-v1","unknown");
            expect(session.Run(different,CancellationToken.None).Contains("unavailable"),"different proof cannot reuse the result");
        }
        expect(!Directory.Exists(scratch),"worker retirement removes interrupted XML snapshots");
        Console.WriteLine(result);
        expect(result.Contains("Spark") && result.Contains("EHP -2.1%"),"new ring absent from saved XML");
        expect(PobSwap.Fingerprint(build.PobPath)==hash,"saved file unchanged");
        var partial=Detailed(model,advanced.Take(advanced.Length-1).ToArray());
        expect(PobSwap.Run(PobSwap.Request(build.PobPath,old,partial),CancellationToken.None)
            .Contains("unavailable"),"no fallback for incomplete new ring");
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
