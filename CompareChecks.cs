using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static void UtilityChecks(Model model){
        var b=Build.Defaults()[0];
        Func<string[],Item> read=lines=>model.Read(lines,b);
        foreach(var title in new[]{"ULTIMATE LIFE FLASK","ULTIMATE MANA FLASK","THAWING CHARM"}){
            using(var frame=Boots(false,20,false,utility:title)){
                var mouse=new Point(1530,526);
                var area=Detect.Single(frame,mouse,frame.Height);
                var item=area.IsEmpty?null:WornReader.Read(frame,area,model,b).Result;
                var key=title.Contains("CHARM")?"Duration (s)":title.Contains("LIFE")?"Life recovered":"Mana recovered";
                Expect(item!=null && Utility.Supports(item.Slot) && item.Matched>=2,"utility OCR "+title);
                var pair=Comparison.Read(frame,mouse,model,b,true,true).Result;
                Expect(pair!=null && pair.Keys.Contains(key) && pair.Verdict==null,"utility comparison OCR "+title);
            }
        }
        var life=read(new[]{"Dense Ultimate Life Flask of the Constant","Recovers 920 Life over 2.00 Seconds",
            "Consumes 10 of 75 Charges on use","Currently has 30 Charges","41% increased Recovery rate","25% increased Charges gained"});
        Expect(life!=null && life.Slot=="life flasks" && life.Base=="Ultimate Life Flask" &&
            life.Matched==3 && life.Focus.Contains("life"),"Alt life flask checklist and magic title");
        var mana=read(new[]{"Ultimate Mana Flask","Recovers 310 Mana over 3 Seconds","Consumes 10 of 75 Charges on use"});
        var charm=read(new[]{"Thawing Charm","Lasts 3 Seconds","Consumes 40 of 40 Charges on use",
            "Immune to Freeze","Used when you become Frozen","Gains 0.2 Charges per Second"});
        Expect(mana.Slot=="mana flasks" && mana.Matched==2,"Alt mana recovery");
        Expect(charm.Slot=="charms" && charm.Matched==3 && charm.Focus.Contains("trigger"),"Alt charm checklist");
        foreach(var item in new[]{life,mana,charm}){
            Expect(GearScore.Rate(item,b)==null && Reference.Read(item)==null,"no fit or saved utility reference");
            var metrics=Reference.Read(item,true);
            Expect(metrics.Get("Charges per use")!=null && metrics.Get("Max charges")!=null,"charge cost and capacity");
        }
        Expect(Reference.Read(life,true).Get("Life recovered")=="920" && Reference.Read(life,true).Get("Recovery (s)")=="2" &&
            Reference.Read(life,true).Get("Charges gained")=="25%","flask totals and modifier stay separate");
        Expect(Reference.Read(charm,true).Get("Charges/sec")=="0.2","charm passive charge gain");
        var other=read(new[]{"Staunching Charm","Lasts 3 Seconds","Consumes 30 of 40 Charges on use"});
        var second=read(new[]{"Thawing Charm of the Wide","Lasts 3.6 Seconds","Consumes 40 of 50 Charges on use",
            "20% increased Duration","25% increased maximum Charges"});
        var smaller=read(new[]{"Lesser Life Flask","Recovers 50 Life over 3 Seconds","Consumes 10 of 60 Charges on use"});
        var smallerMana=read(new[]{"Medium Mana Flask","Recovers 70 Mana over 3 Seconds","Consumes 10 of 65 Charges on use"});
        foreach(bool detailed in new[]{false,true}){
            Func<Item,Item,Comparison> pair=(x,y)=>Comparison.Match(x,y,true,false,b,Rectangle.Empty,true,detailed);
            Expect(pair(life,mana)==null && pair(other,charm)==null && pair(life,charm)==null,"never mix utility types");
            Expect(pair(life,smaller).Keys.Contains("Life recovered") && pair(smallerMana,mana).Keys.Contains("Mana recovered"),"flask totals compared");
            var view=pair(charm,second);
            Expect(view.Keys.Contains("Duration (s)") && view.Keys.Contains("Max charges") && view.Checklist.Pick==null &&
                view.Verdict==null && view.Checklist.SwapRequest==null && !view.TrackEquipped(b),"same charm values without swapping or tracking");
            Expect(!detailed || view.Checklist.Reasons.Count>0,"detailed utility tradeoffs");
            var neutral=Comparison.Match(life,smaller,false,false,b,Rectangle.Empty,true,detailed,-1);
            Expect(!neutral.SideGuessed && neutral.Delta("Life recovered")=="" && neutral.Verdict==null,"no manual side for utilities");
            using(var frame=new Bitmap(1600,1000)){
                var box=view.Place(frame,new Point(1500,900));
                Expect(!box.IsEmpty,"utility comparison fits");
                using(var card=view.Render(box.Size))Expect(card.Width==box.Width,"utility renders offscreen");
            }
        }
        Expect(read(new[]{"Ultimate Life Flask","Recovers 200 Mana over 2 Seconds"})==null,"wrong resource rejected");
        Expect(read(new[]{"Ultimate Life Flask","Recovers 200 Mana over 2 Seconds","Consumes 10 of 75 Charges on use"})==null,
            "charge cost cannot rescue a contradictory flask");
        Expect(read(new[]{"Thawing Charm","Ruby Charm","Lasts 3 Seconds"})==null,"mixed charm cards");
        Expect(read(new[]{"Thawing Charm","Lasts ٢ Seconds"})==null,"unsupported digits rejected");
        Expect(read(new[]{"Charm","Lasts 3 Seconds"})==null,"no generic charm guess");
        Expect(read(new[]{"Thawing Charm","Currently has 20 Charges"})==null,"ignore transient charges");
        Expect(read(new[]{"Thawing Charm","Consumes 45 of 40 Charges on use"})==null,"reject impossible costs");
        var repeated=read(new[]{"Thawing Charm","Lasts 3 Seconds","Lasts 4 Seconds","Consumes 30 of 40 Charges on use"});
        Expect(Comparison.Match(repeated,second,true,false,b,Rectangle.Empty)==null,"no duplicate utility metrics");
        var belt=read(new[]{"Double Belt","Has 3 Charm Slots","+24 to Strength","+80 to maximum Life","+31% to Fire Resistance"});
        var fewer=read(new[]{"Fine Belt","Has 1 Charm Slot","+24 to Strength","+120 to maximum Life","+31% to Fire Resistance"});
        var belts=Comparison.Match(belt,fewer,true,false,b,Rectangle.Empty);
        Expect(belt.Matched==3 && belts.Keys.Contains("Charm slots") && belts.Delta("Charm slots")=="−2" &&
            belts.Verdict.Kind==GearVerdict.CheckFirst && belts.Verdict.Title==VerdictBanner.Keep && belts.Verdict.Detail.Contains("3 → 1"),"more life cannot hide lost belt slots");
        var unseen=read(new[]{"Fine Belt","+24 to Strength","+120 to maximum Life","+31% to Fire Resistance"});
        Expect(Comparison.Match(belt,unseen,true,false,b,Rectangle.Empty).Verdict.Detail.Contains("3 → check spare"),
            "missing belt slot count stays unknown");
    }
    static void PartialEquippedChecks(Model model){
        foreach(bool detailed in new[]{false,true})
        foreach(bool left in new[]{false,true}){
            var build=Build.Defaults()[0];
            var full=model.Read(new[]{"Dusk Stride","Bound Boots","30% increased Movement Speed",
                "+63 to maximum Life","+38% to Fire Resistance"},build);
            var partial=model.Read(new[]{"Dusk Stride","Bound Boots","+63 to maximum Life"},build);
            var other=model.Read(new[]{"Ash Stride","Bound Boots","15% increased Movement Speed","+63 to maximum Life"},build);
            Expect(build.Inspect("boots",full),"seed worn boots");
            Func<Item,Item,Comparison> compare=(worn,candidate)=>Comparison.Match(left?worn:candidate,left?candidate:worn,
                left,!left,build.Snapshot(),Rectangle.Empty,true,detailed);
            Expect(compare(full,other).Verdict.Title==VerdictBanner.Keep && compare(full,other).Verdict.Kind==GearVerdict.Keep,"complete 30 vs 15 speed");
            var uncertain=compare(partial,other);
            Expect(uncertain.Verdict.Title==VerdictBanner.Again && uncertain.Verdict.Detail.Contains("boots") &&
                uncertain.Checklist.Pick==null && uncertain.Checklist.Rows.Count==0 && uncertain.Keys.Length==0,
                "partial equipped boots cannot authorize a replacement, left="+left+" detailed="+detailed);
            var manual=Comparison.Match(partial,other,false,false,build.Snapshot(),Rectangle.Empty,true,detailed,-1);
            Expect(!manual.SideGuessed && manual.Checklist.Pick==null && !manual.TrackEquipped(build),"manual left also rejects incomplete reading");
            var disabled=Comparison.Match(partial,other,true,false,build.Snapshot(),Rectangle.Empty,false,detailed);
            Expect(disabled.Checklist.Pick==null && !disabled.Verdict.Detail.Contains("Alt") && disabled.Verdict.Next==null,"no disabled Alt prompt");
            Expect(build.SeenOnAlt("boots") && build.Saved("boots").Get("Move speed")=="30%","cancel before writeback");
            Expect(!uncertain.TrackEquipped(build) && build.NeedsCheck("boots") && build.Saved("boots")==null,"hide rejected reference");
            Expect(compare(partial,other).Checklist.Pick==null && !build.Inspect("boots",partial),"pending keeps completeness guard");
            Expect(compare(other,full).TrackEquipped(build) && build.Saved("boots").Get("Move speed")=="15%","different named pair can replace");
            var ring=model.Read(new[]{"Sun Band","Iron Ring","+50 to maximum Life","+30% to Cold Resistance"},build);
            var spare=model.Read(new[]{"Moon Band","Iron Ring","+70 to maximum Life","+32% to Cold Resistance"},build);
            Expect(build.Inspect("rings",ring) && build.Inspect("rings2",spare),"both ring positions confirmed");
            build.Ring=left?1:2;
            var rings=compare(ring,spare);
            Expect(rings.Checklist.Pick!=null && !rings.TrackEquipped(build) && build.SeenOnAlt("rings"),"ring caption has no write position");
            var shortRing=model.Read(new[]{"Sun Band","Iron Ring","+50 to maximum Life"},build);
            Expect(compare(shortRing,spare).Checklist.Pick==null && build.ForRing(1).SeenOnAlt("rings") &&
                build.ForRing(2).SeenOnAlt("rings"),"partial ring checks both without assigning one");
        }
    }
    static void AltMatchChecks(Model model){
        var build=Build.Defaults()[0];
        var rows=new[]{"Dusk Stride","Bound Boots","Evasion Rating: 279","20% increased Movement Speed",
            "+63 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"};
        Func<string[],Item> read=lines=>model.Read(lines,build);
        Func<Item,Item,Comparison> pair=(a,b)=>Comparison.Match(a,b,false,false,build,Rectangle.Empty);
        Action<Item,Item,string> neutral=(a,b,reason)=>{
            var result=pair(a,b);
            Expect(result!=null && result.Checklist.Pick==null && result.Delta("Life")=="" &&
                result.Verdict.Question && result.Verdict.Winner==0 && (result.Verdict.Title==VerdictBanner.Which || result.Verdict.Title==VerdictBanner.Again ||
                 result.Verdict.Title=="WORN ITEM UNKNOWN" && a.Slot=="rings"),reason);
        };
        var worn=read(rows);
        var faster=read(new[]{"Fleet March","Bound Boots","Evasion Rating: 345","30% increased Movement Speed",
            "+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        build.Remember(Reference.Read(worn));
        neutral(worn,faster,"a manual reference cannot establish the equipped side");
        using(var scene=Pair(false)){
            var manual=Comparison.Read(scene,new Point(1550,636),model,build,true,false,Comparison.UsualSide(scene.Size,new Point(1550,636))).Result;
            Expect(manual.SideGuessed && manual.Delta("Life")=="+42" && !manual.TrackEquipped(build),"opted in backpack layout");
            var unknown=Comparison.Read(scene,new Point(1430,500),model,build,true,false,Comparison.UsualSide(scene.Size,new Point(1430,500))).Result;
            Expect(unknown!=null && !unknown.SideGuessed && unknown.Checklist.Pick==null,"outside backpack stays neutral");
        }
        Expect(build.Inspect("boots",worn),"confirm the worn boots with Alt");
        var saved=build.Saved("boots");
        using(var frame=Pair(false)){
            var result=Comparison.Read(frame,new Point(1550,636),model,build.Snapshot()).Result;
            Expect(result!=null && result.Delta("Life")=="+42" && result.Delta("Fire resist")=="−12%",
                "two unmarked OCR cards use the confirmed Alt item");
            Expect(!result.TrackEquipped(build) && build.SeenOnAlt("boots") && build.Saved("boots")==saved,
                "an inferred side never writes back or replaces Alt confirmation");
        }
        var confirmed=Comparison.Match(faster,worn,false,false,build,Rectangle.Empty,true,false,-1);
        Expect(!confirmed.SideGuessed && confirmed.Delta("Life")=="+42","Alt match overrides layout");
        var disabled=Comparison.Match(worn,faster,false,false,build,Rectangle.Empty,false);
        Expect(disabled.Checklist.Pick==null && !disabled.Verdict.Detail.Contains("Alt"),
            "disabled tracking gives no Alt prompt or inferred side");
        using(var misplaced=Boots(true,20,false,false,441)){
            var result=Comparison.Read(misplaced,new Point(1550,636),model,build).Result;
            Expect(result!=null && result.Checklist.Pick==null,"a misplaced caption blocks an Alt match");
        }
        var weaker=read(new[]{"Dust March","Bound Boots","Evasion Rating: 211","15% increased Movement Speed",
            "+45 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        Expect(pair(worn,weaker).Verdict.Title==VerdictBanner.Keep && pair(worn,weaker).Verdict.Winner==-1 && pair(weaker,worn).Verdict.Winner==1,
            "a weaker alternative points back to the Alt match");
        var left=pair(read(rows),faster);
        var right=pair(faster,read(rows));
        Expect(left.Verdict.Title==VerdictBanner.Swap && left.Verdict.Winner==1 &&
            right.Verdict.Title==VerdictBanner.Swap && right.Verdict.Winner==-1 &&
            left.Delta("Life")=="+42" && right.Delta("Life")=="+42","Alt matching follows the worn item across sides");
        Expect(Comparison.Match(worn,faster,false,true,build,Rectangle.Empty).Delta("Life")=="−42",
            "an explicit equipped caption overrides the previous Alt reading");
        neutral(worn,read(rows),"two matching cards cannot identify a side");
        neutral(read(new[]{"Other Stride"}.Concat(rows.Skip(1)).ToArray()),faster,"same rolls with a different name");
        neutral(read(rows.Select(x=>x=="Bound Boots"?"Rawhide Boots":x).ToArray()),faster,"same name and rolls with a different base");
        neutral(read(rows.Select(x=>x.Replace("+63","+64")).ToArray()),faster,"a changed roll breaks the match");
        neutral(read(rows.Take(rows.Length-1).ToArray()),faster,"a partial reread cannot identify a side");
        neutral(worn,read(rows.Select(x=>x.Replace("+63","+64")).ToArray()),"two cards with the same name are uncertain");
        var uncertain=read(new[]{"Fleet March","Bound Boots","30% increased Movement Speed",
            "+105 to maximum Life","+85 to maximum Life"});
        var conflict=Comparison.Match(worn,uncertain,false,true,build,Rectangle.Empty);
        Expect(conflict!=null && !conflict.TrackEquipped(build) && !build.SeenOnAlt("boots"),
            "a rejected captioned item revokes the previous Alt match");
        neutral(worn,faster,"a rejected equipped reading cannot reverse the next verdict");
        Expect(build.Inspect("boots",worn),"repeat a full inspection");
        var changed=read(rows.Take(rows.Length-1).Select(x=>x.Replace("+63","+64")).ToArray());
        Expect(!build.Inspect("boots",changed) && !build.SeenOnAlt("boots"),
            "a changed roll cannot excuse a missing roll on the same named item");
        neutral(worn,faster,"a rejected Alt inspection revokes the previous match");
        Expect(build.Inspect("boots",worn),"a full reread restores the match");
        build.Inventory.Pending.Add("boots");
        neutral(worn,faster,"a pending slot blocks a previous Alt match");
        var partial=read(rows.Take(rows.Length-1).ToArray());
        Expect(!build.Inspect("boots",partial) && !build.Track(Reference.Read(partial)) && build.NeedsCheck("boots"),
            "a pending change cannot bypass incomplete reread checks");
        Expect(build.Inspect("boots",worn) && !build.NeedsCheck("boots"),"a full inspection restores the reference");
        build.ClearTracked();
        neutral(worn,faster,"turning off tracking clears Alt evidence");
        var unnamed=read(rows.Skip(1).ToArray());
        Expect(build.Inspect("boots",unnamed),"stat comparison can use an unnamed item");
        neutral(unnamed,faster,"the base name alone is not an identity");
        var sparse=read(new[]{"Swift Stride","Bound Boots","20% increased Movement Speed"});
        Expect(build.Inspect("boots",sparse),"stat comparison can use one number");
        neutral(sparse,faster,"one matching number cannot establish direction");
        var ring=read(Examples.Items[7]);
        Expect(build.Inspect("rings",ring),"confirm a ring on Alt");
        neutral(ring,read(new[]{"Silver Band","Iron Ring","+79 to maximum Life","+30% to Cold Resistance"}),
            "one known ring does not establish the comparison position");
        var notManual=Comparison.Match(ring,read(new[]{"Silver Band","Iron Ring","+79 to maximum Life","+30% to Cold Resistance"}),
            false,false,build,Rectangle.Empty,true,false,-1);
        Expect(!notManual.SideGuessed && notManual.Checklist.Pick==null,"never infer ring position from manual left");
        build.Inventory.Pending.UnionWith(new[]{"rings","rings2","belts"});
        build.FilterChanges();
        Expect(build.Inventory.Pending.SetEquals(new[]{"rings"}),"ring changes respect each position's own reference");
    }

    static void CompareChecks(Model model,string output){
        var build=Build.Defaults()[0];
        var pointer=new Point(1550,636);
        using(var frame=Pair()){
            var pair=Comparison.Read(frame,pointer,model,build).Result;
            Expect(pair!=null,"two distinct boot cards detected");
            Expect(build.Saved("boots")==null && pair.TrackEquipped(build) && build.Saved("boots").Get("Life")=="63","only commit a completed comparison");
            Console.WriteLine("Shift fixture "+pair.Cards+" "+string.Join(", ",pair.Keys.Select(k=>k+" "+pair.Delta(k))));
            var whole=pair.Place(frame,pointer);
            var box=pair.BannerBox;
            Expect(pair.Checklist.Pick.Action=="Use candidate if your gear allows" && pair.Checklist.Pick.Reason=="−12% Fire resist  ·  −3 Dex",
                "show both conditions even when all targets match");
            Expect(pair.Verdict.Title==VerdictBanner.Keep && pair.Verdict.Winner==-1 && pair.Tagged &&
                whole.Contains(box) && pair.LeftTagBox.Bottom<=pair.LeftCard.Top && pair.RightTagBox.Bottom<=pair.RightCard.Top &&
                whole.Top==Math.Min(pair.LeftTagBox.Top,pair.RightTagBox.Top),
                "keep yours, with a tag above each boot card "+pair.LeftCard+" "+pair.LeftTagBox+" "+pair.RightTagBox);
            using(var warning=pair.Render(box.Size)){
                CheckBanner(warning,false);
            }
            Expect(box.Top>=621 && box.Top<=628 && Math.Abs(box.Left+box.Right-2*960)<=5,
                "Shift hugs the last modifier, not OCR padding "+box);
            using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Gold,box.Left,box.Top+10,box.Width,20);
            Expect(pair.Place(frame,pointer)==whole && pair.BannerBox==box,"textured inventory below stays centered");
            // Plain Shift: the answer alone; the numbers stay with Shift + Alt.
            Expect(box.Height<120 && pair.Checklist.Total==3 && pair.Checklist.Left==3 && pair.Checklist.Right==3,"short banner and the Early boots checklist");
            Expect(!box.IsEmpty && !box.IntersectsWith(pair.Cards) && !box.Contains(pointer),"card placement");
            using(var layer=pair.Render(whole.Size)){
                if(output!=null){
                    using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,whole.Location);
                    using(var image=frame.Clone(new Rectangle(357,226,1206,box.Bottom-190),PixelFormat.Format32bppArgb))
                        image.Save(output,ImageFormat.Png);
                }
            }
            pair.Place(frame,new Point(box.Left+5,box.Top+5));
            var alternate=pair.BannerBox;
            Expect(!alternate.IsEmpty && !alternate.IntersectsWith(pair.Cards) && alternate!=box,"move panel off cursor");
            Expect(pair.Delta("Move speed")=="+10%" && pair.Delta("Life")=="+42" && pair.Delta("Fire resist")=="−12%","OCR signed changes");
        }
        if(output!=null)return;
        using(var misplaced=Boots(true,20,false,false,441)){
            var bad=Comparison.Read(misplaced,pointer,model,build,true,false,Comparison.UsualSide(misplaced.Size,pointer)).Result;
            Expect(bad!=null && !bad.TrackEquipped(build) && bad.Checklist.Pick==null,"ignore an equipped word in the tooltip body");
        }
        foreach(bool lowerLeft in new[]{true,false}){
            using(var uneven=Pair()){
                int x=lowerLeft?400:960;
                using(var strip=uneven.Clone(new Rectangle(x,252,560,380),PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(uneven)){
                    g.FillRectangle(Brushes.Black,x,252,560,380);
                    g.DrawImageUnscaled(strip,x,340);
                }
                var result=Comparison.Read(uneven,pointer,model,build).Result;
                Expect(result!=null,"read offset tooltips on both sides");
                result.Place(uneven,pointer);
                var anchored=result.BannerBox;
                Expect(anchored.Top>=709 && anchored.Top<=716 && Math.Abs(anchored.Left+anchored.Right-1920)<=5,
                    "center under the lower tooltip "+lowerLeft+" "+anchored);
            }
        }
        using(var separated=Pair(true,235))
            Expect(Comparison.Read(separated,pointer,model,build).Result==null,"unrelated distant tooltips");
        using(var frame=Pair(false)){
            var neutral=Comparison.Read(frame,pointer,model,build).Result;
            Expect(neutral!=null&&neutral.Delta("Life")=="","missing label never establishes an equipped item");
            Expect(!neutral.TrackEquipped(build) && build.Saved("boots").Get("Life")=="63","no label cannot change tracked gear");
            using(var layer=neutral.Render(neutral.Place(frame,pointer).Size))
                Expect(layer.GetPixel(20,20).A>230,"unlabelled pair remains visible");
        }
        using(var frame=Pair())
        using(var wide=new Bitmap(2200,1080)){
            using(var g=Graphics.FromImage(wide)){
                g.DrawImageUnscaled(frame,0,0);
                g.DrawImage(frame,new Rectangle(1530,294,540,326),new Rectangle(410,294,540,326),GraphicsUnit.Pixel);
            }
            Expect(Comparison.Read(wide,new Point(1200,700),model,build).Result==null,"three cards are ambiguous");
        }
        Func<string[],Item> read=lines=>model.Read(lines,build);
        var a=read(new[]{"Bound Boots","+63 to maximum Life","+34 to Dexterity"});
        var b=read(new[]{"Bound Boots","+105 to maximum Life","+34 to Dexterity"});
        var c=read(new[]{"Bound Boots","+55 to Strength"});
        var ring=read(new[]{"Iron Ring","+63 to maximum Life"});
        var saved=Reference.Read(c);
        build.Remember(saved);
        var area=new Rectangle(20,130,720,310);
        var cold=read(new[]{"Iron Ring","Adds 12 to 35 Cold Damage to Attacks"});
        var other=read(new[]{"Iron Ring","Adds 9 to 40 Cold Damage to Attacks"});
        Expect(Comparison.Match(cold,other,true,false,build,area).Delta("Cold to attacks")=="","keep both endpoints of a damage range");
        var switched=Comparison.Match(a,b,false,true,build,area);
        Expect(switched.Delta("Life")=="−42" && switched.Delta("Dexterity")=="" && build.Saved("boots")==saved,"equipped on right, tie, saved gear untouched");
        Expect(Comparison.Match(a,b,true,true,build,area)==null && Comparison.Match(a,null,true,false,build,area)==null,"reject two equipped or missing");
        Expect(Comparison.Match(a,c,false,true,build,area).Keys.Length==0,"different rolls still allow target comparison");
        Expect(Comparison.Match(a,ring,true,false,build,area)==null,"reject mixed slots");
        using(var frame=new Bitmap(800,600)){
            var box=switched.Place(frame,Point.Empty);
            Expect(!box.IsEmpty && !box.IntersectsWith(area),"small frame");
            using(var layer=switched.Render(box.Size))Expect(layer.Width==360,"minimum size");
            using(var g=Graphics.FromImage(frame))g.Clear(Color.DarkGoldenrod);
            Expect(switched.Place(frame,Point.Empty)==box,"keep visible rows on a bright background");
            var low=new Rectangle(40,280,690,240);
            var compact=Comparison.Match(a,b,true,false,build,low);
            // The "Judged by" line (plain Shift, 15 Dec 2026) makes the banner one
            // line taller, so the frame leaves room for it below the same low pair.
            using(var taller=new Bitmap(800,680)){
                using(var g=Graphics.FromImage(taller))g.Clear(Color.DarkGoldenrod);
                var under=compact.Place(taller,Point.Empty);
                Expect(under.Top==525 && under.Right<=800 && under.Bottom<=680 && under.Left+under.Right==low.Left+low.Right,
                    "keep the verdict below a low pair even with room above");
            }
            var moved=compact.Place(frame,new Point(385,530));
            Expect(!moved.IsEmpty && moved.Bottom<=low.Top && !moved.IntersectsWith(low),"blocked bottom uses safe fallback");
            Expect(Comparison.Match(a,b,true,false,build,new Rectangle(0,0,800,600)).Place(frame,Point.Empty).IsEmpty,"skip when no space");
        }
    }
    static void ChecklistChecks(Model model,string output){
        var builds=Build.Defaults();
        var hybrid=builds[2];
        var pointer=new Point(1550,636);
        using(var frame=Boots(true,20,true)){
            var pair=Comparison.Read(frame,pointer,model,hybrid).Result;
            Expect(pair!=null,"read both Hybrid boots");
            var list=pair.Checklist;
            Console.WriteLine("Hybrid changes "+string.Join(", ",pair.Keys.Select(k=>k+" "+pair.Delta(k))));
            Expect(list.Pick.Action=="Keep equipped for now" && list.Pick.Reason.Contains("38% Fire resist on equipped"),"hold when a resistance disappears");
            Expect(list.Profile==hybrid.Name && list.Left==2 && list.Right==2 && list.Total==4,"Hybrid counts");
            Expect(list.Summary=="Trade-off" && list.Rows.Count==4 &&
                list.Rows.Any(r=>r.Key=="Gain" && r.Value=="Move speed  ·  30%") &&
                list.Rows.Any(r=>r.Key=="Lose" && r.Value=="Elemental resist  ·  38% fire") &&
                list.Rows.Any(r=>r.Key=="Still need" && r.Value=="Energy shield") &&
                list.Rows.Any(r=>r.Key=="Both" && r.Value=="Evasion"),"all four states from one OCR pair");
            Expect(pair.Delta("Life")=="+42" && pair.Delta("Evasion")=="+60" &&
                pair.Delta("Move speed")=="" && pair.Delta("Fire resist")=="","never substitute zero for a missing roll");
            var whole=pair.Place(frame,pointer);
            var box=pair.BannerBox;
            Expect(!box.IsEmpty && !box.IntersectsWith(pair.Cards) && !box.Contains(pointer) && !whole.Contains(pointer),"checklist clears cards and cursor");
            using(var layer=pair.Render(whole.Size)){
                if(output!=null){
                    using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,whole.Location);
                    using(var image=frame.Clone(new Rectangle(357,226,1206,box.Bottom-190),PixelFormat.Format32bppArgb))
                        image.Save(output,ImageFormat.Png);
                }
            }
        }
        if(output!=null)return;

        var area=new Rectangle(20,130,720,310);
        var early=builds[0];
        var a=model.Read(new[]{"Bound Boots","+55 to maximum Life"},early);
        var b=model.Read(new[]{"Bound Boots","30% increased Movement Speed"},early);
        var offTarget=Comparison.Match(model.Read(new[]{"Bound Boots","+55 to Strength"},early),
            model.Read(new[]{"Bound Boots","+24 to Dexterity"},early),true,false,early,area);
        Expect(offTarget!=null && offTarget.Checklist.Rows.First().Key=="Still need" &&
            offTarget.Checklist.Left==0 && offTarget.Checklist.Right==0,"show missing priorities even with no hits or shared values");
        var disjoint=Comparison.Match(a,b,true,false,early,area);
        Expect(disjoint!=null && disjoint.Keys.Length==0 && disjoint.Checklist.Rows.Count==3,"target changes without a shared number");
        var reversed=Comparison.Match(b,a,false,true,early,area);
        Expect(disjoint.Checklist.Rows.SequenceEqual(reversed.Checklist.Rows),"equipped marker controls direction on either side");
        var neutral=Comparison.Match(a,b,false,false,early,area);
        Expect(neutral.Checklist.Summary=="Compare by side" && neutral.Checklist.Rows.Any(r=>r.Key=="Left only" && r.Value=="Life  ·  55")
            && neutral.Checklist.Rows.Any(r=>r.Key=="Right only" && r.Value=="Move speed  ·  30%")
            && !neutral.Checklist.Rows.Any(r=>r.Key=="Gain"||r.Key=="Lose"),"no equipped marker, no directional advice");
        var combined=model.Read(new[]{"Bound Boots","+22% to Fire and Cold Resistances"},early);
        Expect(Reference.Read(combined)==null && Comparison.Match(a,combined,true,false,early,area).Checklist.Right==1,
            "a combined resistance meets one target without creating a saved numeric reference");
        var bad=model.Read(new[]{"Bound Boots","to maximum Life","+19 to Dexterity"},early);
        Expect(Comparison.Match(a,bad,true,false,early,area)==null,"unclear life cannot imply a target loss");
        var malformed=model.Read(new[]{"Bound Boots","Evasion Rating: 2 - 9","+55 to maximum Life"},hybrid);
        var good=model.Read(new[]{"Bound Boots","Evasion Rating: 345","+65 to maximum Life"},hybrid);
        Expect(Comparison.Match(malformed,good,true,false,hybrid,area)==null,"no advice from malformed evasion property");
        var badSpeed=model.Read(new[]{"Bound Cuffs","+54 to maximum Life","1596 increased Attack Speed"},early);
        var gloves=model.Read(new[]{"Bound Cuffs","+66 to maximum Life"},early);
        Expect(Comparison.Match(gloves,badSpeed,true,false,early,area)==null,"unreadable attack speed cannot win a target");
        var repeated=model.Read(new[]{"Bound Boots","+14 to maximum Life","+29 to maximum Life"},early);
        Expect(Comparison.Match(a,repeated,true,false,early,area)==null,"duplicate-only values stay ambiguous");
        var richer=model.Read(new[]{"Bound Boots","+38 to maximum Life","+18% to Cold Resistance","+21% to Fire Resistance"},early);
        var more=Comparison.Match(a,richer,true,false,early,area);
        var less=Comparison.Match(a,richer,false,true,early,area);
        Expect(more.Checklist.Right==2 && more.Checklist.Left==1 && more.Checklist.Rows.Count==3 &&
            more.Checklist.Summary.Contains("Spare") && less.Checklist.Summary.Contains("Equipped") &&
            more.Delta("Life")=="−17","two resistances count once and lower life stays visible");
        var all=model.Read(new[]{"Bound Boots","+14% to all Elemental Resistances"},early);
        Expect(Comparison.Match(a,all,true,false,early,area).Checklist.Rows.Any(r=>r.Value.EndsWith("14% all")),"all elemental resists");
        Expect(more.Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value=="Elemental resist"),"never sum multiple elements");
        var below=model.Read(new[]{"Amber Amulet","+29 to Spirit"},early);
        var at=model.Read(new[]{"Amber Amulet","+30 to Spirit"},early);
        Expect(Comparison.Match(below,at,true,false,early,area).Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value=="30+ Spirit  ·  30"),"respect Spirit cutoff");
        foreach(var preset in builds){
            foreach(var sample in Examples.Items.Take(9)){
                var gear=model.Read(sample,preset);
                var pair=Comparison.Match(gear,gear,true,false,preset,area);
                Expect(pair.Checklist.Profile==preset.Name && pair.Checklist.Total==gear.Targets.Length &&
                    pair.Checklist.Right==gear.Matched && pair.Checklist.Left==gear.Matched &&
                    pair.Checklist.Summary=="Same targets","Alt and Shift agree for "+preset.Name+" "+gear.Slot);
            }
        }
        var custom=new Build("Cold gear"){Custom=true,Want="maximum life, Fire resistance, maximum life",Avoid="fire resistance",Gear="boots"};
        var item=model.Read(new[]{"Bound Boots","+55 to maximum Life","+13% to Fire Resistance"},custom);
        var customPair=Comparison.Match(item,item,true,false,custom,area);
        Expect(customPair.Checklist.Total==2 && customPair.Checklist.Left==1,"custom keyword deduplication and avoid list");
        var wrong=model.Read(new[]{"Iron Ring","+25 to maximum Life"},custom);
        Expect(Comparison.Match(wrong,wrong,true,false,custom,area).Checklist.Total==0,"no build advice outside custom slot");
        // Shift + Alt keeps the checklist; plain Shift shows the short banner alone.
        var detailedDisjoint=Comparison.Match(a,b,true,false,early,area,true,true);
        using(var frame=new Bitmap(800,700)){
            using(var layer=detailedDisjoint.Render(detailedDisjoint.Place(frame,Point.Empty).Size))
                Expect(layer.Width==360 && layer.Height>100,"target-only checklist fits at minimum width");
            using(var layer=disjoint.Render(disjoint.Place(frame,Point.Empty).Size))
                Expect(layer.Width==360 && layer.Height<100,"plain Shift shows the short banner without the checklist");
        }
        using(var frame=new Bitmap(800,600)){
            var dense=Comparison.Match(a,richer,true,false,early,new Rectangle(0,0,800,514));
            var box=dense.Place(frame,Point.Empty);
            Expect(!box.IsEmpty && box.Height<85,"tight space retains the verdict");
            using(var layer=dense.Render(box.Size))Expect(layer.GetPixel(20,20).A>230,"verdict fallback paints");
        }
    }
}
