using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

// The game opens a worn item's tooltip anywhere inside its slot square, which
// is larger than the icon art. Measured on the owner's Game Bar clips at a
// 2560 x 1372 client (15 Dec 2026) from the green hover fill; the belt square
// is read from its frame border. The game's area reaches past the fill over
// the slot's frame border, so FrostLens's squares grow until they meet their
// neighbours halfway. Only numbers are kept here, no frames.
static class SlotHoverChecks {
    static readonly Dictionary<string,Rectangle> Measured=new Dictionary<string,Rectangle>{
        {"bows",Rectangle.FromLTRB(1810,156,1942,424)},{"quivers",Rectangle.FromLTRB(2334,156,2466,424)},
        {"helmets",Rectangle.FromLTRB(2072,142,2204,272)},{"body armours",Rectangle.FromLTRB(2072,290,2204,490)},
        {"amulets",Rectangle.FromLTRB(2236,274,2302,340)},{"rings",Rectangle.FromLTRB(1974,358,2040,424)},
        {"rings2",Rectangle.FromLTRB(2236,358,2302,424)},{"gloves",Rectangle.FromLTRB(1908,440,2040,572)},
        {"boots",Rectangle.FromLTRB(2236,440,2368,572)},{"belts",Rectangle.FromLTRB(2072,506,2204,572)}
    };
    // Keep the right edge anchored and scale with height, like the panel.
    static Rectangle At(Size size,Rectangle r){
        double k=size.Height/1372.0;
        return Rectangle.FromLTRB(size.Width-(int)Math.Round((2560-r.Left)*k),(int)Math.Round(r.Top*k),
            size.Width-(int)Math.Round((2560-r.Right)*k),(int)Math.Round(r.Bottom*k));
    }
    // Pointer tips where the game still showed the amulet card (audit 1,
    // clip 1 0:13.0, clip 2 0:33.25 and 0:43.5).
    static readonly Point[] AmuletBorder={new Point(2309,336),new Point(2277,348),new Point(2244,348)};
    static IEnumerable<Point> Inside(Rectangle r,int d){
        int cx=r.Left+r.Width/2,cy=r.Top+r.Height/2;
        return new[]{new Point(r.Left+d,r.Top+d),new Point(r.Right-1-d,r.Top+d),new Point(r.Left+d,r.Bottom-1-d),
            new Point(r.Right-1-d,r.Bottom-1-d),new Point(cx,r.Top+d),new Point(cx,r.Bottom-1-d),
            new Point(r.Left+d,cy),new Point(r.Right-1-d,cy)};
    }
    // Icon positions at 2560 x 1369, as in AltSlotChecks.
    static readonly Rectangle[] Icons={
        new Rectangle(2338,163,124,256),new Rectangle(2074,145,127,125),new Rectangle(2241,447,122,122),
        new Rectangle(2241,280,56,56),new Rectangle(2074,295,127,194),new Rectangle(1811,163,125,256),
        new Rectangle(1909,447,124,122),new Rectangle(1976,363,56,56),new Rectangle(2075,516,124,52),new Rectangle(2241,363,56,56)
    };
    static Bitmap Panel(Rectangle card){
        var scene=new Bitmap(2560,1369);
        using(var g=Graphics.FromImage(scene))
        using(var h=new Font("Georgia",24,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.Clear(Color.FromArgb(28,26,24));
            g.FillRectangle(Brushes.Wheat,1980,67,315,44);
            g.DrawString("INVENTORY",h,Brushes.Black,2138,89,fmt);
            g.FillEllipse(Brushes.DarkRed,2498,70,34,34);
            // Distinct shapes: matching neighbours must be independent evidence.
            for(int i=0;i<Icons.Length;i++){
                var slot=Icons[i];
                g.FillRectangle(Brushes.Black,slot);
                g.FillRectangle(Brushes.Silver,slot.X,slot.Y,slot.Width*(2+i%3)/6,slot.Height*(3+i/3)/6);
            }
            // An advanced amulet card opens at the top of the window, clipped
            // at its right edge, over the helmet, heading and close button.
            if(!card.IsEmpty)g.FillRectangle(Brushes.Black,card);
        }
        return scene;
    }
    // Needs English OCR for the inventory heading, so it runs with the focused checks.
    public static void Covered(Action<bool,string> expect){
        var card=Rectangle.FromLTRB(1923,0,2560,284);
        var inventory=new Inventory();
        using(var open=Panel(Rectangle.Empty))
            expect(inventory.ScanPanel(open).Result==10,"I sees ten slots before the amulet hold");
        using(var top=Panel(card)){
            foreach(var p in new[]{new Point(2269,308),new Point(2300,320),new Point(2238,336)})
                expect(inventory.Snapshot().Read(top,p,card,false).Result=="amulets","amulet card at the top, pointer at "+p);
            var amulet=Inventory.AltArea(top.Size,new Point(2269,308));
            expect(inventory.Snapshot().Read(top,new Point(amulet.Right,320),card,false).Result==null,
                "beside the amulet square is no slot");
        }
        Pointer(expect);
    }
    // The game's magenta pointer crystal, tip at p, about 30 x 55 px at 1369.
    static void Crystal(Graphics g,Point p){
        using(var magenta=new SolidBrush(Color.FromArgb(220,40,200)))
            g.FillPolygon(magenta,new[]{p,new Point(p.X+34,p.Y+22),new Point(p.X+26,p.Y+56),new Point(p.X+6,p.Y+40)});
    }
    // The game's short plain box before a card: a dark box with white text
    // centred above the pointer (owner's clips, audit 1 finding 4).
    static void PlainBox(Graphics g,Point p){
        using(var shade=new SolidBrush(Color.FromArgb(230,12,12,12)))
        using(var text=new Font("Georgia",22,GraphicsUnit.Pixel)){
            g.FillRectangle(shade,p.X-210,p.Y-155,420,130);
            g.DrawString("Ruby Ring",text,Brushes.White,p.X-185,p.Y-140);
            g.DrawString("1. Adds 5 to 9 Physical Damage to Attacks",text,Brushes.White,p.X-185,p.Y-108);
            g.DrawString("2. Adds 1 to 28 Lightning damage",text,Brushes.White,p.X-185,p.Y-76);
        }
    }
    // The key hint box ("Alt Inspect") just right of the hovered item.
    static void KeyHint(Graphics g,Rectangle item,Point p){
        g.FillRectangle(Brushes.Gainsboro,item.Right+12,p.Y-20,190,70);
    }
    // Audit 1 findings 1, 2, 4 and 5 (15 Dec 2026), drawn. Every neighbour is
    // seen by a clean I first, so a false recheck would show as Pending.
    static void Pointer(Action<bool,string> expect){
        var ring2=new Point(2262,384);
        Func<Action<Graphics>,Bitmap> draw=extra=>{
            var frame=Panel(Rectangle.Empty);
            using(var g=Graphics.FromImage(frame))extra(g);
            return frame;
        };
        var clean=new Inventory();
        using(var open=Panel(Rectangle.Empty))
            expect(clean.ScanPanel(open).Result==10,"clean I before the pointer checks");
        // Alt arrives during the plain box: no card, no observation.
        using(var box=draw(g=>{PlainBox(g,ring2);Crystal(g,ring2);})){
            var alt=clean.Snapshot();
            expect(alt.Read(box,ring2,Rectangle.Empty,false).Result==null && alt.Pending.Count==0,
                "Alt with no card flags nothing under the plain box");
            var i=clean.Snapshot();
            int seen=i.ScanPanel(box,ring2).Result;
            expect(i.Pending.Count==0 && seen<10,"I with the plain box over amulet and helmet flags nothing, "+seen+" checked");
        }
        // I with the pointer resting on body armour and its key hint over Ring 2 and the amulet.
        var body=new Point(2140,400);
        using(var hint=draw(g=>{KeyHint(g,Icons[4],body);Crystal(g,body);})){
            var i=clean.Snapshot();
            int seen=i.ScanPanel(hint,body).Result;
            expect(i.Pending.Count==0 && seen<10,"I skips the key hint and the hovered body armour, "+seen+" checked");
            expect(clean.Snapshot().ScanPanel(hint).Result==10,"I without a pointer still checks all ten");
        }
        // Alt on Ring 2 with the crystal over its icon and the card shifted
        // left of the window edge (the inset ring card, clip 1 0:16.0). The
        // card ends above the ring, but its detected bottom runs to 427.
        var card=new Rectangle(1833,40,694,387);
        var drawn=new Rectangle(1833,40,694,313);
        using(var inset=draw(g=>{g.FillRectangle(Brushes.Black,drawn);Crystal(g,ring2);}))
            expect(clean.Snapshot().Read(inset,ring2,card,false).Result=="rings2","Ring 2 with the pointer on its icon");
        // A different ring under the pointer is not proof of the slot.
        using(var swapped=draw(g=>{g.FillRectangle(Brushes.Black,drawn);g.FillRectangle(Brushes.Black,Icons[9]);
            g.FillRectangle(Brushes.Silver,Icons[9].X,Icons[9].Y+30,Icons[9].Width,Icons[9].Height-30);Crystal(g,ring2);}))
            expect(clean.Snapshot().Read(swapped,ring2,card,false).Result==null,"a changed Ring 2 icon under the pointer");
    }
    // A tall body armour card opened up and left, flush with the top of the
    // window (owner's clip, 15 Dec 2026). Two wider frame rows sit above its
    // title rule, and the fixed-width OCR crop reaches over the slot.
    static void TopCard(Action<bool,string> expect){
        var card=new Rectangle(1398,0,694,431);
        var body=new Rectangle(2073,296,126,194);
        foreach(int reach in new[]{0,39})
        using(var frame=new Bitmap(2560,1372))
        using(var g=Graphics.FromImage(frame))
        using(var gold=new Pen(Color.FromArgb(200,160,60))){
            g.Clear(Color.Black);
            Action<int,int,int> rule=(y,l,r)=>g.DrawLine(gold,l,y,r+reach,y);
            rule(0,1423,2052);rule(1,1420,2052);
            for(int y=3;y<=5;y++)rule(y,1458,2031);
            rule(68,1460,2029);
            expect(WornBounds.Beside(frame,card,body)==(reach==0),reach==0?
                "body armour beside a card at the top of the window":"title rules within a few pixels of the slot stay blocked");
        }
    }
    public static void Run(Action<bool,string> expect){
        TopCard(expect);
        foreach(var size in new[]{new Size(2560,1372),new Size(2560,1369),new Size(1920,1080)}){
            string at=" at "+size.Width+"x"+size.Height;
            var squares=Measured.ToDictionary(m=>m.Key,m=>{
                var fill=At(size,m.Value);
                return Inventory.AltArea(size,new Point(fill.Left+fill.Width/2,fill.Top+fill.Height/2));
            });
            int border=(int)Math.Round(6*size.Height/1372.0);
            foreach(var pair in Measured){
                var fill=At(size,pair.Value);
                var hold=squares[pair.Key];
                foreach(var p in Inside(fill,2)){
                    expect(Inventory.AtSlot(size,p)==pair.Key,"pointer on the rim of "+pair.Key+" "+p+at);
                    expect(hold.Contains(p),"hold area covers the rim of "+pair.Key+" "+p+at);
                }
                // The slot's frame border, about 6 px wide at 1372, opens the
                // same card. Bow and quiver tops stop at the weapon set tabs.
                bool tabs=pair.Key=="bows" || pair.Key=="quivers";
                var frame=Rectangle.FromLTRB(fill.Left-border,fill.Top-(tabs?0:border),fill.Right+border,fill.Bottom+border);
                foreach(var p in Inside(frame,0))
                    expect(Inventory.AtSlot(size,p)==pair.Key,"pointer on the frame of "+pair.Key+" "+p+at);
                // Past the grown square, FrostLens claims a neighbour or nothing.
                foreach(var p in Inside(Rectangle.Inflate(hold,2,2),0))
                    expect(Inventory.AtSlot(size,p)!=pair.Key,"outside "+pair.Key+" "+p+at);
                foreach(var other in squares)
                    if(other.Key!=pair.Key)expect(!hold.IntersectsWith(other.Value),pair.Key+" and "+other.Key+" squares do not overlap"+at);
            }
            if(size.Height==1372)
                foreach(var p in AmuletBorder)expect(Inventory.AtSlot(size,p)=="amulets","game kept the amulet card at "+p+at);
        }
    }
}
