using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static int checks;
    static void Expect(bool success,string description){
        if(!success){Console.Error.WriteLine("Failed: "+description);Environment.Exit(1);}
        checks++;
    }
    // Every way to start Check.exe. Anything else stops with exit 2, so a
    // mistyped mode can't look like a pass.
    static readonly string[] Modes={
        "(no mode)                  focused checks",
        "background [folder]        focused and background checks",
        "gear-store                 saved-gear checks",
        "gear-load <copy>           read a COPY of profiles.gear, print what each preset holds (never writes)",
        "import                     PoB import and save checks (no OCR)",
        "gear-lab [integration]     PoB helper checks",
        "slots                      which worn slot the pointer is on (no OCR)",
        "replay <folder>            whole-app replay of private game frames (.case files)",
        "replay-cards <folder>      draw 1920x1080 (and 2560x1369 stash) test cards and cases into folder, then replay them",
        "trace                      --check-hover trace, key guard, focus and Alt slide checks (no OCR)",
        "poll-cost                  time the key and window looks each timer pulse makes (real Windows calls)",
        "shift-preview <frame>      Shift comparison on a saved frame",
        "shift-checklist <frame>    Shift checklist on a saved frame",
        "shift-pick <folder>        picks on saved frames",
        "shift-verdicts <folder>    verdicts on saved frames",
        "shift-bows <folder>        bow verdicts on saved frames",
        "bow-preview <out.png>      focused checks, then save the bow preview",
        "<out.png>                  save the worn-item preview image",
        "picker, stage, guide-stage [out.png], motion-stage   open windows (PC only)",
    };
    static void UnknownMode(string mode){
        Console.Error.WriteLine("Unknown Check.exe mode \""+mode+"\" (or it is missing its folder or frame). Valid modes:");
        foreach(var line in Modes)Console.Error.WriteLine("  "+line);
        Environment.Exit(2);
    }
    // What the always-on key timer costs, with the real Windows calls (no
    // mock). A pulse looks at the keys every 15 ms in game; a tick, at most
    // every 60 ms or on a key change, also checks the front window. With no
    // game on the machine the window check stops at the title, so a tick in
    // game costs a little more (client rectangle and pointer).
    static void PollCost(){
        Game.Mock=false;
        const int n=20000;
        Hold sink=Hold.None;Rectangle rect;bool any=false;
        for(int i=0;i<500;i++){sink=Game.Inspection;any|=Game.Active(out rect);}
        var watch=Stopwatch.StartNew();
        for(int i=0;i<n;i++)sink=Game.Inspection;
        double keys=watch.Elapsed.TotalMilliseconds*1000/n;
        watch.Restart();
        for(int i=0;i<n;i++)any|=Game.Active(out rect);
        double window=watch.Elapsed.TotalMilliseconds*1000/n;
        // In game: 1000/15 pulses a second look at the keys; 1000/60 ticks
        // a second add the window check and look at the keys again.
        double perSecond=keys*1000/15+(window+keys)*1000/60;
        Console.WriteLine("Key look "+keys.ToString("0.0")+" us, window check "+window.ToString("0.0")+" us (other window in front"+(any?", game found":"")+")");
        Console.WriteLine("poll-cost: about "+(perSecond/1000).ToString("0.00")+" ms CPU per second in game ("+(perSecond/10000).ToString("0.000")+"% of one core); last key state "+sink);
        Expect(perSecond<10000,"the key timer stays under 1% of one core");
    }
    [STAThread] public static void Main(string[] args){
        if(args.Length>0 && args[0]=="gear-store"){
            GearStoreChecks.Run(new Model(),Expect);
            GearLoadChecks.Run(new Model(),Expect);
            ImportChecks.Run(new Model(),Expect);
            PartialGearChecks.Run(new Model(),Expect);
            SplitRollChecks.Run(new Model(),Expect);
            WornRetryChecks.Run(new Model(),Expect);
            Console.WriteLine(checks+" gear storage checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="import"){
            var model=new Model();
            ImportChecks.Run(model,Expect);
            IdentityChecks.Run(model,Expect);
            EquipmentChecks(model);
            RequirementChecks.Run(model,Expect);
            GearStoreChecks.Run(model,Expect);
            GearLoadChecks.Run(model,Expect);
            Console.WriteLine(checks+" import checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="gear-load"){
            if(args.Length!=2)UnknownMode("gear-load");
            Environment.Exit(GearLoadChecks.Load(args[1]));
        }
        if(args.Length>0 && args[0]=="replay"){
            if(args.Length!=2)UnknownMode("replay");
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Environment.Exit(ReplayChecks.Run(args[1]));
        }
        if(args.Length>0 && args[0]=="replay-cards"){
            if(args.Length!=2)UnknownMode("replay-cards");
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Console.WriteLine(ReplayCards.Write(args[1])+" generated cases (1920x1080, stash also 2560x1369) written to "+args[1]);
            Environment.Exit(ReplayChecks.Run(args[1]));
        }
        if(args.Length>0 && args[0]=="slots"){
            SlotHoverChecks.Run(Expect);
            SavedReadsChecks.Run(Expect);
            PressLogChecks.Run(Expect);
            CardWidthChecks.Run(new Model(),Expect);
            CompareTagChecks.Run(new Model(),Expect);
            StashWornChecks.Run(new Model(),Expect);
            HealthChecks.Run(Expect);
            Console.WriteLine(checks+" slot hover, saved read, press log, card width, stash worn side, Shift tag and tray health checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="trace"){
            TraceChecks.Run(Expect);
            KeyGuardChecks.Run(Expect);
            FocusChecks(Expect);
            ShiftFrameChecks.AltSlide(Expect);
            ShiftFrameChecks.AltClick(Expect);
            ShiftFrameChecks.Misses(Expect);
            ShiftFrameChecks.MagicCards(Expect);
            ShiftFrameChecks.WornRingGlow(Expect);
            ShiftFrameChecks.OneRowMagic(Expect);
            Console.WriteLine(checks+" trace, key guard, focus, Alt slide, Alt click, Shift miss, magic card, worn ring glow and one-row magic card checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="poll-cost"){PollCost();return;}
        if(args.Length>0 && args[0]=="gear-lab"){
            GreatbowChecks(new Model());
            GearLabChecks.Run(new Model(),Expect);
            SimulationChecks(new Model());
            if(args.Length>1 && args[1]=="integration")GearLabChecks.Integration(Expect);
            Console.WriteLine(checks+" Gear Lab checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="guide-stage"){
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
            var profiles=new Profiles("bin/guide-test.tsv");
            var model=new Model();
            var boots=model.Read(Examples.Items[2],profiles.Selected);
            using(var picker=new Picker(profiles,model,boots)){
                picker.Text="FrostLens  •  Gear guide  /  Sample hover";
                if(args.Length>1)picker.Shown+=(s,e)=>{
                    using(var bmp=new Bitmap(picker.Width,picker.Height)){
                        picker.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        bmp.Save(args[1],ImageFormat.Png);
                    }
                };
                if(picker.ShowDialog()==DialogResult.OK){
                    var saved=picker.Choice.Saved("boots");
                    Console.WriteLine(saved==null?"No boots saved":saved.Summary);
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="motion-stage"){NativeMotion();return;}
        if(args.Length>0&&(args[0]=="motion"||args[0]=="live")){Console.WriteLine("Continuous capture removed. Use background.");return;}
        if(args.Length>0 && (args[0]=="picker"||args[0]=="stage")){
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
            var mm=new Model();var testStore=new Profiles("bin/fixture.tsv");
            if(args[0]=="picker"){
                using(var picker=new Picker(testStore,mm,null)){
                    if(picker.ShowDialog()==DialogResult.OK){
                        testStore.Selected=picker.Choice;testStore.Save();
                    }
                }
            } else {
                using(var f=new Form{Text="FrostLens • Alignment test",ClientSize=new Size(716,560),StartPosition=FormStartPosition.CenterScreen,BackColor=Color.Black})
                using(var marks=new Marks())
                using(var sample=Sample()){
                    var regionBox=Detect.Find(sample,new Point(1210,864),1369);
                    var gear=WornReader.Read(sample,regionBox,mm,testStore.Selected).Result;
                    var region=new Rectangle(833,263,716,560);
                    f.Paint+=(s,e)=>e.Graphics.DrawImageUnscaled(sample,-region.X,-region.Y);
                    Action sync=()=>{var bounds=regionBox;bounds.Offset(f.PointToScreen(Point.Empty));bounds.Offset(-region.X,-region.Y);using(var card=sample.Clone(regionBox,PixelFormat.Format32bppArgb))marks.Present(gear,card,bounds,new Rectangle(bounds.Left,bounds.Top-180,1800,1369),Point.Empty,testStore.Selected);};
                    f.Shown+=(s,e)=>sync();
                    f.Move+=(s,e)=>{if(f.Visible)sync();};
                    f.MouseClick+=(s,e)=>{f.Text="FrostLens • Click passed through";marks.Hide();};
                    f.ShowDialog();
                }
            }
            return;
        }
        if(args.Length==2&&args[0]=="shift-checklist"){ChecklistChecks(new Model(),args[1]);return;}
        if(args.Length==2&&args[0]=="shift-bows"){BowVerdicts(new Model(),args[1]);return;}
        if(args.Length==2&&args[0]=="shift-verdicts"){VerdictChecks(new Model(),args[1]);FlippedQuivers(new Model());return;}
        if(args.Length==2&&args[0]=="shift-pick"){PickChecks(new Model(),args[1]);return;}
        if(args.Length==2&&args[0]=="shift-preview"){CompareChecks(new Model(),args[1]);return;}
        bool background=args.Length>0 && args[0]=="background";
        if(!background && args.Length>0&&args[0]!="bow-preview"){
            if(!args[0].EndsWith(".png",StringComparison.OrdinalIgnoreCase))UnknownMode(args[0]);
            Preview.Export(args[0]);return;
        }
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        var m=new Model();
        var def=Build.Defaults();
        SlotHoverChecks.Run(Expect);
        SlotHoverChecks.Covered(Expect);
        SavedReadsChecks.Run(Expect);
        PressLogChecks.Run(Expect);
        UtilityChecks(m);
        BowIdentityChecks(m);
        PartialEquippedChecks(m);
        LossChecks.Run(m,Expect);
        IdentityChecks.Run(m,Expect);
        ImportChecks.Run(m,Expect);
        RequirementChecks.Run(m,Expect);
        GreatbowChecks(m);
        GearLabChecks.Run(m,Expect);
        SimulationChecks(m);
        StatGuideChecks(m);
        string folder=background && args.Length==2?args[1]:null;
        using(var sample=Sample()){
            var cursor=new Point(1210,864);
            var box=Detect.Find(sample,cursor,sample.Height);
            AltFrame(sample,box,cursor,WornReader.Read(sample,box,m,def[0]).Result,def[0],folder==null?null:folder+"/Alt-Early-Skull-Wrap.png");
        }
        using(var scene=new Bitmap(1800,1369)){
            using(var g=Graphics.FromImage(scene))
            using(var font=new Font("Georgia",20,GraphicsUnit.Pixel))
            using(var blue=new SolidBrush(Color.FromArgb(163,163,255)))
            using(var cyan=new SolidBrush(Color.FromArgb(212,248,255)))
            using(var gold=new SolidBrush(Color.FromArgb(188,166,120)))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center}){
                g.Clear(Color.Black);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var rows=new[]{"DIRE BANE","GREATBOW","BOW","QUALITY: +40%","PHYSICAL DAMAGE: 177-350","CRITICAL HIT CHANCE: 6.50%","ATTACKS PER SECOND: 1.27","REQUIRES: LEVEL 58, 66 STR, 66 DEX","18% INCREASED PHYSICAL DAMAGE","BOW ATTACKS FIRE AN ADDITIONAL ARROW","+20% TO MAXIMUM QUALITY","50% REDUCED PROJECTILE RANGE","39% INCREASED PHYSICAL DAMAGE","+131 TO ACCURACY RATING","15% INCREASED LIGHT RADIUS","ADDS 19 TO 35 PHYSICAL DAMAGE","+3 TO LEVEL OF ALL PROJECTILE SKILLS","86% INCREASED PHYSICAL DAMAGE","15% INCREASED ATTACK SPEED"};
                var ys=new[]{230,259,305,334,363,391,419,458,497,525,565,593,632,660,689,717,745,773,801};
                for(int n=0;n<rows.Length;n++)g.DrawString(rows[n],font,n<2?Brushes.Yellow:n<8?Brushes.LightGray:n<10||n==18?cyan:n>=12&&n<=14?gold:blue,900,ys[n],fmt);
            }
            using(var g=Graphics.FromImage(scene))g.DrawLine(Pens.Gold,552,288,1248,288);
            var area=Detect.Find(scene,new Point(900,1016),1369);
            Expect(area.Top<230&&area.Bottom>=835,"full Greatbow card "+area);
            var item=WornReader.Read(scene,area,m,def[0]).Result;
            Expect(item!=null&&item.Slot=="bows"&&item.Stats.Count==11,"Greatbow OCR");
            Expect(Math.Abs(Market.PhysicalDps(item)-334.645)<.001,"Greatbow pDPS "+item.Summary);
            Expect(Market.Estimate(item,Market.Checked).Contains("12–15"),"priced Greatbow");
            BlockedLabels(item,def[0]);
            bool fresh;
            Expect(Market.Estimate(item,Market.Checked.AddDays(2),out fresh).Contains("Recheck") && !fresh,"stale estimate");
            Expect(Market.Estimate(item,Market.Checked,out fresh).Contains(Market.Range) && fresh,"dated corner estimate");
            var other=Examples.Regrade(item,def[2]);
            other.Stats.RemoveAt(1);
            Expect(Market.Estimate(other,Market.Checked)=="","no pricing without arrow");
            other=Examples.Regrade(item,def[3]);
            other.Base="Cavalry Bow";
            Expect(Market.Estimate(other,Market.Checked)=="","different base excluded");
            AltFrame(scene,area,new Point(900,1016),Examples.Regrade(item,def[3]),def[3],folder==null?null:folder+"/Alt-Critical-Dire-Bane.png");
            bool hint;
            var legend=Legend.Place(item,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),out hint);
            Expect(!legend.IsEmpty&&legend.Bottom<230,"Greatbow legend above name");
            using(var card=scene.Clone(area,PixelFormat.Format32bppArgb))
            using(var output=Marks.Render(item,card,1369,def[0],false)){
                Point location;
                using(var available=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),def[0],true,out location)){
                    Expect(location==area.Location && available.GetPixel(60,365-area.Top).A>0,"open Greatbow corner gets the legend");
                }
                var left=Corners.Find(card,item,1369,Point.Empty,false);
                var right=Corners.Find(card,item,1369,Point.Empty,true);
                Expect(!left.IsEmpty && !right.IsEmpty,"space on both sides");
                var screen=new Rectangle(Point.Empty,scene.Size);
                var plain=StatGuide.Place(item,area,screen,Point.Empty,r=>false,r=>true);
                using(var layer=Legend.Compose(item,card,area,screen,Point.Empty,def[0],true,out location,r=>false,r=>true,Market.Checked))
                    Expect(!plain.IsEmpty && Rectangle.Union(area,plain)==new Rectangle(location,layer.Size),"corner labels stay out of the guide");
                bool current;
                Market.Estimate(item,DateTime.Now,out current);
                using(var layer=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),Point.Empty,def[0],true,out location))
                using(var rendered=new Bitmap(card)){
                    using(var g=Graphics.FromImage(rendered))g.DrawImageUnscaled(layer,location.X-area.X,location.Y-area.Y);
                    var noFoot=new Point(area.Left+area.Width/2,area.Bottom+12);
                    Point topLeft;
                    using(var top=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),noFoot,def[0],true,out topLeft)){
                        Expect(topLeft.Y<area.Top+item.TitleTop && top.GetPixel(area.Width/2,area.Top+item.TitleTop-40-topLeft.Y).A>0,"lift guidance when pointer covers footer");
                    }
                    using(var none=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),noFoot,def[0],true,out topLeft,r=>false)){
                        Expect(topLeft==area.Location && none.Size==area.Size,"hide advice when outside areas are occupied");
                    }
                    Expect(new HoverStamp(card,area,item).Matches(rendered),"corner text does not invalidate hover");
                    Expect((layer.GetPixel(right.Left+6,right.Top+6).A!=0)==current,"only current asks inside");
                    Expect(item.TextBoxes.All(r=>!left.IntersectsWith(r)&&!right.IntersectsWith(r)),"clear of all OCR rows");
                }
                using(var off=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),Point.Empty,def[0],false,out location)){
                    Expect(off.GetPixel(left.Left+8,left.Top+8).A==0,"hidden legend stays hidden");
                }
                using(var crowded=new Bitmap(card)){
                    using(var brush=Graphics.FromImage(crowded))brush.FillRectangle(Brushes.Gray,0,303-area.Top,card.Width,10);
                    using(var blocked=Legend.Compose(item,crowded,area,new Rectangle(Point.Empty,scene.Size),new Point(900,area.Bottom+40),def[0],true,out location)){
                        Expect(blocked.GetPixel(346,legend.Top-location.Y-20).A>0,"price visible when cursor blocks footer");
                    }
                }
                if(args.Length==2&&args[0]=="bow-preview"){
                    Point origin;
                    using(var layer=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),def[0],true,out origin))
                    using(var frame=new Bitmap(724,758)){
                        using(var graph=Graphics.FromImage(frame)){
                            graph.DrawImageUnscaled(scene,-538,-145);
                            graph.DrawImageUnscaled(layer,origin.X-538,origin.Y-145);
                        }
                        frame.Save(args[1],ImageFormat.Png);
                    }
                }
                foreach(int n in new[]{4,5,6,10}){
                    var stat=item.Stats[n];
                    int painted=0;
                    for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int col=stat.Box.Left;col<stat.Box.Right;col++)
                        if(output.GetPixel(col,y).A>90)painted++;
                    Expect(n==6?painted==0:painted>300,"Greatbow mask "+stat.Text+" "+painted);
                }
            }
        }
        var weak=m.Read(new[]{"Bound Boots","1% increased Movement Speed","+1 to maximum Life","+1% to Fire Resistance"},def[0]);
        Expect(weak.State!="Strong fit" && weak.Focus.Contains("speed"),"weak rolls must prompt a speed comparison");
        var x=Preview.Example(m);
        var bow=m.Read(new[]{"Adherent Bow","Bow","18% Increased Physical Damage","Bow Attacks Fire An Additional Arrow","+20% to Maximum Quality","50% Reduced Projectile Range"},def[0]);
        Expect(bow.Stats[1].Kind==Kind.Key && bow.Stats[1].Detail!="value unclear","non-numeric additional arrow");
        Expect(Marks.Blue(Color.FromArgb(212,248,255)) && !Marks.Blue(Color.White),"pale cyan text");
        Expect(def[2].ColorFor("-25 to maximum Energy Shield","helmets",true)==Kind.Low,"negative ES is a penalty in hybrid");
        Expect(def[3].ColorFor("25% reduced Critical Hit Chance","bows",true)==Kind.Low,"reduced crit is a penalty");
        Expect(def[0].ColorFor("+19 to Spirit","amulets",true)!=Kind.Key,"under 30 spirit is not full setup");
        Expect(def[0].ColorFor("Adds 3 to 9 Cold Damage to Spells","rings",true)==Kind.Low,"spell damage excluded");
        Expect(x.Base=="Monastic Garb" && x.Name=="Skull Wrap","base and name");
        Expect(x.Stats.Count==6,"six visible modifiers");
        Expect(x.Stats[0].Detail=="" && x.Stats[1].Detail=="","unsupported hybrid roll left blank");
        Expect(x.Stats[2].Detail.Contains("T13")&&x.Stats[2].Detail.Contains("10–19"),"life roll");
        Expect(x.Stats[3].Detail.Contains("T1 "),"fixed requirement roll");
        Expect(x.Stats[4].Detail.Contains("13.1"),"decimal regeneration");
        var magic=m.Read(new[]{"Icy Broadhead Quiver of Menace","Quiver","Requires: level 12","Adds 1 to 3 Physical Damage to Attacks","Adds 5 to 10 Cold Damage to Attacks","10% increased Critical Hit Chance for Attacks"},def[0]);
        Expect(magic.Base=="Broadhead Quiver" && magic.Stats.Count==3,"magic affixed base");
        Expect(magic.Stats[0].Kind==Kind.Attack && magic.Stats[2].Kind==Kind.Flex,"noncrit");
        Expect(def[3].ColorFor(magic.Stats[2].Text,"quivers",true)==Kind.Attack,"critical");
        Expect(def[2].ColorFor("+95 to maximum Energy Shield","helmets",true)==Kind.Defense,"ES hybrid");
        Expect(def[1].ColorFor("12% increased Projectile Speed","quivers",true)==Kind.Key,"midgame");
        Expect(m.Read(new[]{"Boots","Unidentified","20% increased Movement Speed"},false)==null,"unidentified");
        Expect(m.Read(new[]{"Ancient Tablet","Adds Irradiated to a Map","55% increased damage"},false)==null,"tablet");
        Expect(m.Read(new[]{"Ring","Requires Level 45"},false)==null,"requirements only");
        Expect(m.Read(new[]{"Body Armour","Evasion Rating: 55","+10 to Maximum Life"},false).Stats[0].Detail=="","unknown base");
        Expect(m.Read(new[]{"Iron Ring","+999% to Fire Resistance"},false).Stats[0].Detail=="","impossible roll");
        Expect(Model.Grade("Adds 5 to 9 Cold Damage to Spells",false)==Kind.Low,"spell restriction");
        Expect(Model.Grade("Minions have 25% increased Attack Speed",false)==Kind.Low,"minion restriction");
        Expect(Model.Grade("30% increased Movement Speed",false)==Kind.Key,"movement");
        Expect(Model.Grade("20% reduced Movement Speed",false)==Kind.Low,"penalty");
        var path=System.IO.Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        var store=new Profiles(path);
        var caster=new Build("Caster"){Custom=true,Want="spell damage, cast speed",Avoid="minions",Gear="wand, helmet"};
        store.All.Add(caster);store.Selected=caster;store.Save();store=new Profiles(path);
        Expect(store.Selected.Name=="Caster","custom profile roundtrip");
        var wand=m.Read(new[]{"Bone Wand","Wand","21% increased Spell Damage"},store.Selected);
        Expect(wand.Stats.First().Kind==Kind.Key && wand.Focus.StartsWith("Look"),"custom highlighting");
        Expect(store.Selected.ColorFor("Minions have cast speed","wands",false)==Kind.Low,"conflicting rule");
        store.Selected=store.All[2];store.Save();
        Expect(new Profiles(path).Selected.Hybrid,"profile switch persisted");
        System.IO.File.WriteAllText(path,"invalid\ninvalid");
        var bad=new Profiles(path);
        bool failed=false;
        try{bad.Save();}catch(System.IO.IOException){failed=true;}
        Expect(bad.LoadError&&failed&&System.IO.File.ReadAllText(path)=="invalid\ninvalid","preserve damaged profile");
        System.IO.File.Delete(path);
        var game=new Rectangle(-2560,23,2560,1369);
        foreach(int i in new[]{0,940,1840}){
            var card=new Rectangle(game.Left+i,800,700,440);
            var mouse=new Point(card.Left+333,1248);
            var place=Detect.Place(game,card,new Size(548,480),mouse);
            Expect(game.Contains(place)&&!place.IntersectsWith(card)&&!place.Contains(mouse),"placement "+i);
        }
        using(var blank=new Bitmap(1200,800))
            Expect(Detect.Find(blank,Point.Empty,800).IsEmpty,"blank screen");
        using(var b=Sample()){
            var sw=Stopwatch.StartNew();
            var rc=Detect.Find(b,new Point(1210,864),b.Height);
            Expect(!rc.IsEmpty && rc.Contains(1190,510),"card located");
            var actual=WornReader.Read(b,rc,m,def[0]).Result;
            Expect(actual!=null&&actual.Name=="Skull Wrap"&&actual.Stats.Count==6,"Windows OCR six lines");
            for(int j=0;j<6;j++)Expect(actual.Stats[j].Text==x.Stats[j].Text,"OCR "+j+" "+actual.Stats[j].Text);
            bool tip;
            var bounds=new Rectangle(Point.Empty,b.Size);
            var key=Legend.Place(actual,rc,bounds,Point.Empty,out tip);
            Expect(tip && bounds.Contains(key) && key.Bottom<=352 && key.Top>280 && Math.Abs(key.Left+key.Width/2-1190)<5,"legend above rare title");
            var cursor=new Point(key.Left+10,key.Top+5);
            var below=Legend.Place(actual,rc,bounds,cursor,out tip);
            Expect(!tip&&below.Top>=rc.Bottom && bounds.Contains(below),"cursor fallback below");
            var pinned=new Rectangle(rc.X,0,rc.Width,rc.Height);
            var edge=Examples.Regrade(actual,def[0]);
            edge.TitleTop=8;
            Expect(Legend.Place(edge,pinned,bounds,Point.Empty,out tip).Top>=pinned.Bottom,"top edge");
            Expect(Legend.Place(edge,pinned,new Rectangle(0,0,1800,pinned.Height),Point.Empty,out tip).IsEmpty,"hide if tight");
            using(var card=b.Clone(rc,PixelFormat.Format32bppArgb)){
                var stamp=new HoverStamp(card,rc,actual);
                Expect(stamp.Matches(card),"stable on source");
                using(var blank=new Bitmap(card.Width,card.Height))Expect(!stamp.Matches(blank),"clear if lost");
                foreach(var build in def){
                    var item=Examples.Regrade(actual,build);
                    Point o;
                    using(var layer=Legend.Compose(item,card,rc,bounds,Point.Empty,build,true,out o))
                    using(var result=new Bitmap(card)){
                        using(var g=Graphics.FromImage(result))g.DrawImageUnscaled(layer,o.X-rc.X,o.Y-rc.Y);
                        Expect(stamp.Matches(result),build.Name+" stable after tint");
                        using(var lost=new Bitmap(card.Width,card.Height)){
                            using(var g=Graphics.FromImage(lost))g.DrawImageUnscaled(layer,o.X-rc.X,o.Y-rc.Y);
                            Expect(!stamp.Matches(lost),build.Name+" tint alone cannot hold tooltip");
                        }
                        foreach(var stat in item.Stats){
                            int painted=0,total=0;
                            for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int px=stat.Box.Left;px<stat.Box.Right;px++){
                                var c=card.GetPixel(px,y);
                                if(c.B<200||!Marks.Blue(c))continue;
                                total++;
                                var got=result.GetPixel(px,y);
                                var target=PanelView.colors[(int)stat.Kind];
                                if(Math.Abs(got.R-target.R)+Math.Abs(got.G-target.G)+Math.Abs(got.B-target.B)<85)painted++;
                            }
                            Expect(total>10&&painted>=total*.91,build.Name+" glyph match "+stat.Text+" "+painted+"/"+total);
                        }
                    }
                }
            }
            foreach(var build in def){
                var q=m.Read(Examples.Items[0],build);
                Expect(q.Stats[0].Matches,"added cold target "+build.Name);
                Expect(q.Stats[1].Kind==(build.Mid?Kind.Key:Kind.Attack),"speed "+build.Name);
                Expect(q.Stats[2].Kind==(build.Crit?Kind.Attack:Kind.Flex)&&q.Stats[2].Matches==build.Crit,"crit "+build.Name);
                Expect(m.Read(Examples.Items[5],build).Stats[1].Matches,"bow damage target "+build.Name);
                var helm=m.Read(Examples.Items[1],build);
                Expect(helm.Stats[0].Matches==build.Hybrid && helm.Stats[1].Matches==build.Hybrid,"helmet "+build.Name);
                foreach(var set in Examples.Items)Expect(m.Read(set,build)!=null,build.Name+" "+set[0]);
            }
            using(var card=b.Clone(rc,PixelFormat.Format32bppArgb)){
                var mixed=Examples.Regrade(actual,def[0]);
                for(int n=0;n<6;n++){
                    mixed.Stats[n].Kind=(Kind)n;
                    mixed.Stats[n].Matches=false;
                }
                using(var tint=Marks.Render(mixed,card,b.Height,def[0],false)){
                    foreach(var stat in mixed.Stats){
                        int count=0,wrong=0;
                        for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int col=stat.Box.Left;col<stat.Box.Right;col++){
                            var before=card.GetPixel(col,y);
                            var after=tint.GetPixel(col,y);
                            if(after.A==0)continue;
                            count++;
                            if(!Marks.Blue(before))wrong++;
                            if(before.B>225){
                                var target=PanelView.colors[(int)stat.Kind];
                                if(Math.Abs(after.R-target.R)+Math.Abs(after.G-target.G)+Math.Abs(after.B-target.B)>85)wrong++;
                            }
                        }
                        Expect(wrong==0 && ((int)stat.Kind>3?count==0:count>100),"mask "+stat.Kind);
                    }
                }
                mixed.Stats[0].Detail="value unclear";
                Expect(Marks.Band(mixed.Stats[0],mixed,card.Size,b.Height).IsEmpty,"unreadable");
                mixed.Stats[1].Box=mixed.Stats[2].Box;
                Expect(Marks.Band(mixed.Stats[1],mixed,card.Size,b.Height).IsEmpty,"ambiguous row");
                Point at;
                using(var tint=Legend.Compose(actual,card,rc,bounds,Point.Empty,def[0],false,out at)){
                    Expect(at==rc.Location && tint.GetPixel(tint.Width/2,actual.TitleTop).A==0,"disabled legend leaves title alone");
                }
            }
            Console.WriteLine("Fixture elapsed "+sw.ElapsedMilliseconds+" ms");
        }
        CornerChecks(m,def[0]);
        GuideChecks(m);
        SlotChecks(m);
        EquipmentChecks(m);
        if(background)BackgroundPickerChecks(m);
        if(background)ReaderSpeedChecks.Run(m,Pair(),Expect);
        else GuidePickerChecks(m);
        AltMatchChecks(m);
        CompareChecks(m,null);
        ChecklistChecks(m,null);
        PickChecks(m);
        BowVerdicts(m);
        VerdictChecks(m);
        FlippedQuivers(m);
        TrackingChecks(m);
        GearStoreChecks.Run(m,Expect);
        PartialGearChecks.Run(m,Expect);
        SplitRollChecks.Run(m,Expect);
        WornRetryChecks.Run(m,Expect);
        CenteredSlotChecks.Run(Expect);
        InventoryChecks.Run(m,Expect);
        CardWidthChecks.Run(m,Expect);
        StashWornChecks.Run(m,Expect);
        AltSlotChecks.Run(Expect);
        ReplayChecks.SelfCheck(Expect);
        ShiftFrameChecks.Run(m,Expect);
        AdvancedChecks(m);
        MotionChecks();
        TraceChecks.Run(Expect);
        KeyGuardChecks.Run(Expect);
        FocusChecks(Expect);
        Console.WriteLine(checks+" checks passed");
    }
}
