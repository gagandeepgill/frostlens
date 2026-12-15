using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

// The game opens a worn item's tooltip anywhere inside its slot square, which
// is larger than the icon art. Measured on the owner's Game Bar clips at a
// 2560 x 1372 client (15 Dec 2026) from the green hover fill; the belt square
// is read from its frame border. Only numbers are kept here, no frames.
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
            expect(inventory.Snapshot().Read(top,new Point(2306,320),card,false).Result==null,
                "beside the amulet square is no slot");
        }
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
            foreach(var pair in Measured){
                var square=At(size,pair.Value);
                var hold=Inventory.AltArea(size,new Point(square.Left+square.Width/2,square.Top+square.Height/2));
                foreach(var p in Inside(square,2)){
                    expect(Inventory.AtSlot(size,p)==pair.Key,"pointer on the rim of "+pair.Key+" "+p+at);
                    expect(hold.Contains(p),"hold area covers the rim of "+pair.Key+" "+p+at);
                }
                // Just outside the square, the game shows no tooltip for this
                // slot, so FrostLens must not claim it either.
                foreach(var p in Inside(Rectangle.Inflate(square,4,4),0)){
                    var slot=Inventory.AtSlot(size,p);
                    expect(slot!=pair.Key,"outside "+pair.Key+" "+p+at);
                    expect(slot==null || Measured.Any(m=>m.Key==slot && At(size,m.Value).Contains(p)),
                        "a gap beside "+pair.Key+" belongs to no slot "+p+at);
                }
            }
        }
    }
}
