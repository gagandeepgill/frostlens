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
        PlainCards(model,expect);
        Judging(model,expect);
        PobLinkChecks.Run(expect);
        expect(Lens.BuildLine("326a600","15 Dec 2026",false)=="Build 326a600   /   15 Dec 2026","tray build line names a clean commit and its date");
        expect(Lens.BuildLine("326a600","15 Dec 13:40",true)=="Build 326a600 + local changes   /   built 15 Dec 13:40","tray build line flags edited files and the build time");
        expect(Lens.BuildLine("unknown","15 Dec 13:40",false)=="Build unknown   /   built 15 Dec 13:40","tray build line says unknown without git");
        expect(Lens.PobLine(null)=="PoB: not linked   /   link your character below","tray PoB line says when nothing is linked");
        expect(Lens.PobLine(@"C:\Users\someone\PoB\my build.xml")=="PoB: linked to my build.xml","tray PoB line shows the file name, never the path");
        expect(Lens.ImportStatus(10,true)=="10 positions loaded   /   PoB link removed (different character)" &&
            Lens.ImportStatus(7,false)=="7 positions loaded","import status says when a different character removed the PoB link");
        expect(BuildInfo.Sha.Length>0 && BuildInfo.Date.Length>0,"build stamp is compiled in");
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
            scan.Checklist.SwapRequest.Contains("card-v1"),"single generated frame through Windows OCR");
        var compact=Comparison.Match(old,next,true,false,early,Rectangle.Empty);
        var detail=Comparison.Match(next,old,false,true,early,Rectangle.Empty,true,true);
        expect(compact.Checklist.Fit!=null && compact.Checklist.Plain && compact.Checklist.Simulation==null &&
            compact.Checklist.SwapRequest.Contains("card-plain-none"),"plain Shift asks the linked character, no PoB line");
        expect(compact.Verdict.Checking && compact.Verdict.Headline==PobJudge.Checking &&
            compact.Verdict.Basis==PobJudge.Meanwhile,"plain Shift says it is checking with the character");
        expect(detail.Checklist.SwapRequest!=null && detail.Checklist.LeftFit==compact.Checklist.RightFit,"detail follows caption");
        expect(detail.Checklist.SwapRequest.IndexOf(old.Name)<detail.Checklist.SwapRequest.IndexOf(next.Name),"request order");
        using(var layer=detail.Render(new Size(500,410)))expect(layer.Height==410,"single detailed surface");
        using(var layer=compact.Render(new Size(500,compact.Verdict.Height)))
            expect(layer.Height==compact.Verdict.Height,"compact fit preserves banner height");
        var unknown=Comparison.Match(old,next,false,false,early,Rectangle.Empty,true,true);
        expect(unknown.Checklist.Fit==null && unknown.Checklist.SwapRequest==null,"unknown side");
        expect(Lens.SwapDeadline(8000,350,detail.Checklist)==20000,"allow a ten-second saved swap to finish");
        expect(Lens.SwapDeadline(8000,8000,detail.Checklist)==8000,"never revive an expired comparison");
        expect(Lens.SwapDeadline(8000,350,compact.Checklist)==20000,"plain Shift waits for the character too");
        expect(Lens.SwapDeadline(8000,350,unknown.Checklist)==8000,"unsupported reads keep their timeout");
        early.SetImport("Set 1\tAster\tDawn\tpc");
        early.SetImport("Set 2\tAster\tDawn\tpc");
        expect(early.PobPath=="linked.xml","a weapon set change keeps the link");
        early.SetImport("Set 1\tBryn\tDawn\tpc");
        expect(early.PobPath==null,"a different character clears the link");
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
    // drawn is what the frame shows; text is what OCR returned. A row that
    // OCR dropped still leaves its pixels on the card.
    static Item Detailed(Model model,string[] text,bool yellow=true,bool missed=false,bool clipped=false,string[] drawn=null,bool plain=false){
        var crop=new Rectangle(12,clipped?0:10,480,500);
        drawn=drawn ?? text;
        using(var frame=new Bitmap(510,530)){
            Func<string[],Fragment[]> boxes=lines=>{
                var used=new bool[drawn.Length];
                return lines.Select(s=>{
                    int i=Enumerable.Range(0,drawn.Length).First(k=>!used[k] && drawn[k]==s);
                    used[i]=true;
                    return new Fragment{Text=s,Box=new Rectangle(45,10+i*30,390,18)};
                }).ToArray();
            };
            var rows=boxes(text);
            var shown=boxes(drawn);
            using(var g=Graphics.FromImage(frame))
            using(var font=new Font("Arial",13,GraphicsUnit.Pixel))
            using(var bold=new Font("Arial",13,FontStyle.Bold,GraphicsUnit.Pixel)){
                g.Clear(Color.Black);
                g.TranslateTransform(crop.X,crop.Y);
                // The game draws the rare name in a heavier face than the rows. Draw it
                // without antialiasing: Windows' grey edge pixels otherwise outnumber the
                // solid yellow ones on short names (the check frame, not game pixels).
                foreach(var r in shown){
                    g.TextRenderingHint=r==shown[0]?System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit:
                        System.Drawing.Text.TextRenderingHint.SystemDefault;
                    g.DrawString(r.Text,r==shown[0]?bold:font,yellow && r==shown[0]?Brushes.Yellow:Brushes.White,r.Box);
                }
                if(missed)g.FillRectangle(Brushes.White,80,91,70,4);
            }
            Item item=model.Read(rows,Build.Defaults()[0]);
            model.VerifyCandidate(item,rows,frame,crop,plain);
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
    // One complete generated card per step 1 slot. Rolls are real tiers from rolls.tsv.
    static readonly string[][] cards={
        advanced,
        new[]{"Grim Torc","Jade Amulet","Amulet","Requires Level 65",
            "+9 (7-10) to Dexterity","+110 (100-119) to maximum Life","+38 (36-40)% to Cold Resistance"},
        new[]{"Doom Cord","Heavy Belt","Belt","Requires Level 65",
            "+160 (150-174) to maximum Life","+38 (36-40)% to Fire Resistance","+32 (31-33) to Strength"},
        new[]{"Storm Brow","Felt Cap","Helmet","Quality: +20%","Evasion Rating: 310","Requires: Level 65, 40 Dex",
            "+160 (150-174) to maximum Life","+190 (177-207) to Evasion Rating","95 (92-100)% increased Evasion Rating"},
        new[]{"Gale Hide","Leather Vest","Body Armour","Quality: +20%","Evasion Rating: 800","Item Level: 82",
            "Requires: Level 75, 80 Dex","+205 (200-214) to maximum Life","+43 (41-45)% to Lightning Resistance"},
        new[]{"Rift Grip","Suede Bracers","Gloves","Evasion Rating: 150","Requires: Level 60, 50 Dex",
            "15 (14-16)% increased Attack Speed","+500 (451-550) to Accuracy Rating"},
        // Two-number row (step 2, PR B): Icy is (5-6) to (9-11) in PoB, sum 14-17 in rolls.tsv.
        new[]{"Frost Grip","Suede Bracers","Gloves","Evasion Rating: 150","Requires: Level 60, 50 Dex",
            "Adds 6(5-6) to 10(9-11) Cold Damage to Attacks","+500 (451-550) to Accuracy Rating"},
        // card-v2 (step 2, PR C). Numbers are PoB 0.26.0's for these cards: Adherent Bow 35-59 base,
        // 120% increased and Q20 gives 92-156; Greatbow 33-68 at Q40 gives 102-209.
        new[]{"Storm Branch","Adherent Bow","Bow","Quality: +20%","Physical Damage: 92-156","Chaos Damage: 14-32",
            "Critical Hit Chance: 5.00%","Attacks per Second: 1.20","Requires: Level 59, 104 Dex",
            "120 (110-134)% increased Physical Damage","+500 (451-550) to Accuracy Rating"},
        new[]{"Winter Branch","Greatbow","Bow","Quality: +40%","Physical Damage: 102-209","Critical Hit Chance: 6.50%",
            "Attacks per Second: 1.10","Requires: Level 58, 66 Str, 66 Dex","+20% to Maximum Quality","50% reduced Projectile Range",
            "120 (110-134)% increased Physical Damage","+500 (451-550) to Accuracy Rating"},
        new[]{"Grim Sheath","Broadhead Quiver","Quiver","Requires: Level 65","Adds 1 to 3 Physical Damage to Attacks",
            "Adds 6(5-6) to 10(9-11) Cold Damage to Attacks","+500 (451-550) to Accuracy Rating"},
        new[]{"Gale Stride","Laced Boots","Boots","Quality: +12%","Evasion Rating: 260","Requires: Level 65, 17 Dex",
            "+110 (100-119) to maximum Life","+38 (36-40)% to Cold Resistance","+150 (147-176) to Evasion Rating"},
    };
    // The same cards as plain Shift prints them: no roll ranges, no item level.
    static string[] PlainCard(string[] card){
        return card.Where(s=>!s.StartsWith("Item Level")).Select(s=>System.Text.RegularExpressions.Regex.Replace(s,@"\s*\(\d+-\d+\)","")).ToArray();
    }
    static Item Plain(Model model,string[] text,string[] drawn=null,bool clipped=false,bool yellow=true){
        return Detailed(model,text,yellow,false,clipped,drawn,true);
    }
    // card-plain (plain Shift judged by the linked character): every slot's
    // generated card proven row by row, and every way a row can go missing refused.
    static void PlainCards(Model model,Action<bool,string> expect){
        Func<Item,bool> proven=i=>i!=null && i.CardProof!=null && i.CardProof[0]=="card-plain";
        foreach(var full in new[]{advanced}.Concat(cards)){
            var card=PlainCard(full);
            string slot=card[2];
            var item=Plain(model,card);
            int mods=card.Count(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"^(?:[+]?[1-9][0-9]{0,2}%? [a-zA-Z ]+|Adds [1-9][0-9]{0,3} to [1-9][0-9]{0,3} [a-zA-Z ]+)$"));
            expect(proven(item) && item.CardProof.Skip(item.Slot=="bows" || item.Slot=="quivers"?16:10).All(t=>t=="p") &&
                item.CardProof.Length==(item.Slot=="bows" || item.Slot=="quivers"?16:10)+mods,"plain card proven: "+slot);
            if(!proven(item))continue;
            for(int drop=0;drop<card.Length;drop++){
                if(drop==2)continue;
                expect(!proven(Plain(model,card.Where((s,i)=>i!=drop).ToArray(),card)),slot+" plain card dropped row "+drop);
            }
            foreach(var extra in new[]{"Sockets: S","Corrupted","-15% to Fire Resistance","+10 (1-2) to Dexterity","1.5% of Damage Leeched as Life"})
                expect(!proven(Plain(model,card.Concat(new[]{extra}).ToArray())),slot+" plain card unexpected row "+extra);
            expect(!proven(Plain(model,card,clipped:true)),slot+" plain card clipped");
            expect(!proven(Plain(model,card,yellow:false)),slot+" plain card non-rare title");
            // The detailed proof never accepts a plain card, and the plain proof never a detailed one.
            expect(Detailed(model,card).CardProof==null,slot+" plain rows cannot pass the Shift + Alt proof");
            expect(!proven(Plain(model,full)) || full.All(s=>!s.Contains("(")),slot+" a range row is not a plain card");
        }
        var helmet=PlainCard(cards.First(c=>c[2]=="Helmet"));
        expect(string.Join("|",Plain(model,helmet).CardProof)=="card-plain|helmets|65|0|40|0|20|0|310|0|p|p|p","plain helmet fields");
        var bow=Plain(model,PlainCard(cards.First(c=>c[0]=="Storm Branch")));
        expect(proven(bow) && string.Join("|",bow.CardProof.Take(16))=="card-plain|bows|59|0|104|0|20|0|0|0|92|156|0|14-32|500|120",
            "plain bow carries its printed weapon numbers");
    }
    // The owner's verdict rule and the banner it writes (plan picture 4 and 5).
    static void Judging(Model model,Action<bool,string> expect){
        expect(PobJudge.Swap(2.0,-1.0) && PobJudge.Swap(-1.0,2.0) && PobJudge.Swap(6.2,1.4),"up 2% and the other not down more than 1%: swap");
        expect(!PobJudge.Swap(1.9,1.9) && !PobJudge.Swap(3.0,-1.1) && !PobJudge.Swap(-1.1,5.0) && !PobJudge.Swap(0.4,-0.2),"anything else keeps yours");
        var a=PobJudge.Parse("PoB map · Ice Shot DPS +6.2% · EHP +1.4%");
        expect(a!=null && a.Skill=="Ice Shot" && a.Dps==6.2 && a.Ehp==1.4 && !a.NewItem,"worker result line");
        var b=PobJudge.Parse("PoB map · new item · Ice Shot (in range) DPS -4.0% · EHP +0.5%");
        expect(b!=null && b.NewItem && b.Dps==-4.0 && b.Skill=="Ice Shot","new item, in range");
        foreach(var bad in new[]{null,"","PoB unavailable · No verified saved pair",PobJudge.WornNotSaved,"PoB map · Ice Shot DPS +6% · EHP +1.4%",
            "PoB map · Ice Shot DPS +6.2% · EHP +1.4% extra"})
            expect(PobJudge.Parse(bad)==null,"not a result: "+(bad??"null"));
        expect(PobJudge.Detail(a,true,null)=="Ice Shot damage +6.2% · toughness +1.4%.","swap reason");
        expect(PobJudge.Detail(b,false,null)=="Worse for you: Ice Shot damage −4.0% · toughness +0.5%.","worse reason");
        expect(PobJudge.Detail(PobJudge.Parse("PoB map · Ice Shot DPS +3.0% · EHP -2.1%"),false,null)==
            "A trade: Ice Shot damage +3.0% · toughness −2.1%.","trade reason");
        expect(PobJudge.Detail(PobJudge.Parse("PoB map · Ice Shot DPS +0.4% · EHP -0.2%"),false,null)==
            "No real difference: Ice Shot damage +0.4% · toughness −0.2%.","no real difference");
        expect(PobJudge.Detail(PobJudge.Parse("PoB map · Ice Shot DPS +1.5% · EHP +0.5%"),false,null)==
            "Too small a gain: Ice Shot damage +1.5% · toughness +0.5%.","small gain");
        expect(PobJudge.NotJudged(PobJudge.NoLink)=="Your priorities' answer · no character linked","no character linked");
        expect(PobJudge.Fallback(PobJudge.WornNotSaved,"body armours")==
            "your worn body armour isn't in your save and its card couldn't be checked","worn not in the save, card unproven");
        expect(PobJudge.Kind("PoB map · worn card · Ice Shot DPS +2.5% · EHP +0.1%")=="answer, worn from its card" &&
            PobJudge.Kind("PoB map · Ice Shot DPS +2.5% · EHP +0.1%")=="answer" && PobJudge.Kind(null)=="PoB unavailable" &&
            PobJudge.Kind(PobJudge.SpareNotProven)=="spare not proven","press log kind of a worker reply, no numbers");
        var c=PobJudge.Parse("PoB map · worn card · new item · Ice Shot DPS +2.5% · EHP +0.1%");
        expect(c!=null && c.WornCard && c.NewItem && PobJudge.By("Level 70 Deadeye, saved 3 h ago","boots")==
            "Judged by Path of Building with your Level 70 Deadeye, saved 3 h ago · your boots from this card","worn item taken from its card");
        expect(PobJudge.Fallback("PoB unavailable · Local engine missing","boots")=="Path of Building didn't answer","engine missing");
        expect(PobJudge.Character(new PobLink.Info{Level=70,Class="Deadeye",Saved=new DateTime(2026,12,13,12,0,0,DateTimeKind.Utc)},
            new DateTime(2026,12,15,13,0,0,DateTimeKind.Utc))=="Level 70 Deadeye, saved 2 days ago","character line");
        // A plain pair, worn boots known, linked character.
        var early=Build.Defaults()[0];
        early.PobPath="linked.xml";
        var worn=model.Read(new[]{"Winter Step","Bound Boots","20% increased Movement Speed","+63 to maximum Life","+38% to Fire Resistance"},early);
        var spare=model.Read(new[]{"Light Step","Bound Boots","20% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance"},early);
        var slow=model.Read(new[]{"Dull Step","Bound Boots","10% increased Movement Speed","+120 to maximum Life","+40% to Fire Resistance"},early);
        Func<Item,Comparison> pair=next=>Comparison.Match(worn,next,true,false,early,Rectangle.Empty);
        var p=pair(spare);
        expect(p!=null && p.Checklist.Plain && p.Verdict!=null && p.Verdict.Checking && p.Verdict.Reserve &&
            p.Verdict.Headline==PobJudge.Checking && p.Verdict.Tone==VerdictBanner.Amber &&
            p.Verdict.Basis=="Until it answers, this is your priorities' answer.","plain pair waits for the character");
        // No answer on the cards while checking: no green tag, no KEEP WEARING.
        expect(p.TagParts(-1).Count==1 && p.TagParts(-1)[0].Key=="Yours" && p.TagParts(1)[0].Key=="Spare","checking: the cards name yours and the spare only");
        int height=p.Verdict.Height;
        var log=p.Judge("PoB map · Ice Shot DPS +0.3% · EHP +2.6%","Level 70 Deadeye, saved 2 days ago");
        expect(p.Verdict.Kind==GearVerdict.Replace && p.Verdict.Title==VerdictBanner.Swap && p.Verdict.Winner==1 &&
            p.Verdict.Detail=="Ice Shot damage +0.3% · toughness +2.6%." &&
            p.Verdict.Basis=="Judged by Path of Building with your Level 70 Deadeye, saved 2 days ago","character says swap");
        expect(log=="swap","press log line holds no numbers");
        expect(p.Verdict.Height==height && !p.Verdict.Checking && p.Verdict.Headline!=PobJudge.Checking,"the banner keeps the size it was placed with");
        p.Verdict.Tagged=true;
        expect(p.TagParts(1)[0].Key.StartsWith("SWAP TO THIS"),"the spare's tag follows the character");
        var q=pair(spare);
        q.Judge("PoB map · Ice Shot DPS +3.0% · EHP -2.1%",null);
        expect(q.Verdict.Kind==GearVerdict.Keep && q.Verdict.Title==VerdictBanner.Keep && q.Verdict.Winner==-1 &&
            q.Verdict.Basis=="Judged by Path of Building with your character","a trade keeps yours");
        var v=pair(slow);
        v.Judge("PoB map · Ice Shot DPS +4.0% · EHP +3.0%",null);
        expect(v.Verdict.Kind==GearVerdict.Keep && v.Verdict.Detail=="Ice Shot damage +4.0%, but you'd lose 10% movement speed.","movement speed keeps its veto");
        var w=pair(spare);
        string title=w.Verdict.Title,detail=w.Verdict.Detail;
        w.Judge(PobJudge.WornNotSaved,null);
        expect(w.Verdict.Title==title && w.Verdict.Detail==detail && !w.Verdict.Checking && w.Verdict.Unjudged &&
            w.Verdict.Basis=="Your priorities' answer · not judged by your character: your worn boots isn't in your save and its card couldn't be checked",
            "no answer keeps the priority verdict and says plainly the character did not judge it");
        expect(w.Verdict.Height==height,"a fallback keeps the size it was placed with");
        var n=pair(spare);
        n.Judge(PobJudge.Needs,null);
        expect(n.Verdict.Kind==GearVerdict.Keep && n.Verdict.Winner==-1 && n.Verdict.Detail=="Your character's attributes are too low for the spare.",
            "attributes too low keeps yours");
        var u=pair(spare);
        u.Judge(PobJudge.Unlinked,null);
        expect(u.Verdict.Unjudged && u.Verdict.Basis=="Your priorities' answer · not judged by your character: your saved character can't be read (see the tray)","unusable save");
        early.PobPath=null;
        var none=pair(spare);
        expect(none!=null && !none.Checklist.Plain && none.Checklist.SwapRequest==null &&
            none.Checklist.PlainSkip==PobJudge.NoLink && none.Verdict.Unjudged && !none.Verdict.Checking &&
            none.Verdict.Basis=="Your priorities' answer · no character linked" &&
            !none.Verdict.Reserve,"no character linked: today's verdict, said plainly");
        early.PobPath="linked.xml";
        // Each gate that keeps the character out names itself (press log and banner).
        var magic=model.Read(new[]{"Bound Boots","20% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance"},early);
        var noName=pair(magic);
        expect(noName!=null && !noName.Checklist.Plain && noName.Checklist.PlainSkip=="a card has no rare name FrostLens could read" && noName.Verdict!=null &&
            noName.Verdict.Basis=="Your priorities' answer · not judged by your character: a card has no rare name FrostLens could read","a card without a rare name says so");
        early.PobPath=null;
        var detailed=Comparison.Match(worn,spare,true,false,Build.Defaults()[0],Rectangle.Empty,true,true);
        expect(detailed.Verdict==null || detailed.Verdict.Basis==null,"Shift + Alt keeps its own PoB line");
    }
    static int FirstModifier(string[] card){
        return Array.FindIndex(card,s=>s.Contains("(") && !s.StartsWith("Requires"));
    }
    static void NewCandidate(Model model,Action<bool,string> expect){
        Func<Item,bool> rejected=i=>i==null || i.CardProof==null;
        var fresh=Detailed(model,advanced);
        expect(!rejected(fresh) && string.Join("|",fresh.CardProof)==
            "card-v1|rings|65|0|0|0|0|0|0|0|20-30:?|100-119:t|165-179:t|27-30:t|41-45:t|60-69:t|24-27:t","complete advanced rare ring");
        foreach(var card in cards){
            string slot=card[2];
            var item=Detailed(model,card);
            expect(!rejected(item) && item.CardRefusal==null,"complete card "+slot);
            if(rejected(item))continue;
            int first=FirstModifier(card);
            for(int drop=0;drop<card.Length;drop++){
                if(drop==2)continue; // Optional class caption. The exact base is mandatory.
                expect(rejected(Detailed(model,card.Where((s,i)=>i!=drop).ToArray(),drawn:card)),slot+" OCR dropped row "+drop);
            }
            foreach(var extra in new[]{"Quality: +20%","Sockets: S","Rune: cold","-15% to Fire Resistance","Corrupted","Unidentified",
                "+10 (1-2) to Dexterity"})
                expect(rejected(Detailed(model,card.Concat(new[]{extra}).ToArray())),slot+" unexpected row "+extra);
            var rows=(string[])card.Clone();
            rows[card.Length-1]=System.Text.RegularExpressions.Regex.Replace(card.Last(),@"^\+?(\d+)",m=>"+"+(int.Parse(m.Groups[1].Value)+400));
            var outside=Detailed(model,rows);
            expect(rejected(outside) && outside.CardRefusal=="1 row not proven",slot+" out-of-range roll names the row");
            expect(rejected(Detailed(model,card,false)),slot+" non-rare title");
            expect(rejected(Detailed(model,card,clipped:true)),slot+" clipped card");
            var stray=Detailed(model,card,missed:true);
            expect(rejected(stray),slot+" stray text pixels");
            rows=(string[])card.Clone();
            rows[first]="-"+card[first].TrimStart('+');
            expect(rejected(Detailed(model,rows)),slot+" a penalty row refuses the item, never dropped");
        }
        // Armour rows only on armour, each property once.
        var ring=advanced.Take(3).Concat(new[]{"Quality: +20%"}).Concat(advanced.Skip(3)).ToArray();
        expect(rejected(Detailed(model,ring)),"quality on a ring");
        var boots=cards.Last();
        var twice=boots.Take(5).Concat(new[]{"Evasion Rating: 261"}).Concat(boots.Skip(5)).ToArray();
        expect(rejected(Detailed(model,twice)),"defence printed twice");
        var guarded=boots.Take(5).Concat(new[]{"Energy Shield: 40"}).Concat(boots.Skip(5)).ToArray();
        var hybrid=Detailed(model,guarded);
        expect(!rejected(hybrid) && hybrid.CardProof[9]=="40","each printed defence goes to PoB");
        var needs=(string[])boots.Clone();
        needs[5]="Requires: Level 65, 17 Dex, 9 Str";
        expect(!rejected(Detailed(model,needs)) && Detailed(model,needs).CardProof[3]=="9","requirements in any order go to PoB");
        foreach(var change in new[]{"-110 (100-119) to maximum Life","+120 (100-119) to maximum Life",
            "+110 (90-120) to maximum Life","+110 to maximum Life"}){
            var rows=(string[])advanced.Clone();
            rows[5]=change;
            expect(rejected(Detailed(model,rows)),"uncertain explicit "+change);
        }
        // Two-number rows: each number in its own range, lows before highs, one tier at the item level.
        var grip=cards.First(c=>c[0]=="Frost Grip");
        var gripRow=Array.FindIndex(grip,x=>x.StartsWith("Adds "));
        expect(Detailed(model,grip).CardProof[10]=="5-6/9-11:t","two-number row carries its four endpoints");
        foreach(var change in new[]{"Adds 7(5-6) to 10(9-11) Cold Damage to Attacks","Adds 6(5-6) to 12(9-11) Cold Damage to Attacks",
            "Adds 10(9-11) to 6(5-6) Cold Damage to Attacks","Adds 6 to 10(9-11) Cold Damage to Attacks",
            "Adds 6 to 10 Cold Damage to Attacks","Adds 6(5-6) to 10(9-12) Cold Damage to Attacks",
            "Adds 6(6-5) to 10(9-11) Cold Damage to Attacks","Adds 6(5-6) to 10(9-11) Cold Damage"}){
            var rows=(string[])grip.Clone();
            rows[gripRow]=change;
            expect(rejected(Detailed(model,rows)),"two-number row "+change);
        }
        var early=grip.Take(4).Concat(new[]{"Item Level: 10"}).Concat(grip.Skip(4)).ToArray();
        expect(rejected(Detailed(model,early)),"two-number tier above the item level");
        var fixedSide=(string[])grip.Clone();
        fixedSide[gripRow]="Adds 1 to 5(4-6) Lightning Damage to Attacks";
        var humming=Detailed(model,fixedSide);
        expect(!rejected(humming) && humming.CardProof[10]=="1-1/4-6:t","a side with one value prints without a range");
        // card-v2: bows and quivers carry their printed properties and fixed implicits ("=").
        Func<string,string[]> card2=name=>cards.First(c=>c[0]==name);
        expect(string.Join("|",Detailed(model,card2("Storm Branch")).CardProof)==
            "card-v2|bows|59|0|104|0|20|0|0|0|92|156|0|14-32|500|120|110-134:t|451-550:t","bow proof");
        expect(string.Join("|",Detailed(model,card2("Winter Branch")).CardProof)==
            "card-v2|bows|58|66|66|0|40|0|0|0|102|209|0|0|650|110|=|=|110-134:t|451-550:t","Greatbow proof keeps the range penalty");
        expect(string.Join("|",Detailed(model,card2("Grim Sheath")).CardProof)==
            "card-v2|quivers|65|0|0|0|0|0|0|0|0|0|0|0|0|0|=|5-6/9-11:t|451-550:t","quiver proof");
        foreach(var change in new[]{"Critical Hit Chance: 5.0%","Attacks per Second: 1.2","Physical Damage: 92","Chaos Damage: 32-14"}){
            var rows=card2("Storm Branch").Select(x=>x.StartsWith(change.Split(':')[0])?change:x).ToArray();
            expect(rejected(Detailed(model,rows)),"bow property "+change);
        }
        var noCrit=card2("Storm Branch").Where(x=>!x.StartsWith("Critical")).ToArray();
        expect(rejected(Detailed(model,noCrit)),"a bow card without its critical hit chance");
        var elemental=card2("Storm Branch").Select(x=>x.StartsWith("Chaos")?"Elemental Damage: 6-10, 1-20":x).ToArray();
        var elementalBow=Detailed(model,elemental);
        expect(!rejected(elementalBow) && elementalBow.CardProof[12]=="6-10,1-20" && elementalBow.CardProof[13]=="0","elemental pairs as printed");
        var late=card2("Winter Branch").ToList();
        late.RemoveAt(9);
        late.Add("50% reduced Projectile Range");
        expect(rejected(Detailed(model,late.ToArray())),"a fixed implicit after a tiered row");
        var bowWorn=model.Read(new[]{"Old Branch","Adherent Bow","100% increased Physical Damage","10% increased Attack Speed"},Build.Defaults()[0]);
        var bowRequest=PobSwap.Request("build.xml",bowWorn,Detailed(model,card2("Winter Branch")));
        expect(bowRequest.Contains("[\"Winter Branch\",\"Greatbow\",\"+20% to Maximum Quality\""),"a Greatbow card sends rows only; the proof carries quality and damage");
        var seven=advanced.Concat(new[]{"+20 (18-21) to Strength"}).ToArray();
        expect(rejected(Detailed(model,seven)),"seven explicit rows");
        var low=advanced.Take(3).Concat(new[]{"Item Level: 15"}).Concat(advanced.Skip(3)).ToArray();
        expect(rejected(Detailed(model,low)),"item level below roll tier");
        expect(rejected(Detailed(model,advanced,false)),"non-rare title");
        expect(rejected(Detailed(model,advanced,missed:true)),"unaccounted quality pixels");
        expect(rejected(Detailed(model,advanced,clipped:true)),"clipped tooltip");
        var generic=model.Read(new[]{"Winter Branch","Bow","+20% to Maximum Quality",
            "150% increased Physical Damage","Adds 20 to 40 Physical Damage","15% increased Attack Speed"},false);
        expect(generic!=null && !generic.ExactBase && generic.CardProof==null,"generic Bow cannot identify a Greatbow");
        var build=Build.Defaults()[0];
        build.PobPath="build.xml";
        var worn=model.Read(new[]{"Storm Branch","Snakewood Shortbow","60% increased Physical Damage",
            "Adds 10 to 20 Physical Damage","10% increased Attack Speed"},build);
        var pair=Comparison.Match(worn,generic,true,false,build,Rectangle.Empty,true,true);
        expect(pair==null || pair.Checklist.SwapRequest==null,"no PoB request for an omitted base");
        // The request carries the proof, or the reader's reason, never a filled value.
        var oldBoots=model.Read(new[]{"Old Stride","Laced Boots","+90 to maximum Life","+30% to Fire Resistance"},build);
        var newBoots=Detailed(model,boots);
        var request=PobSwap.Request("build.xml",oldBoots,newBoots);
        expect(request.Contains("\"card-v1\",\"boots\",\"65\",\"0\",\"17\",\"0\",\"12\",\"0\",\"260\",\"0\""),"boots proof reaches the request");
        var wornBoots=model.Read(new[]{"Old Stride","Laced Boots","Quality: +20%","Evasion Rating: 300",
            "+90 to maximum Life","+30% to Fire Resistance"},build);
        expect(wornBoots!=null && wornBoots.Quality=="20","worn quality read for the saved match");
        var paired=PobSwap.Request("build.xml",wornBoots,newBoots);
        expect(paired.Contains("[\"Old Stride\",\"Laced Boots\",\"Quality: +20%\"") &&
            paired.Contains("[\"Gale Stride\",\"Laced Boots\",\"+110 to Maximum Life\""),"quality in worn evidence, in the proof for a new card");
        var refused=Detailed(model,boots.Where((s,i)=>i!=boots.Length-1).ToArray(),drawn:boots);
        expect(PobSwap.Request("build.xml",oldBoots,refused).Contains("\"card-none\",\"card not fully read\""),"refusal reason reaches the request");
    }
    static Item Ring(string text){
        var lines=text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        var ring=new Item{Name=lines[1],Base=lines[2]};
        foreach(var line in lines.Skip(5))ring.Stats.Add(new Stat{Text=line});
        return ring;
    }
    // A saved PoB item: name, base, the Quality header and the modifier lines.
    static Item Saved(string text,string slot){
        var lines=text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
        var item=new Item{Name=lines[1],Base=lines[2],Slot=slot};
        var quality=lines.FirstOrDefault(l=>l.StartsWith("Quality: "));
        if(quality!=null && quality!="Quality: 0")item.Quality=quality.Substring(9);
        int start=Array.FindIndex(lines,l=>l.StartsWith("Implicits: "))+1;
        foreach(var line in lines.Skip(start))item.Stats.Add(new Stat{Text=line});
        return item;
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
            detail.Checklist.SwapRequest.Contains("card-v1"),"verified new ring reaches worker");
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
            var different=detail.Checklist.SwapRequest.Replace("card-v1","unknown");
            expect(session.Run(different,CancellationToken.None).Contains("unavailable"),"different proof cannot reuse the result");
        }
        expect(!Directory.Exists(scratch),"worker retirement removes interrupted XML snapshots");
        Console.WriteLine(result);
        expect(result.Contains("Spark") && result.Contains("EHP -2.1%"),"new ring absent from saved XML");
        expect(PobSwap.Fingerprint(build.PobPath)==hash,"saved file unchanged");
        // A two-number row checked against PoB's own modifier data.
        var adds=(string[])advanced.Clone();
        adds[10]="Adds 6(5-6) to 10(9-11) Cold Damage to Attacks";
        var addsRing=Detailed(model,adds);
        expect(addsRing!=null && addsRing.CardProof!=null && addsRing.CardProof.Last()=="5-6/9-11:t","two-number ring row proven by the reader");
        string two=PobSwap.Run(PobSwap.Request(build.PobPath,old,addsRing),CancellationToken.None);
        Console.WriteLine(two);
        expect(two.StartsWith("PoB map · new item · ") && two.Contains("Spark"),"two-number row found once in PoB's modifier data");
        addsRing.CardProof[addsRing.CardProof.Length-1]="5-6/9-12:t";
        expect(PobSwap.Run(PobSwap.Request(build.PobPath,old,addsRing),CancellationToken.None)
            .Contains("unavailable"),"four endpoints PoB does not have");
        var partial=Detailed(model,advanced.Take(advanced.Length-1).ToArray(),drawn:advanced);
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
        // Worn gloves saved with Energy Shield and Quality: 20 headers, as PoB writes armour.
        path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{
            string gloves=System.Text.RegularExpressions.Regex.Match(xml,@"<Item id=""28""[^>]*>([^<]*)<").Groups[1].Value.Trim();
            expect(gloves.Contains("Quality: 20") && gloves.Contains("Energy Shield: "),"worn gloves carry PoB header lines");
            string spare=gloves.Replace("Arcane Grip","Winter Grip").Replace("+149 to maximum Life","+120 to maximum Life");
            File.WriteAllText(path,xml.Replace("<ItemSet ","<Item id=\"42\">"+spare+"</Item><ItemSet "),new UTF8Encoding(false));
            string before=PobSwap.Fingerprint(path);
            var worn=Saved(gloves,"gloves");
            var next=Saved(spare,"gloves");
            string answer=PobSwap.Run(PobSwap.Request(path,worn,next),CancellationToken.None);
            Console.WriteLine(answer);
            expect(answer.StartsWith("PoB map · ") && answer.Contains("Spark"),"worn armour with quality matches its card");
            worn.Quality="19";
            expect(PobSwap.Run(PobSwap.Request(path,worn,next),CancellationToken.None)
                .Contains("unavailable"),"worn quality must equal the printed row");
            expect(PobSwap.Fingerprint(path)==before,"worn-quality copy unchanged");
        }finally{File.Delete(path);}
        // Worn helmet saved with a filled Perfect Mind Rune ({enchant}{rune} and Bonded lines),
        // against a fresh armour card that only frostCard can prove (no saved copy).
        string helmet=System.Text.RegularExpressions.Regex.Match(xml,@"<Item id=""37""[^>]*>([^<]*)<").Groups[1].Value.Trim();
        expect(helmet.Contains("Rune: Perfect Mind Rune") && helmet.Contains("{enchant}{rune}+50 to maximum Mana"),
            "worn helmet carries a filled rune");
        var wornHelmet=model.Read(new[]{"Mind Crown","Ancestral Tiara","Quality: +20%","Energy Shield: 246",
            "Requires: Level 80, 115 Int","+50 to maximum Mana","+96 to maximum Energy Shield","+149 to maximum Mana",
            "+174 to maximum Life","+36 to Intelligence","+45% to Fire Resistance","27% increased Energy Shield Recharge Rate"},build);
        expect(wornHelmet!=null && wornHelmet.Quality=="20" && wornHelmet.Stats.Any(x=>x.Text=="+50 to Maximum Mana"),
            "reader keeps a rune row without a roll range");
        // Beaded Circlet (PoB: 35 energy shield, Level 16, 25 Int): (35+30)*1.2 = 78. The fixture
        // character has 55 Int without a helmet, short of an Ancestral Tiara's 115.
        var crown=Detailed(model,new[]{"Frost Circlet","Beaded Circlet","Helmet","Quality: +20%","Energy Shield: 78",
            "Requires: Level 16, 25 Int","+30 (25-30) to maximum Energy Shield","+35 (30-39) to maximum Life",
            "+13 (11-15)% to Fire Resistance","+10 (9-12) to Intelligence"});
        expect(crown!=null && crown.CardProof!=null && crown.CardProof[9]=="78","fresh helmet card proven by the reader");
        string runed=PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,crown),CancellationToken.None);
        Console.WriteLine(runed);
        expect(runed.StartsWith("PoB map · new item · ") && runed.Contains("Spark"),"fresh armour card through frostCard, worn helmet with a rune");
        crown.CardProof[9]="79";
        expect(PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,crown),CancellationToken.None)
            .Contains("unavailable"),"printed energy shield must equal PoB's");
        crown.CardProof[9]="78";
        // card-plain through real PoB: the same helmet as plain Shift prints it.
        var plainCrown=Plain(model,new[]{"Frost Circlet","Beaded Circlet","Helmet","Quality: +20%","Energy Shield: 78",
            "Requires: Level 16, 25 Int","+30 to maximum Energy Shield","+35 to maximum Life","+13% to Fire Resistance","+10 to Intelligence"});
        expect(plainCrown!=null && plainCrown.CardProof!=null && plainCrown.CardProof[0]=="card-plain","plain helmet card proven by the reader");
        string plainAnswer=PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,plainCrown,true),CancellationToken.None);
        Console.WriteLine("plain: "+plainAnswer);
        expect(plainAnswer.StartsWith("PoB map · new item · ") && PobJudge.Parse(plainAnswer)!=null,"plain helmet judged by the character");
        var tooHigh=Plain(model,new[]{"Frost Circlet","Beaded Circlet","Helmet","Quality: +20%","Energy Shield: 78",
            "Requires: Level 16, 25 Int","+30 to maximum Energy Shield","+35 to maximum Life","+63% to Fire Resistance","+10 to Intelligence"});
        expect(PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,tooHigh,true),CancellationToken.None)==PobJudge.SpareNotProven,
            "a plain roll no tier can hold is refused");
        wornHelmet.Stats.RemoveAll(x=>x.Text=="+50 to Maximum Mana");
        string notSaved=PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,plainCrown,true),CancellationToken.None);
        Console.WriteLine("worn not saved: "+notSaved);
        expect(notSaved==PobJudge.WornNotSaved,"plain Shift names a worn item that isn't the saved one and has no proven card");
        // A gear change since the save: the worn helmet comes from its own plain card instead.
        var newWorn=Plain(model,new[]{"Glow Circlet","Beaded Circlet","Helmet","Quality: +20%","Energy Shield: 72",
            "Requires: Level 16, 25 Int","+25 to maximum Energy Shield","+31 to maximum Life","+12% to Fire Resistance","+9 to Intelligence"});
        expect(newWorn!=null && newWorn.CardProof!=null && newWorn.CardProof[0]=="card-plain","plain worn helmet card proven by the reader");
        string fromCard=PobSwap.Run(PobSwap.Request(build.PobPath,newWorn,plainCrown,true),CancellationToken.None);
        Console.WriteLine("worn card: "+fromCard);
        var judged=PobJudge.Parse(fromCard);
        expect(judged!=null && judged.WornCard && judged.NewItem,"worn item not in the save judged from its own card");
        expect(PobSwap.Run(PobSwap.Request(build.PobPath,wornHelmet,crown),CancellationToken.None)
            .Contains("unavailable"),"worn card missing its rune row");
        expect(PobSwap.Fingerprint(build.PobPath)==hash,"saved file unchanged after the rune checks");
        Weapons(model,fixtures,expect);
    }
    // card-v2 through real PoB: the public bow and quiver build with a plain rare bow
    // in Weapon 1 and a rare quiver in Weapon 2 (the fixture's own have fractured,
    // desecrated, unique and corrupted lines, which never match).
    const string plainBow="Rarity: RARE\nRiver Branch\nAdherent Bow\nItem Level: 68\nImplicits: 0\n100% increased Physical Damage\nAdds 10 to 20 Physical Damage\n10% increased Attack Speed";
    const string plainQuiver="Rarity: RARE\nOld Sheath\nBroadhead Quiver\nItem Level: 70\nImplicits: 1\nAdds 1 to 3 Physical Damage to Attacks\n+90 to maximum Life";
    static Item Plain(string text,string slot){
        var lines=text.Split('\n');
        var item=new Item{Name=lines[1],Base=lines[2],Slot=slot};
        int start=Array.FindIndex(lines,l=>l.StartsWith("Implicits: "))+1;
        foreach(var line in lines.Skip(start))item.Stats.Add(new Stat{Text=line});
        return item;
    }
    static void Weapons(Model model,string fixtures,Action<bool,string> expect){
        string xml=File.ReadAllText(Path.Combine(fixtures,"builds","public_corpus","core04_bow_quiver.xml"));
        Func<string,string,string> swapItem=(id,text)=>System.Text.RegularExpressions.Regex.Replace(xml,
            "<Item id=\""+id+"\">.*?</Item>","<Item id=\""+id+"\">"+text+"</Item>",System.Text.RegularExpressions.RegexOptions.Singleline);
        xml=swapItem("19",plainBow);
        xml=swapItem("25",plainQuiver);
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{
            File.WriteAllText(path,xml,new UTF8Encoding(false));
            string before=PobSwap.Fingerprint(path);
            var bow=Plain(plainBow,"bows");
            var quiver=Plain(plainQuiver,"quivers");
            Func<string[],Item> card=name=>Detailed(model,cards.First(c=>c[0]==name[0]));
            foreach(var name in new[]{"Storm Branch","Winter Branch","Grim Sheath"}){
                var next=card(new[]{name});
                expect(next!=null && next.CardProof!=null,"card-v2 proven by the reader: "+name);
                if(next==null || next.CardProof==null)continue;
                var worn=name=="Grim Sheath"?quiver:bow;
                string answer=PobSwap.Run(PobSwap.Request(path,worn,next),CancellationToken.None);
                Console.WriteLine(name+": "+answer);
                expect(answer.StartsWith("PoB map · new item · ") && (name!="Winter Branch" || answer.Contains("(in range)")),
                    "new "+name+" through PoB's own numbers");
                // One printed number off: for a bow the physical damage, for a quiver a tier PoB does not have.
                int field=name=="Grim Sheath"?next.CardProof.Length-2:10;
                next.CardProof[field]=name=="Grim Sheath"?"5-6/9-12:t":(int.Parse(next.CardProof[10])-1).ToString();
                expect(PobSwap.Run(PobSwap.Request(path,worn,next),CancellationToken.None).Contains("unavailable"),
                    "a number PoB does not compute: "+name);
            }
            expect(PobSwap.Fingerprint(path)==before,"bow and quiver copy unchanged");
        }finally{File.Delete(path);}
    }
}
