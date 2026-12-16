using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// Shift pairs rebuilt from the geometry of real 2560 × 1369 frames (body
// armour, quiver and gloves, 15 Dec 2026). The game drew no Equipped
// caption on any of them and put the worn card on the left. Only the
// layout is copied: names and rolls are invented, and no frame is stored.
static class ShiftFrameChecks {
    public const int W=2560,H=1369;
    internal class Card {
        public int Left,Top,Width=678;
        public string[] Rows;
        public Rectangle Bounds; // filled in by Draw
        public Fragment[] Lines; // what a perfect read would return, in frame pixels
    }
    internal class Layout {
        public string Name,Slot,Key;
        public Point Pointer;
        public Card Worn,Spare;
    }
    static readonly string[] Armour={"DUSK HIDE","GLADIATOR ARMOUR","BODY ARMOUR","ARMOUR: 363","EVASION RATING: 330",
        "REQUIRES: LEVEL 58, 51 STR, 51 DEX","+32 TO ARMOUR","+29 TO EVASION RATING","31% INCREASED ARMOUR AND EVASION",
        "+10% TO LIGHTNING RESISTANCE","+6 TO STUN THRESHOLD"};
    static readonly string[] Vest={"FROST WEAVE","CORSAIR VEST","BODY ARMOUR","EVASION RATING: 408","REQUIRES: LEVEL 45, 61 DEX",
        "+17 TO EVASION RATING","21% INCREASED EVASION RATING","+24% TO LIGHTNING RESISTANCE","+50 TO STUN THRESHOLD"};
    static readonly string[] Volant={"DREAD STING","VOLANT QUIVER","QUIVER","REQUIRES: LEVEL 60","22% INCREASED ARROW SPEED",
        "ADDS 10 TO 16 COLD DAMAGE TO ATTACKS","33% INCREASED DAMAGE WITH BOW SKILLS","10% INCREASED CRITICAL HIT CHANCE FOR ATTACKS"};
    static readonly string[] Broadhead={"BRAMBLE TIP","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 12","ADDS 2 TO 3 PHYSICAL DAMAGE TO ATTACKS",
        "ADDS 8 TO 11 FIRE DAMAGE TO ATTACKS","20% INCREASED CRITICAL HIT CHANCE FOR ATTACKS"};
    static readonly string[] Mitts={"GRIM GRASP","STOCKY MITTS","GLOVES","ARMOUR: 52","REQUIRES: LEVEL 33, 25 STR",
        "+41 TO MAXIMUM LIFE","+18% TO COLD RESISTANCE","+12 TO STRENGTH"};
    static readonly string[] Gauntlets={"STONE CLASP","STOCKY MITTS","GLOVES","ARMOUR: 61","REQUIRES: LEVEL 40, 31 STR",
        "+55 TO MAXIMUM LIFE","+9% TO COLD RESISTANCE","+20 TO STRENGTH"};
    public static Layout[] Layouts(){
        return new[]{
            new Layout{Name="body armour",Slot="body armours",Key="Evasion",Pointer=new Point(2070,867),
                Worn=new Card{Left=1037,Top=376,Rows=Armour},Spare=new Card{Left=1733,Top=436,Rows=Vest}},
            new Layout{Name="quiver",Slot="quivers",Key="Attack crit increase",Pointer=new Point(1942,857),
                Worn=new Card{Left=758,Top=372,Rows=Volant},Spare=new Card{Left=1598,Top=372,Rows=Broadhead}},
            new Layout{Name="gloves",Slot="gloves",Key="Life",Pointer=new Point(1974,997),
                Worn=new Card{Left=877,Top=610,Rows=Mitts},Spare=new Card{Left=1598,Top=625,Rows=Gauntlets}},
        };
    }
    // Mottled sand: sparse gold specks over brown that is not dark. Under a
    // translucent card it is what made the detected card run long.
    static void Ground(Bitmap b){
        using(var g=Graphics.FromImage(b)){
            g.Clear(Color.FromArgb(78,60,40));
            using(var speck=new SolidBrush(Color.FromArgb(150,125,85)))
                for(int y=0;y<H;y+=3)
                    for(int x=(y*7)%11;x<W;x+=11)g.FillRectangle(speck,x,y,2,2);
            // The inventory panel on the right is dark.
            using(var panel=new SolidBrush(Color.FromArgb(22,20,18)))g.FillRectangle(panel,W-(int)(H*.61),0,(int)(H*.61),H);
        }
    }
    static void Draw(Graphics g,Card c){
        using(var f=new Font("Georgia",23,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
        using(var gold=new SolidBrush(Color.FromArgb(244,211,127)))
        using(var blue=new SolidBrush(Color.FromArgb(163,163,255)))
        using(var edge=new Pen(Color.FromArgb(165,129,73)))
        using(var header=new SolidBrush(Color.FromArgb(54,42,28)))
        using(var body=new SolidBrush(Color.FromArgb(14,12,11))){
            int x=c.Left+c.Width/2;
            int[] gaps={0,30,40,30,30,34,38,32,32,32,32,32};
            int y=c.Top+8,bottom=c.Top+8;
            for(int i=0;i<c.Rows.Length;i++){y+=gaps[Math.Min(i,gaps.Length-1)];bottom=y+30;}
            bottom+=16;
            g.FillRectangle(body,c.Left,c.Top,c.Width,bottom-c.Top);
            g.FillRectangle(header,c.Left,c.Top,c.Width,72);
            g.DrawRectangle(edge,c.Left,c.Top,c.Width,bottom-c.Top);
            g.DrawLine(edge,c.Left,c.Top+72,c.Left+c.Width,c.Top+72);
            y=c.Top+8;
            int split=c.Rows[2]=="QUIVER"?4:5;
            c.Lines=new Fragment[c.Rows.Length];
            for(int i=0;i<c.Rows.Length;i++){
                y+=gaps[Math.Min(i,gaps.Length-1)];
                g.DrawString(c.Rows[i],f,i<2?gold:i<split?Brushes.LightGray:blue,x,y,fmt);
                int width=(int)g.MeasureString(c.Rows[i],f).Width;
                c.Lines[i]=new Fragment{Text=c.Rows[i],Box=new Rectangle(x-width/2,y+4,width,20)};
            }
            c.Bounds=Rectangle.FromLTRB(c.Left,c.Top,c.Left+c.Width,bottom);
        }
    }
    public static Bitmap Scene(Layout l,bool worn=true){
        var b=new Bitmap(W,H);
        Ground(b);
        b.SetResolution(96,96);
        using(var g=Graphics.FromImage(b)){
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if(worn)Draw(g,l.Worn);
            Draw(g,l.Spare);
            // The hovered spare sits on a green highlighted backpack square.
            using(var green=new SolidBrush(Color.FromArgb(18,70,24)))
                g.FillRectangle(green,l.Pointer.X-20,l.Pointer.Y-20,40,40);
        }
        return b;
    }
    // Card finding and placement only: no OCR, runs anywhere.
    public static void Geometry(Model model,Action<bool,string> expect){
        foreach(var l in Layouts()){
            using(var scene=Scene(l)){
                var a=Detect.Find(scene,l.Pointer,H);
                var b=a.IsEmpty?Rectangle.Empty:Detect.Find(scene,l.Pointer,H,a);
                expect(!a.IsEmpty && !b.IsEmpty && Detect.Find(scene,l.Pointer,H,a,b).IsEmpty,"both "+l.Name+" cards found, no third "+a+" "+b);
                var left=a.Left<b.Left?a:b;
                expect(Math.Abs(left.Left+left.Width/2-l.Worn.Bounds.Left-l.Worn.Width/2)<H/40,"worn "+l.Name+" card is the left one");
                expect(Comparison.Lone(scene,l.Pointer).IsEmpty,"a pair is not one card "+l.Name);
                // A perfect read of the worn card: the card ends at its own background.
                var crop=Rectangle.FromLTRB(left.Left,left.Top-H/18,left.Right,left.Bottom+H/23);
                var rows=l.Worn.Lines.Select(f=>new Fragment{Text=f.Text,Box=new Rectangle(f.Box.X-crop.X,f.Box.Y-crop.Y,f.Box.Width,f.Box.Height)}).ToArray();
                var worn=model.Read(rows,Build.Defaults()[0]);
                int end=Comparison.CardEnd(scene,left,worn,rows,crop);
                expect(worn!=null && worn.Slot==l.Slot && Math.Abs(end-l.Worn.Bounds.Bottom)<=3,
                    "worn "+l.Name+" card ends at its background, not the sand "+end+" vs "+l.Worn.Bounds.Bottom+" (found "+left.Bottom+")");
                expect(Comparison.CardEnd(scene,left,null,rows,crop)==left.Bottom,"no read rows keep the found card");
                var footer=rows.Concat(new[]{new Fragment{Text="CAN ONLY BE EQUIPPED",Box=new Rectangle(200,l.Worn.Bounds.Bottom+40-crop.Y,300,20)}}).ToArray();
                expect(Comparison.CardEnd(scene,left,worn,footer,crop)>=l.Worn.Bounds.Bottom+60,"text read below the card keeps its room "+l.Name);
            }
            using(var single=Scene(l,false)){
                var lone=Comparison.Lone(single,l.Pointer);
                expect(!lone.IsEmpty && Math.Abs(lone.Left+lone.Width/2-l.Spare.Bounds.Left-l.Spare.Width/2)<H/40,"one card seen "+l.Name+" "+lone);
                var size=ShiftHint.Measure(ShiftHint.OneCard,H);
                var spot=ShiftHint.Place(new Rectangle(0,0,W,H),lone,l.Pointer,size);
                expect(!spot.IsEmpty && !spot.IntersectsWith(l.Spare.Bounds) && !spot.Contains(l.Pointer),"one-card hint beside the card "+l.Name+" "+spot);
            }
        }
        // Taller text, as Windows measures Cambria, must still fit the corner.
        var tall=ShiftHint.Place(new Rectangle(0,0,W,H),Rectangle.Inflate(new Rectangle(2540,1350,1,1),27,27),new Point(2540,1350),new Size(470,60));
        expect(!tall.IsEmpty && new Rectangle(0,0,W,H).Contains(tall) && !tall.Contains(2540,1350),"tall held hint fits the corner "+tall);
        var held=ShiftHint.Place(new Rectangle(0,0,W,H),Rectangle.Inflate(new Rectangle(2540,1350,1,1),27,27),new Point(2540,1350),ShiftHint.Measure(ShiftHint.Held,H));
        expect(!held.IsEmpty && new Rectangle(0,0,W,H).Contains(held) && !held.Contains(2540,1350),"held hint stays on screen in a corner "+held);
    }
    // The full Shift read on the generated pairs. Needs Windows OCR.
    public static void Read(Model model,Action<bool,string> expect){
        foreach(var l in Layouts()){
            var build=Build.Defaults()[0].Snapshot();
            using(var scene=Scene(l)){
                var neutral=Comparison.Read(scene,l.Pointer,model,build).Result;
                expect(neutral!=null && neutral.Slot==l.Slot,"read the "+l.Name+" pair without a caption");
                expect(neutral.Delta(l.Key)=="" && neutral.Checklist.Pick==null,"no caption and no Alt reading: no side "+l.Name);
                expect(!neutral.TrackEquipped(build),"no caption never tracks "+l.Name);
                neutral.Place(scene,l.Pointer);
                // The banner alone; the card tags sit above the cards by design.
                var box=neutral.BannerBox;
                int lower=Math.Max(l.Worn.Bounds.Bottom,l.Spare.Bounds.Bottom);
                expect(!box.IsEmpty && !box.Contains(l.Pointer) && !box.IntersectsWith(l.Worn.Bounds) && !box.IntersectsWith(l.Spare.Bounds),
                    "panel clear of both "+l.Name+" cards and the pointer "+box);
                // Body armour and quiver have room below. Before the card end
                // fix the found worn card reached the screen edge.
                if(l.Name!="gloves" || box.Top>=lower)
                    expect(box.Top>=lower && box.Top-lower<=H/24,"panel hugs the lower "+l.Name+" card, not the sand "+box.Top+" vs "+lower);
                var worn=model.Read(l.Worn.Rows,build);
                expect(build.Inspect(l.Slot,worn),"save the worn "+l.Name+" on Alt");
                var sided=Comparison.Read(scene,l.Pointer,model,build).Result;
                expect(sided!=null && sided.Delta(l.Key)!="","an exact Alt match puts the worn "+l.Name+" on the left");
            }
        }
    }
    // Lens with mocked keys over the generated armour pair.
    public static void Hints(Action<bool,string> expect){
        var l=Layouts()[0];
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        using(var single=Scene(l,false))
        using(var lens=new Lens(false,true,path)){
            Game.Fixture=single;
            Game.Shots=0;
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Action<Point> move=p=>{Game.Pointer=p;lens.TestTick();};
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading && wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"Shift read finished");
            };
            move(l.Pointer);
            Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(150);lens.TestTick();finish();
            expect(Game.Shots==1 && !lens.Showing && lens.TestHint==ShiftHint.OneCard,"one card seen: one capture and a hint "+lens.TestHint);
            Game.ShiftDown=false;lens.TestTick();lens.TestClearHint();
            // Hold Shift, slide to another backpack square and rest there.
            Game.ShiftDown=true;lens.TestTick();
            move(new Point(2300,1000));
            Thread.Sleep(200);lens.TestTick();
            expect(Game.Shots==1 && lens.TestHint==ShiftHint.Held,"held Shift onto a new square: hint, no capture "+lens.TestHint);
            lens.TestClearHint();
            Thread.Sleep(200);lens.TestTick();
            expect(lens.TestHint==null,"the held hint shows once");
            // Back to the square where Shift was pressed: nothing to say.
            Game.ShiftDown=false;move(l.Pointer);
            Game.ShiftDown=true;lens.TestTick();
            move(new Point(l.Pointer.X+30,l.Pointer.Y+120));move(l.Pointer);
            Thread.Sleep(200);lens.TestTick();
            expect(lens.TestHint==null && Game.Shots==1,"returning to the pressed square says nothing");
            // Released before resting: nothing either.
            move(new Point(2300,1000));Game.ShiftDown=false;lens.TestTick();
            Thread.Sleep(200);Game.ShiftDown=true;lens.TestTick();
            expect(lens.TestHint==null,"a fresh press clears the held state");
            Game.ShiftDown=false;lens.TestTick();
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
            Game.Fixture=null;Game.Mock=false;
        }
    }
    // Alt held and slid to another item (audit 4, B2). A note, never a
    // second capture, and only after that hold showed a result. A blank
    // frame: the amulet hold gives a worn-slot outcome ("Not saved"), a hold
    // in the world gives none. No OCR needed.
    public static void AltSlide(Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        using(var blank=new Bitmap(W,H))
        using(var lens=new Lens(false,true,path)){
            Game.Fixture=blank;Game.Shots=0;
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Action<Point> move=p=>{Game.Pointer=p;lens.TestTick();};
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading && wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"Alt read finished");
            };
            var amulet=new Point(2266,308);
            var ring=new Point(2263,388);
            expect(Inventory.AtSlot(new Size(W,H),amulet)=="amulets" && Inventory.AtSlot(new Size(W,H),ring)!="amulets","amulet and ring squares differ");
            Action<Point> press=p=>{
                Game.AltDown=false;move(p);
                Game.AltDown=true;lens.TestTick();Thread.Sleep(150);lens.TestTick();finish();
            };
            press(amulet);
            expect(Game.Shots==1 && lens.TestHint==null,"Alt on the amulet: one capture, no note yet");
            move(ring);
            Thread.Sleep(200);lens.TestTick();
            expect(Game.Shots==1 && lens.TestHint==ShiftHint.HeldAlt,"held Alt onto ring 1: note, no capture "+lens.TestHint);
            lens.TestClearHint();
            Thread.Sleep(200);lens.TestTick();
            expect(lens.TestHint==null && Game.Shots==1,"the Alt note shows once");
            // Released before resting: nothing.
            press(amulet);lens.TestClearHint();
            move(ring);Game.AltDown=false;lens.TestTick();
            Thread.Sleep(200);Game.AltDown=true;lens.TestTick();
            expect(lens.TestHint==null,"releasing Alt clears the slide");
            // Alt held in the world (ground labels): no result, so no note.
            var world=new Point(600,700);
            press(world);
            expect(Game.Shots==3,"Alt in the world: one capture");
            move(new Point(900,500));
            Thread.Sleep(200);lens.TestTick();Thread.Sleep(200);lens.TestTick();
            expect(lens.TestHint==null && Game.Shots==3,"Alt held in the world and moved: no note "+lens.TestHint);
            Game.AltDown=false;lens.TestTick();
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
            Game.Fixture=null;Game.Mock=false;
        }
    }
    // A click while Alt is held (the press log of 15 Dec: 8 finished Alt reads
    // thrown away). After the capture the click keeps the hold and its result;
    // before the capture it still cancels, and a click alone never reads.
    public static void AltClick(Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        using(var blank=new Bitmap(W,H))
        using(var lens=new Lens(false,true,path)){
            Game.Fixture=blank;Game.Shots=0;
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Action<Point> move=p=>{Game.Pointer=p;lens.TestTick();};
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading && wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"Alt read finished");
            };
            var amulet=new Point(2266,308);
            var ring=new Point(2263,388);
            move(amulet);
            Game.AltDown=true;lens.TestTick();Thread.Sleep(150);lens.TestTick();
            Game.ClickDown=true;lens.TestTick();
            expect(lens.TestClicked,"a click after the capture is noted");
            finish();
            Game.ClickDown=false;lens.TestTick();
            expect(Game.Shots==1,"Alt then click: one capture");
            move(ring);
            Thread.Sleep(200);lens.TestTick();
            expect(lens.TestHint==ShiftHint.HeldAlt,"the hold outlived the click, so sliding on says release "+lens.TestHint);
            Game.AltDown=false;lens.TestTick();
            expect(!lens.TestClicked,"releasing Alt forgets the click");
            // A click before the capture cancels as before: no capture at all.
            lens.TestClearHint();
            move(amulet);
            Game.AltDown=true;lens.TestTick();
            Game.ClickDown=true;lens.TestTick();
            Thread.Sleep(150);lens.TestTick();
            Game.ClickDown=false;lens.TestTick();Thread.Sleep(150);lens.TestTick();
            expect(Game.Shots==1 && !lens.TestClicked,"a click before the capture: no read");
            Game.AltDown=false;lens.TestTick();
            // Shift + Alt + click is the game's price check: never outlasted.
            Game.Shots=0;
            Game.ShiftDown=true;Game.AltDown=true;lens.TestTick();Thread.Sleep(200);lens.TestTick();
            Game.ClickDown=true;lens.TestTick();
            expect(!lens.TestClicked,"Shift + Alt with a click is not kept");
            finish();
            Game.ClickDown=Game.ShiftDown=Game.AltDown=false;lens.TestTick();
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
            Game.Fixture=null;Game.Mock=false;
        }
    }
    // 15 Dec 2026 saved reads: a magic card's blue name sits above grey base and
    // requirement lines, so Detect ended the card at its name. Drawn magic and
    // rare cards side by side at 2560 x 1369 and 1920 x 1080; no OCR needed.
    public static void MagicCards(Action<bool,string> expect){
        foreach(var size in new[]{new Size(2560,1369),new Size(1920,1080)}){
            int h=size.Height;
            float k=h/1369f;
            using(var frame=new Bitmap(size.Width,size.Height))
            using(var g=Graphics.FromImage(frame))
            using(var f=new Font("Georgia",23*k,GraphicsUnit.Pixel))
            using(var name=new Font("Georgia",25*k,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
            using(var blue=new SolidBrush(Color.FromArgb(136,136,255)))
            using(var grey=new SolidBrush(Color.FromArgb(160,160,160)))
            using(var ground=new SolidBrush(Color.FromArgb(70,58,44)))
            using(var body=new SolidBrush(Color.FromArgb(14,12,11)))
            using(var header=new SolidBrush(Color.FromArgb(28,28,52))){
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.FillRectangle(ground,0,0,size.Width,size.Height);
                Func<int,int,string[],int,int> card=(left,top,rows,blueFrom)=>{
                    int x=(int)(left*k),y=(int)(top*k),w=(int)(560*k),line=(int)(32*k);
                    int height=(int)(60*k)+line*rows.Length;
                    g.FillRectangle(body,x,y,w,height);
                    g.FillRectangle(header,x,y,w,(int)(44*k));
                    int last=0;
                    for(int i=0;i<rows.Length;i++){
                        var ink=i==0 || i>=blueFrom?(Brush)blue:grey;
                        int at=y+(int)(8*k)+(i==0?0:(int)(20*k))+line*i;
                        g.DrawString(rows[i],i==0?name:f,ink,x+w/2,at,fmt);
                        if(i>=blueFrom)last=at+line;
                    }
                    return last;
                };
                // Magic amulet as in the saved read: blue name, grey type and requirement, blue modifiers.
                int end=card(1480,520,new[]{"Layered Amber Amulet of the Kiln","AMULET","REQUIRES: LEVEL 28","","+15 TO STRENGTH","19% INCREASED ARMOUR","+24% TO FIRE RESISTANCE"},4);
                // Magic quiver: two grey property lines more before the first modifier.
                int quiverEnd=card(780,400,new[]{"Smouldering Broadhead Quiver of the Panther","QUIVER","ADDS 1 TO 3 PHYSICAL DAMAGE","REQUIRES: LEVEL 35","","ADDS 3 TO 9 FIRE DAMAGE TO ATTACKS","+24 TO DEXTERITY"},5);
                var amulet=Detect.Find(frame,new Point((int)(1760*k),(int)(540*k)),h);
                expect(!amulet.IsEmpty && amulet.Bottom>=end-(int)(32*k),"magic amulet card reaches its last modifier at "+h+": "+amulet+" vs "+end);
                var quiver=Detect.Find(frame,new Point((int)(1060*k),(int)(420*k)),h,amulet);
                expect(!quiver.IsEmpty && quiver.Bottom>=quiverEnd-(int)(32*k),"magic quiver card reaches its last modifier at "+h+": "+quiver+" vs "+quiverEnd);
            }
        }
        // The type is found past map labels above a card (Model.HeaderLines).
        var model=new Model();
        var labels=new[]{"Varric","Oswald","Sebastian","Alva","Well","Dorian","Reforging Bench","Ange","Waypoint","Forgemaster's Bench","Stash"};
        var bow=model.Read(labels.Concat(new[]{"DIRE BANE","GREATBOW","BOW","QUALITY: +40%","PHYSICAL DAMAGE: 177-350","REQUIRES: LEVEL 58, 66 STR, 66 DEX",
            "18% INCREASED PHYSICAL DAMAGE","39% INCREASED PHYSICAL DAMAGE","+131 TO ACCURACY RATING"}),Build.Defaults()[0]);
        expect(bow!=null && bow.Slot=="bows" && bow.Base=="Greatbow","Greatbow found under 11 map labels: "+(bow==null?"none":bow.Slot+" "+bow.Base));
        expect(model.Read(labels.Concat(new[]{"REQUIRES: LEVEL 58","GREATBOW"}),Build.Defaults()[0])==null,"a requirements line still ends the search");
    }
    // Shift on a worn ring (saved read, 15 Dec 2026 20:51, 2560 x 1369): the
    // game showed one card at the window top, and the blue waypoint circle on
    // the floor under the character passed for a second card (box 1011,87
    // 692x604, score 37 against the ring's 1460). The cards here copy that
    // layout; the glow is short dashed blue strips on a dark floor (the top
    // and bottom of the circle), drawn pixel by pixel so Windows and other
    // renderers give the same frame. Each gave the old Detect a second card
    // scoring 35 to 75, 0.04 to 0.08 of the ring's, near the real 0.025.
    public static void WornRingGlow(Action<bool,string> expect){
        foreach(var size in new[]{new Size(2560,1369),new Size(1920,1080)}){
            int h=size.Height;
            float k=h/1369f;
            foreach(var glowSize in new[]{new Size(200,2),new Size(160,3)}){
                int strips=glowSize.Height;
                using(var frame=new Bitmap(size.Width,size.Height))
                using(var g=Graphics.FromImage(frame))
                using(var f=new Font("Georgia",23*k,GraphicsUnit.Pixel))
                using(var name=new Font("Georgia",25*k,GraphicsUnit.Pixel))
                using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
                using(var blue=new SolidBrush(Color.FromArgb(136,136,255)))
                using(var grey=new SolidBrush(Color.FromArgb(160,160,160)))
                using(var gold=new SolidBrush(Color.FromArgb(230,200,120)))
                using(var ground=new SolidBrush(Color.FromArgb(70,58,44)))
                using(var floor=new SolidBrush(Color.FromArgb(22,24,30)))
                using(var body=new SolidBrush(Color.FromArgb(14,12,11)))
                using(var header=new SolidBrush(Color.FromArgb(52,40,22)))
                using(var rule=new Pen(Color.FromArgb(190,150,80),Math.Max(2,3*k)))
                using(var glow=new SolidBrush(Color.FromArgb(120,130,240))){
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.FillRectangle(ground,0,0,size.Width,size.Height);
                    var rows=new[]{"ONSLAUGHT KNOT","SAPPHIRE RING","REQUIRES: LEVEL 40","+22% TO COLD RESISTANCE","+31 TO DEXTERITY","+12% TO LIGHTNING RESISTANCE","+58 TO ACCURACY RATING"};
                    int x=(int)(1730*k),w=(int)(560*k),line=(int)(32*k),height=(int)(76*k)+line*rows.Length;
                    g.FillRectangle(body,x,0,w,height);
                    g.FillRectangle(header,x,0,w,(int)(56*k));
                    // The title rule, 15 px below the window top as on the saved frame.
                    g.DrawLine(rule,x,(int)(15*k),x+w,(int)(15*k));
                    for(int i=0;i<rows.Length;i++){
                        var ink=i==0?(Brush)gold:i<3?grey:blue;
                        g.DrawString(rows[i],i==0?name:f,ink,x+w/2,(int)(24*k)+(i==0?0:(int)(20*k))+line*i,fmt);
                    }
                    int cx=(int)(1358*k),cy=(int)(590*k),span=(int)(glowSize.Width*k);
                    g.FillRectangle(floor,cx-(int)(210*k),cy-(int)(120*k),(int)(420*k),(int)(240*k));
                    for(int i=0;i<strips;i++)
                        foreach(int y in new[]{cy-(int)(80*k)+6*i,cy+(int)(80*k)-6*i})
                            for(int dx=-span/2;dx<span/2;dx+=6)g.FillRectangle(glow,cx+dx,y,2,3);
                    var mouse=new Point((int)(1991*k),(int)(377*k));
                    var ring=Detect.Find(frame,mouse,h);
                    expect(!ring.IsEmpty && Math.Abs(ring.Left+ring.Width/2-(x+w/2))<h/40,"worn ring card found at "+h+", glow "+glowSize+": "+ring);
                    var other=ring.IsEmpty?Rectangle.Empty:Detect.Find(frame,mouse,h,ring);
                    expect(other.IsEmpty,"waypoint glow is no second card at "+h+", glow "+glowSize+": "+other);
                    expect(Comparison.Lone(frame,mouse)==ring,"Shift sees one card (the worn ring) at "+h+", glow "+glowSize);
                }
            }
        }
    }
    // Shift on spare magic boots beside worn rare ones (saved read, 16 Dec 2026
    // 08:22, 2560 x 1369, issue 119): the magic card had one blue modifier row,
    // so it scored 177 against the rare card's 1996 (0.089), under the 1/8 bar
    // the glow check above set, and Shift said it needed two readable items.
    // The cards copy that layout: the rare card left, the magic card right with
    // its pale blue name (151,185,255 on the saved frame, too green to count
    // as a modifier row) and one blue row. The rare card has eight rows and the
    // magic row is shorter, so the drawn share (about 0.07) stays under 1/8
    // whatever renders the text: the old Detect fails both sizes here.
    public static void OneRowMagic(Action<bool,string> expect){
        foreach(var size in new[]{new Size(2560,1369),new Size(1920,1080)}){
            int h=size.Height;
            float k=h/1369f;
            using(var frame=new Bitmap(size.Width,size.Height))
            using(var g=Graphics.FromImage(frame))
            using(var f=new Font("Georgia",23*k,GraphicsUnit.Pixel))
            using(var name=new Font("Georgia",25*k,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
            using(var blue=new SolidBrush(Color.FromArgb(136,136,255)))
            using(var grey=new SolidBrush(Color.FromArgb(160,160,160)))
            using(var gold=new SolidBrush(Color.FromArgb(230,200,120)))
            using(var magicName=new SolidBrush(Color.FromArgb(151,185,255)))
            using(var ground=new SolidBrush(Color.FromArgb(70,58,44)))
            using(var body=new SolidBrush(Color.FromArgb(14,12,11)))
            using(var rareHeader=new SolidBrush(Color.FromArgb(52,40,22)))
            using(var magicHeader=new SolidBrush(Color.FromArgb(28,28,52)))
            using(var rule=new Pen(Color.FromArgb(190,150,80),Math.Max(2,3*k))){
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.FillRectangle(ground,0,0,size.Width,size.Height);
                Func<int,int,int,string[],int,bool,int> card=(left,top,width,rows,blueFrom,rare)=>{
                    int x=(int)(left*k),y=(int)(top*k),w=(int)(width*k),line=(int)(30*k);
                    g.FillRectangle(body,x,y,w,(int)(70*k)+line*rows.Length);
                    g.FillRectangle(rare?rareHeader:magicHeader,x,y,w,(int)(56*k));
                    if(rare)g.DrawLine(rule,x,y,x+w,y);
                    for(int i=0;i<rows.Length;i++){
                        var ink=i<(rare?2:1)?(rare?(Brush)gold:magicName):i>=blueFrom?blue:grey;
                        g.DrawString(rows[i],i<2?name:f,ink,x+w/2,y+(int)(10*k)+(i<2?0:(int)(30*k))+line*i,fmt);
                    }
                    return x+w/2;
                };
                int worn=card(715,255,920,new[]{"NEMESIS TRACK","CINCHED BOOTS","BOOTS","EVASION RATING: 440","REQUIRES: LEVEL 65, 86 DEX",
                    "35% INCREASED MOVEMENT SPEED","98% INCREASED EVASION RATING","+151 TO MAXIMUM LIFE","+21% TO LIGHTNING RESISTANCE",
                    "GAIN DEFLECTION RATING EQUAL TO 23% OF EVASION RATING","+9 TO STRENGTH AND DEXTERITY",
                    "+18% TO COLD RESISTANCE AND +12% TO FIRE RESISTANCE","+44 TO EVASION RATING AND +20 TO MAXIMUM MANA"},5,true);
                int spare=card(1660,325,560,new[]{"Healthy Pious Leggings","BOOTS","ARMOUR: 126","ENERGY SHIELD: 35","REQUIRES: LEVEL 61, 45 STR, 45 INT",
                    "+9 TO DEXTERITY"},5,false);
                var mouse=new Point((int)(1943*k),(int)(1017*k));
                var a=Detect.Find(frame,mouse,h);
                var b=a.IsEmpty?Rectangle.Empty:Detect.Find(frame,mouse,h,a);
                expect(!a.IsEmpty && Math.Abs(a.Left+a.Width/2-worn)<h/40,"worn rare boots card found at "+h+": "+a);
                expect(!b.IsEmpty && Math.Abs(b.Left+b.Width/2-spare)<h/40,"one-row magic boots card is the second card at "+h+": "+b);
                expect(b.IsEmpty || Detect.Find(frame,mouse,h,a,b).IsEmpty,"no third card at "+h);
            }
        }
    }
    // What Shift says when it builds no comparison: fixed words for the log,
    // a note only when a card showed beside the pointer.
    public static void Misses(Action<bool,string> expect){
        expect(new ShiftMiss(0,ShiftMiss.NoCard,null,null).Note(false)==null,"no card: Shift in play, no note");
        expect(new ShiftMiss(2,ShiftMiss.NotPair,null,null).Note(false)==null,"two cards apart: no note");
        expect(new ShiftMiss(1,ShiftMiss.OneCard,null,null).Note(true)==ShiftHint.OneCardDetail,"one card, Shift + Alt");
        expect(new ShiftMiss(3,ShiftMiss.ThreeCards,null,null).Note(false)==ShiftHint.Three,"three cards");
        var gloves=new Item{Slot="gloves"};
        var bow=new Item{Slot="bows"};
        var m=new ShiftMiss(2,ShiftMiss.Types,gloves,bow);
        expect(m.Log=="2, types gloves / bows, different item types","log names both types: "+m.Log);
        expect(m.Status=="Need two readable items of the same type","tray wording kept for a type mismatch");
        // 15 Dec: an amulet pair left the right card unread 6 times out of 6 and
        // the note said "press again". A failed card has had its second look, so
        // the note names it and never asks for the same press.
        var u=new ShiftMiss(2,ShiftMiss.Unread,new Item{Slot="amulets"},null,null,Model.NoType);
        expect(u.Log=="2, types amulets / no item type, a card unread","an unread card's reason in the log: "+u.Log);
        expect(u.Note(false)=="Couldn't read the right card's item type.","names the right card: "+u.Note(false));
        expect(new ShiftMiss(2,ShiftMiss.Unread,null,gloves,Model.NoType,null).Note(false)=="Couldn't read the left card's item type.","names the left card");
        var unid=new ShiftMiss(2,ShiftMiss.Unread,gloves,null,null,Model.Unidentified);
        expect(unid.Note(false)==ShiftHint.Unidentified && unid.Status==ShiftHint.Unidentified,"an unidentified spare says so");
        foreach(var r in new[]{ShiftMiss.Unread,ShiftMiss.Types,ShiftMiss.BothWorn,ShiftMiss.NoShared,ShiftMiss.ThreeCards}){
            var note=new ShiftMiss(r==ShiftMiss.ThreeCards?3:2,r,gloves,null,null,Model.NoType).Note(true);
            expect(note!=null && !note.Contains("again"),"no 'press again' for "+r+": "+note);
        }
        expect(Model.Unread(new[]{new Fragment{Text="Amulet"},new Fragment{Text="Unidentified"}})==Model.Unidentified &&
            Model.Unread(new[]{new Fragment{Text="Unldentified"}})==Model.Unidentified &&
            Model.Unread(new[]{new Fragment{Text="Requires Level 40"}})==Model.NoType,"Model.Unread tells unidentified from no type");
        expect(new ShiftMiss(2,ShiftMiss.NoShared,gloves,gloves).Note(false)==ShiftHint.NoShared,"no shared stats");
        foreach(var text in new[]{ShiftHint.Three,ShiftHint.NoShared,ShiftHint.NoRoom,ShiftHint.Unidentified,"Couldn't read the right card's item type.","The two cards read as different items."})
            expect(ShiftHint.Measure(text,1080).Width<1080*0.62,"note fits beside a card at 1080: "+text);
    }
    // Rows Windows OCR returned on the runner for the drawn 1080 quiver pair
    // (PR 86): serif "TT" read as "IT", and the spare's "20%" dropped.
    static void OcrSlips(Model model,Action<bool,string> expect){
        var build=Build.Defaults()[0];
        Func<string[],Item> read=rows=>{int y=10;return model.Read(rows.Select(t=>{y+=30;return new Fragment{Text=t,Box=new Rectangle(40,y,400,20)};}),build);};
        var worn=read(new[]{"DREAD STING","VOLANT QUIVER","QUIVER","REQUIRES: LEVEL 60","22% INCREASED ARROW SPEED",
            "ADDS 10 TO 16 COLD DAMAGE TO AITACKS","33% INCREASED DAMAGE WITH BOW SKILLS","10% INCREASED CRITICAL HIT CHANCE FOR AITACKS"});
        var spare=read(new[]{"BRAMBLE TIP","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 12","ADDS 2 TO 3 PHYSICAL DAMAGE TO A\"ITACKS",
            "ADDS 8 TO 11 FIRE DAMAGE TO ATTACKS","20% INCREASED CRITICAL HIT CHANCE FOR AITACKS"});
        expect(worn!=null && worn.Stats.Any(t=>t.Text=="10% increased Critical Hit Chance for attacks" || t.Text.EndsWith("for attacks",StringComparison.OrdinalIgnoreCase) && t.Text.StartsWith("10%")),
            "OCR \"AITACKS\" reads as attacks");
        var pair=Comparison.Match(worn,spare,false,false,build,new Rectangle(0,0,100,100));
        expect(pair!=null && pair.Keys.Contains("Attack crit increase"),"quiver pair with OCR \"AITACKS\" shares attack crit "+(pair==null?"none":string.Join(",",pair.Keys)));
        var lost=read(new[]{"BRAMBLE TIP","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 12","ADDS 2 TO 3 PHYSICAL DAMAGE TO ATTACKS",
            "ADDS 8 TO 11 FIRE DAMAGE TO ATTACKS","INCREASED CRITICAL HIT CHANCE FOR ATTACKS"});
        expect(lost!=null && lost.State=="Check reading","a dropped leading percent asks for a re-read");
        // Seen on CI's real OCR of drawn stash cards: a stray quote after the last
        // word, and "Xitacks". Either one kept a saved item from matching its card.
        var slips=read(new[]{"BRAMBLE TIP","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 58","ADDS 1 TO 3 PHYSICAL DAMAGE TO ATTACKS",
            "ADDS 2 TO 5 PHYSICAL DAMAGE TO XITACKS","+38% TO FIRE RESISTANCE","+24 TO DEXTERITY'"});
        expect(slips!=null && slips.Stats.Count(t=>t.Text.EndsWith("Physical Damage to attacks",StringComparison.OrdinalIgnoreCase))==2,
            "OCR \"XITACKS\" reads as attacks");
        expect(slips!=null && slips.Stats.Any(t=>t.Text=="+24 to Dexterity" || t.Text.Equals("+24 TO DEXTERITY",StringComparison.OrdinalIgnoreCase)),
            "a stray quote after the last word is dropped");
        var bow=read(new[]{"GALE WING","ADHERENT BOW","BOW","PHYSICAL DAMAGE: 65 122","ATTACKS PER SECOND: 1.40","+63 TO MAXIMUM LIFE"});
        expect(bow!=null && bow.Properties.Any(p=>p.EndsWith("65-122")),"a damage range that lost its dash reads as 65-122 (1080 bow Alt \"Rolls unclear\")");
    }
    public static void Run(Model model,Action<bool,string> expect){
        OcrSlips(model,expect);
        Geometry(model,expect);
        Read(model,expect);
        Hints(expect);
        AltSlide(expect);
    }
}
