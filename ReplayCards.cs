using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

// Check.exe replay-cards <folder>: draw 1920 x 1080 frames and write replay
// cases beside them (docs/testing/2026-12-15-clip-replay.md), then replay
// them. The frames are drawn, not recorded: invented names and rolls on the
// geometry measured from the owner's 2560-wide clips, scaled the way the game
// scales its UI (right edge anchored, by client height). No play is stored.
// They mirror the private 2560 clip cases: I, Alt on each slot, the rims of
// the amulet and ring squares, the key hint box, Shift pairs and a wide bow card.
static class ReplayCards {
    // The client size being drawn: 1920 x 1080, or 2560 x 1369 for the stash cases.
    static int W=1920,H=1080;
    // Design space: the 2560 x 1369 client of AltSlotChecks and ShiftFrameChecks.
    const int DW=2560,DH=1369;
    static float K=(float)H/DH;
    static void Size(int width,int height){W=width;H=height;K=(float)H/DH;}
    static Point P(int x,int y){return new Point((int)Math.Round(W-(DW-x)*K),(int)Math.Round(y*K));}

    // Icon boxes at 2560 x 1369 (as AltSlotChecks), in SlotNames order.
    static readonly string[] Names={"quiver","helmet","body","gloves","boots","belt","amulet","ring1","ring2","bow"};
    static readonly Rectangle[] Icons={
        new Rectangle(2338,163,124,256),new Rectangle(2074,145,127,125),new Rectangle(2074,295,127,194),
        new Rectangle(1909,447,124,122),new Rectangle(2241,447,122,122),new Rectangle(2075,516,124,52),
        new Rectangle(2241,280,56,56),new Rectangle(1976,363,56,56),new Rectangle(2241,363,56,56),new Rectangle(1811,163,125,256)
    };
    // The game's hover squares, measured at a 2560 x 1372 client (SlotHoverChecks).
    static readonly Rectangle[] Squares={
        Rectangle.FromLTRB(2334,156,2466,424),Rectangle.FromLTRB(2072,142,2204,272),Rectangle.FromLTRB(2072,290,2204,490),
        Rectangle.FromLTRB(1908,440,2040,572),Rectangle.FromLTRB(2236,440,2368,572),Rectangle.FromLTRB(2072,506,2204,572),
        Rectangle.FromLTRB(2236,274,2302,340),Rectangle.FromLTRB(1974,358,2040,424),Rectangle.FromLTRB(2236,358,2302,424),
        Rectangle.FromLTRB(1810,156,1942,424)
    };
    static Rectangle Square(int i){
        double k=H/1372.0;var r=Squares[i];
        return Rectangle.FromLTRB(W-(int)Math.Round((2560-r.Left)*k),(int)Math.Round(r.Top*k),
            W-(int)Math.Round((2560-r.Right)*k),(int)Math.Round(r.Bottom*k));
    }
    static int Slot(string name){return Array.IndexOf(Names,name);}
    static Point Centre(int i){var r=Icons[i];return P(r.X+r.Width/2,r.Y+r.Height/2);}
    // Examples.Items rows for each slot (AltSlotChecks order), Ring 2 its own ring.
    static readonly int[] Item={0,1,4,6,2,8,3,7,-1,5};
    static string[] Rows(int i,bool bag){
        var input=i==8?new[]{"SECOND SIGN","IRON RING","RING"}:Examples.Items[Item[i]];
        return new[]{input[0],input[1],input[2],i==9?"PHYSICAL DAMAGE: 65-122":"REQUIRES: LEVEL 58",i==9?"Attacks Per Second: 1.40":"",
            bag?"+102 TO MAXIMUM LIFE":i==8?"+75 TO MAXIMUM LIFE":"+63 (60-69) TO MAXIMUM LIFE","+38% TO FIRE RESISTANCE","+24 TO DEXTERITY"};
    }

    class Scene : IDisposable {
        public readonly Bitmap Bitmap=new Bitmap(W,H,PixelFormat.Format32bppArgb);
        public readonly Graphics G;
        public Scene(bool sand){
            Bitmap.SetResolution(96,96);
            G=Graphics.FromImage(Bitmap);
            G.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            G.Clear(Color.FromArgb(28,26,24));
            Design();
            if(sand){
                // Mottled sand left of the panel (ShiftFrameChecks): what made found cards run long.
                using(var ground=new SolidBrush(Color.FromArgb(78,60,40)))G.FillRectangle(ground,0,0,DW-(int)(DH*.61),DH);
                using(var speck=new SolidBrush(Color.FromArgb(150,125,85)))
                    for(int y=0;y<DH;y+=3)for(int x=(y*7)%11;x<DW-(int)(DH*.61);x+=11)G.FillRectangle(speck,x,y,2,2);
            }
            using(var h=new Font("Georgia",24,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                G.FillRectangle(Brushes.Wheat,1980,67,315,44);
                G.DrawString("INVENTORY",h,Brushes.Black,2138,89,fmt);
                G.FillEllipse(Brushes.DarkRed,2498,70,34,34);
            }
            // Distinct icon shapes, so a neighbour's change is real evidence.
            for(int i=0;i<Icons.Length;i++){
                var r=Icons[i];
                G.FillRectangle(Brushes.Black,r);
                G.FillRectangle(Brushes.Silver,r.X,r.Y,r.Width*(2+i%3)/6,r.Height*(3+i/3%3)/6);
            }
        }
        // Draw in 2560 x 1369 numbers: text renders crisp at the scaled size.
        public void Design(){G.ResetTransform();G.TranslateTransform(W-DW*K,0);G.ScaleTransform(K,K);}
        public void Client(){G.ResetTransform();}
        public void Dispose(){G.Dispose();Bitmap.Dispose();}
    }
    // An AltSlotChecks style card: rows centred on x, top at top (design space).
    static Rectangle Card(Scene s,int x,int top,int width,string[] rows){
        s.Design();
        using(var f=new Font("Georgia",21,GraphicsUnit.Pixel))
        using(var blue=new SolidBrush(Color.FromArgb(158,158,250)))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            int height=50+30*rows.Length;
            s.G.FillRectangle(Brushes.Black,x-width/2,top,width,height);
            s.G.DrawRectangle(Pens.Gold,x-width/2,top,width,71);
            for(int j=0;j<rows.Length;j++){
                int y=j<2?23+29*j:105+30*(j-2);
                s.G.DrawString(j==4?rows[j]:rows[j].ToUpperInvariant(),f,j<2?Brushes.Gold:j<5?Brushes.LightGray:blue,x,top+y,fmt);
            }
            return new Rectangle(x-width/2,top,width,height);
        }
    }
    static void WornCard(Scene s,int i,int width=545){
        var r=Icons[i];
        if(i==9)width=690;
        Card(s,r.Left-width/2-18,145,width,Rows(i,false));
    }
    // The game's key hint beside the hovered item ("Alt Inspect", "Shift Alt Price Check").
    static void KeyHint(Scene s,Point p,int square){
        s.Client();
        int left=square<0?p.X+H/28:Square(square).Right+H/28;
        using(var f=new Font("Georgia",H/90f,GraphicsUnit.Pixel))
        using(var box=new SolidBrush(Color.FromArgb(40,36,30)))
        using(var edge=new Pen(Color.FromArgb(120,104,70)))
        using(var text=new SolidBrush(Color.FromArgb(222,214,196))){
            s.G.FillRectangle(box,left,p.Y-6,H*7/100,H/45);s.G.DrawRectangle(edge,left,p.Y-6,H*7/100,H/45);
            s.G.DrawString("ALT  Inspect",f,text,left+4,p.Y-4);
            s.G.FillRectangle(box,left,p.Y+18,H*14/100,H/45);s.G.DrawRectangle(edge,left,p.Y+18,H*14/100,H/45);
            s.G.DrawString("SHIFT  ALT  Price Check",f,text,left+4,p.Y+20);
        }
    }
    // The magenta pointer crystal: its tip at p, the body below and right.
    static void Pointer(Scene s,Point p){
        s.Client();
        s.G.SmoothingMode=SmoothingMode.None;
        using(var m=new SolidBrush(Color.FromArgb(205,40,190))){
            int a=H*3/100,b=H*4/100;
            s.G.FillPolygon(m,new[]{p,new Point(p.X+a,p.Y+b/2),new Point(p.X+a/2,p.Y+b),new Point(p.X+a/5,p.Y+b*3/4)});
        }
    }
    static void Save(Scene s,string dir,string name){s.Bitmap.Save(Path.Combine(dir,name),ImageFormat.Png);}

    // Shift pairs, from ShiftFrameChecks.Layouts (real 2560 x 1369 geometry, invented rolls).
    static void ShiftCard(Scene s,ShiftFrameChecks.Card c){
        s.Design();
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
            s.G.FillRectangle(body,c.Left,c.Top,c.Width,bottom-c.Top);
            s.G.FillRectangle(header,c.Left,c.Top,c.Width,72);
            s.G.DrawRectangle(edge,c.Left,c.Top,c.Width,bottom-c.Top);
            s.G.DrawLine(edge,c.Left,c.Top+72,c.Left+c.Width,c.Top+72);
            y=c.Top+8;
            int split=c.Rows[2]=="QUIVER"||c.Rows[2]=="BOW"?4:5;
            for(int i=0;i<c.Rows.Length;i++){
                y+=gaps[Math.Min(i,gaps.Length-1)];
                s.G.DrawString(c.Rows[i],f,i<2?gold:i<split?Brushes.LightGray:blue,x,y,fmt);
            }
        }
    }
    static void Backpack(Scene s,Point design){
        s.Design();
        using(var green=new SolidBrush(Color.FromArgb(18,70,24)))s.G.FillRectangle(green,design.X-20,design.Y-20,40,40);
    }
    // A bow card about 970 px wide at 2560 (measured on clip 2), wider than Detect's usual card.
    static readonly string[] WideBow={"STORM SPAN","TRIBAL BOW","BOW","PHYSICAL DAMAGE: 41-77","CRITICAL HIT CHANCE: 5.00%",
        "ATTACKS PER SECOND: 1.20","REQUIRES: LEVEL 52, 98 DEX","ADDS 14 TO 26 LIGHTNING DAMAGE AND 3 TO 51 COLD DAMAGE",
        "+3 TO LEVEL OF ALL PROJECTILE AND BOW SKILLS","88% INCREASED PHYSICAL DAMAGE","+24% TO CRITICAL DAMAGE BONUS"};
    static readonly string[] WornBow={"DIRE BANE","GREATBOW","BOW","PHYSICAL DAMAGE: 38-71","CRITICAL HIT CHANCE: 5.00%",
        "ATTACKS PER SECOND: 1.15","REQUIRES: LEVEL 44, 80 DEX","ADDS 9 TO 17 COLD DAMAGE AND 2 TO 31 LIGHTNING DAMAGE",
        "+2 TO LEVEL OF ALL PROJECTILE AND BOW SKILLS","61% INCREASED PHYSICAL DAMAGE","+18% TO CRITICAL DAMAGE BONUS"};

    class CaseFile {
        public string Name,Note,Size="1080";public readonly List<string> Lines=new List<string>();
        public CaseFile I(string frame,Point p){Lines.Add("step I     "+frame+" "+p.X+" "+p.Y);return this;}
        public CaseFile Step(string gesture,string frame,Point p){Lines.Add("step "+gesture.PadRight(5)+" "+frame+" "+p.X+" "+p.Y);return this;}
        public CaseFile Expect(string field,string value){Lines.Add("expect "+field+" "+value);return this;}
        // A save of the same item under the pointer would make Alt a re-read of it, so the
        // hovered slot is left unsaved: a partial re-read must not overwrite a full save.
        public CaseFile Seed(string except){
            Lines.Add("seed "+(except==null?"all":string.Join(",",Names.Where(n=>n!=except))));return this;}
        public CaseFile CleanI(string except=null){return I("panel.png",PanelPointer).Expect("checked","10").Expect("pending","none").Seed(except);}
    }
    // I is pressed with the pointer in the backpack, below every worn slot.
    static readonly Point PanelPointer=P(2300,1000);

    // Writes the frames and cases; returns the number of cases.
    public static int Write(string folder){
        Directory.CreateDirectory(folder);
        var cases=new List<CaseFile>();
        using(var s=new Scene(false)){Pointer(s,PanelPointer);Save(s,folder,"panel.png");}
        cases.Add(new CaseFile{Name="i-open-panel",Note="I with the panel open, pointer in the backpack: all ten slots seen."}
            .I("panel.png",PanelPointer).Expect("checked","10").Expect("pending","none"));

        // Alt on each worn slot, pointer on the icon centre.
        for(int i=0;i<Names.Length;i++){
            var p=Centre(i);
            using(var s=new Scene(false)){WornCard(s,i);KeyHint(s,p,i);Pointer(s,p);Save(s,folder,"alt-"+Names[i]+".png");}
            cases.Add(new CaseFile{Name="alt-"+Names[i]+"-centre",Note="Alt on the worn "+Names[i]+", pointer on the icon, key hint beside it."}
                .CleanI(Names[i]).Step("Alt","alt-"+Names[i]+".png",p).Expect("read","yes").Expect("saved",Names[i]).Expect("pending","none"));
        }
        // Rims of the small squares: the game keeps the tooltip anywhere inside its hover square.
        foreach(var name in new[]{"amulet","ring1","ring2"}){
            int i=Slot(name);var sq=Square(i);
            var corners=new[]{new KeyValuePair<string,Point>("top-left",new Point(sq.Left+2,sq.Top+2)),
                new KeyValuePair<string,Point>("bottom-right",new Point(sq.Right-3,sq.Bottom-3))};
            foreach(var c in corners){
                string frame="alt-"+name+"-"+c.Key+".png";
                using(var s=new Scene(false)){WornCard(s,i);KeyHint(s,c.Value,i);Pointer(s,c.Value);Save(s,folder,frame);}
                cases.Add(new CaseFile{Name="alt-"+name+"-rim-"+c.Key,Note="Alt with the pointer 2 px inside the "+c.Key+" corner of the game's "+name+" hover square."}
                    .CleanI(name).Step("Alt",frame,c.Value).Expect("read","yes").Expect("saved",name+" any").Expect("pending","none"));
            }
        }
        // The key hint over a neighbour: body armour's hint lies over the amulet and Ring 2 column.
        {
            int body=Slot("body");var p=Centre(body);
            using(var s=new Scene(false)){WornCard(s,body);KeyHint(s,p,body);Pointer(s,p);Save(s,folder,"body-hint.png");}
            cases.Add(new CaseFile{Name="alt-body-hint-over-neighbour",Note="Alt on body armour: the game's key hint lies over Ring 2 / amulet (PR 74 case)."}
                .CleanI("body").Step("Alt","body-hint.png",p).Expect("saved","body").Expect("pending","none"));
            cases.Add(new CaseFile{Name="i-body-hint-over-neighbour",Note="I with the pointer resting on body armour, card and key hint showing (audit 1: I does not skip the hint; WRONG on the 2560 clip, passes on this drawn hint)."}
                .CleanI().I("body-hint.png",p).Expect("pending","none"));
        }
        // A spare in the backpack: its card covers worn slots, nothing may be saved.
        {
            var design=new Point(2292,844);var p=P(design.X,design.Y);
            using(var s=new Scene(false)){Backpack(s,design);Card(s,2292,500,545,Rows(Slot("boots"),true));KeyHint(s,p,-1);Pointer(s,p);Save(s,folder,"alt-spare-boots.png");}
            cases.Add(new CaseFile{Name="alt-spare-boots-backpack",Note="Alt on spare boots in the backpack; the card lies over the worn boots, belt and rings."}
                .CleanI().Step("Alt","alt-spare-boots.png",p).Expect("saved","none").Expect("pending","none"));
        }
        // Shift pairs: no Equipped caption, worn card on the left.
        foreach(var l in ShiftFrameChecks.Layouts()){
            string tag=l.Name=="body armour"?"body":l.Name;
            var p=P(l.Pointer.X,l.Pointer.Y);
            using(var s=new Scene(true)){Backpack(s,l.Pointer);ShiftCard(s,l.Worn);ShiftCard(s,l.Spare);Pointer(s,p);Save(s,folder,"shift-"+tag+"-pair.png");}
            cases.Add(new CaseFile{Name="shift-"+tag+"-pair",Note="Shift on a spare "+l.Name+", the game's worn card on the left, no caption. No Alt save, so no side is known."}
                .CleanI().Step("Shift","shift-"+tag+"-pair.png",p).Expect("read","yes").Expect("panel","shown").Expect("worn","unknown").Expect("pending","none"));
            if(tag!="quiver")continue;
            using(var s=new Scene(true)){Backpack(s,l.Pointer);ShiftCard(s,l.Spare);Pointer(s,p);Save(s,folder,"shift-quiver-one.png");}
            cases.Add(new CaseFile{Name="shift-quiver-one-card",Note="Shift before the game drew the worn card: one card only."}
                .CleanI().Step("Shift","shift-quiver-one.png",p).Expect("panel","none").Expect("hint","one-card").Expect("pending","none"));
        }
        // Wide bow card (about 970 px at 2560) over the amulet and boots column.
        {
            var design=new Point(1834,862);var p=P(design.X,design.Y);
            // The game widens the card to its longest row: about 970 px at 2560, as on clip 2.
            const int width=970;
            var spare=new ShiftFrameChecks.Card{Left=design.X-width/2,Top=292,Width=width,Rows=WideBow};
            var worn=new ShiftFrameChecks.Card{Left=design.X-width/2-width-20,Top=292,Width=width,Rows=WornBow};
            using(var s=new Scene(true)){Backpack(s,design);ShiftCard(s,spare);KeyHint(s,p,-1);Pointer(s,p);Save(s,folder,"wide-bow.png");}
            cases.Add(new CaseFile{Name="alt-wide-bow-backpack",Note="Alt on a spare bow with a wide card over the amulet, Ring 2 and boots. Expected WRONG until the card width fix lands."}
                .CleanI().Step("Alt","wide-bow.png",p).Expect("read","yes").Expect("saved","none").Expect("pending","none"));
            using(var s=new Scene(true)){Backpack(s,design);ShiftCard(s,worn);ShiftCard(s,spare);Pointer(s,p);Save(s,folder,"wide-bow-pair.png");}
            cases.Add(new CaseFile{Name="shift-wide-bow-pair",Note="Shift on the spare bow: two wide cards. Expected WRONG on pending until the card width fix lands."}
                .CleanI().Step("Shift","wide-bow-pair.png",p).Expect("read","yes").Expect("panel","shown").Expect("pending","none"));
        }
        foreach(var size in new[]{new{Tag="1080",W=1920,H=1080},new{Tag="2560",W=2560,H=1369}}){
            Size(size.W,size.H);
            cases.AddRange(Stash(folder,size.Tag).ToList());
        }
        Size(1920,1080);
        foreach(var c in cases){
            string size=c.Size=="2560"?"2560x1369":"1920x1080";
            var text=new List<string>{"# Generated by Check.exe replay-cards: drawn "+size.Replace("x"," x ")+" frame, invented rolls, no play.","# "+c.Note,
                "source generated "+size+" (ReplayCards.cs)"};
            text.AddRange(c.Lines);
            File.WriteAllLines(Path.Combine(folder,c.Size+"-"+c.Name+".case"),text);
        }
        return cases.Count;
    }
    // Stash Shift compares against a saved worn item, one per slot type, at both
    // sizes: Alt saves the worn item, then Shift over the stash shows the spare at
    // the pointer and the worn card to its right (owner, 15 Dec 2026). The Alt
    // save names the worn side; rings stay unknown by design (two worn rings).
    // The quiver is a Broadhead Quiver whose implicit and a physical prefix leave
    // the physical total unclear, so Alt saves it partial (the owner's case).
    static string[] StashWorn(int i){
        if(i==0)return new[]{"BRAMBLE TIP","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 58","","ADDS 1 TO 3 PHYSICAL DAMAGE TO ATTACKS",
            "ADDS 2 (2-3) TO 5 (4-6) PHYSICAL DAMAGE TO ATTACKS","+38% TO FIRE RESISTANCE","+24 TO DEXTERITY"};
        var rows=Rows(i,false);
        // Model keeps only a two-word rare name above the base.
        if(!rows[0].Contains(" "))rows[0]=rows[0].Substring(0,5)+" "+rows[0].Substring(5);
        return rows;
    }
    static string[] Plain(string[] rows){
        return rows.Select(r=>System.Text.RegularExpressions.Regex.Replace(r,@" \(\d+-\d+\)","")).ToArray();
    }
    static string[] StashSpare(int i){
        var rows=i==0?new[]{"STORM VEIL","BROADHEAD QUIVER","QUIVER","REQUIRES: LEVEL 58","","ADDS 1 TO 3 PHYSICAL DAMAGE TO ATTACKS",
            "+102 TO MAXIMUM LIFE","+38% TO FIRE RESISTANCE","+24 TO DEXTERITY"}:Rows(i,true);
        rows[0]="STORM VEIL";
        return rows;
    }
    static IEnumerable<CaseFile> Stash(string folder,string tag){
        // Pointer over the stash, left of 0.62 h; the cards stay clear of the equipment panel.
        var design=new Point(520,760);var p=P(design.X,design.Y);
        string panel=tag+"-stash-panel.png";var under=P(2300,1000);
        using(var s=new Scene(false)){Pointer(s,under);Save(s,folder,panel);}
        foreach(var name in new[]{"quiver","helmet","body","gloves","boots","belt","amulet","ring1","bow"}){
            int i=Slot(name);var worn=StashWorn(i);
            var icon=Centre(i);
            string alt=tag+"-stash-alt-"+name+".png",shift=tag+"-stash-"+name+".png";
            using(var s=new Scene(false)){
                int width=i==9?690:i==0?660:545;
                Card(s,Icons[i].Left-width/2-18,145,width,worn);KeyHint(s,icon,i);Pointer(s,icon);Save(s,folder,alt);
            }
            using(var s=new Scene(false)){
                var spare=new ShiftFrameChecks.Card{Left=520,Top=300,Width=600,Rows=StashSpare(i)};
                var shown=new ShiftFrameChecks.Card{Left=1140,Top=300,Width=600,Rows=Plain(worn)};
                ShiftCard(s,spare);ShiftCard(s,shown);Pointer(s,p);Save(s,folder,shift);
            }
            bool ring=name=="ring1";
            yield return new CaseFile{Size=tag,Name="stash-"+name+"-worn-right",
                Note="Alt saves the worn "+name+", then Shift over the stash: spare at the pointer, worn card on the right."+
                    (ring?" Rings stay unknown: two worn rings.":i==0?" Broadhead implicit + physical prefix: Alt saves partial.":"")}
                .I(panel,under).Expect("checked","10").Expect("pending","none").Seed(name).Step("Alt",alt,icon).Expect("saved",name+(i==0?" partial":""))
                .Step("Shift",shift,p).Expect("read","yes").Expect("panel","shown").Expect("worn",ring?"unknown":"right").Expect("pending","none");
        }
        // No Alt save, pointer at the window's edge columns: the Shift crop is
        // narrower than the window there, and the usual side still applies.
        int gloves=Slot("gloves");
        var edges=new[]{
            new{Name="bag-col10",At=new Point(2520,930),Spare=1890,Worn=1270,Side="left"},
            // At 1080 the drawing is right-anchored: design x 140 is about 10 px from the left edge.
            new{Name="stash-col1",At=new Point(140,760),Spare=160,Worn=780,Side="right"}};
        foreach(var e in edges){
            var at=P(e.At.X,e.At.Y);string frame=tag+"-edge-"+e.Name+".png";
            using(var s=new Scene(false)){
                ShiftCard(s,new ShiftFrameChecks.Card{Left=e.Spare,Top=580,Width=600,Rows=StashSpare(gloves)});
                ShiftCard(s,new ShiftFrameChecks.Card{Left=e.Worn,Top=580,Width=600,Rows=Plain(StashWorn(gloves))});
                Pointer(s,at);Save(s,folder,frame);
            }
            yield return new CaseFile{Size=tag,Name="edge-"+e.Name+"-usual-side",
                Note="Shift on spare gloves at the "+(e.Side=="left"?"backpack's right":"stash's left")+" edge, no Alt save: the usual side is "+e.Side+"."}
                .I(panel,under).Expect("checked","10").Expect("pending","none").Seed("gloves")
                .Step("Shift",frame,at).Expect("read","yes").Expect("panel","shown").Expect("worn",e.Side).Expect("pending","none");
        }
    }
}
