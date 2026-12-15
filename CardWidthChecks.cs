using System;
using System.Drawing;
using System.Linq;

// Cards sized to a long line (a bow) are wider than Detect's fixed 0.506 h
// box. Drawn checks for the measured width, the covered slots under it, the
// usual worn side on Shift and the held-Shift hint over the stash. No OCR.
static class CardWidthChecks {
    // Equipment icons as in InventoryChecks' hint fixture, on a lighter
    // panel than the card so the card's dark edge can be measured.
    static Bitmap Panel(){
        var scene=new Bitmap(2560,1369);
        using(var g=Graphics.FromImage(scene)){
            g.Clear(Color.FromArgb(92,84,70));
            foreach(var r in new[]{new Rectangle(2080,150,112,112),new Rectangle(2245,284,48,48),
                new Rectangle(2080,520,114,44),new Rectangle(2246,452,112,112)}){
                g.FillRectangle(Brushes.Black,r);
                g.FillEllipse(Brushes.Goldenrod,r.X+r.Width/6,r.Y+r.Height/6,r.Width*2/3,r.Height*2/3);
                g.FillRectangle(Brushes.SaddleBrown,r.X+r.Width/3,r.Y,r.Width/6,r.Height);
            }
        }
        return scene;
    }
    // A translucent card: the icons under it show through dimmed, as in the game.
    static void Card(Bitmap scene,Rectangle body){
        using(var g=Graphics.FromImage(scene))
        using(var shade=new SolidBrush(Color.FromArgb(225,4,4,4)))
        using(var ink=new SolidBrush(Color.FromArgb(136,136,255))){
            g.FillRectangle(shade,body);
            for(int y=body.Top+60;y<body.Bottom-30;y+=34)
                g.FillRectangle(ink,body.Left+body.Width/2-180,y,360,14);
        }
    }
    public static void Run(Model model,Action<bool,string> expect){
        // Every backpack column gives worn left and every stash column worn right,
        // at both sizes, in window coordinates (Lens converts from the Shift crop).
        foreach(var window in new[]{new Size(2560,1369),new Size(1920,1080)}){
            int hh=window.Height;
            for(int col=0;col<12;col++){
                int x=(int)(window.Width-hh*.6+hh*.59*(col+.5)/12);
                expect(Comparison.UsualSide(window,new Point(x,(int)(hh*.7)))==-1,window.Width+" backpack column "+(col+1)+" is worn left");
            }
            for(int col=0;col<12;col++){
                int x=(int)(hh*.6*(col+.5)/12);
                expect(Comparison.UsualSide(window,new Point(x,(int)(hh*.55)))==1,window.Width+" stash column "+(col+1)+" is worn right");
            }
        }
        int h=1369;
        var wide=Rectangle.FromLTRB(1330,200,2392,640);
        // Detect's fixed box for this card: center +- 0.253 h, narrower than the card.
        int center=(wide.Left+wide.Right)/2,half=(int)(h*.253);
        var fixedBox=Rectangle.FromLTRB(center-half,wide.Top,center+half,wide.Bottom);
        expect(wide.Width>h*.506 && fixedBox.Width<wide.Width,"the drawn card is wider than Detect's box");
        using(var scene=Panel()){
            Card(scene,wide);
            var body=Detect.Body(scene,fixedBox);
            expect(Math.Abs(body.Left-wide.Left)<=8 && Math.Abs(body.Right-wide.Right)<=8 && body.Top==fixedBox.Top,
                "measured card edges "+body.Left+".."+body.Right+" match the drawn "+wide.Left+".."+wide.Right);
            var other=Rectangle.FromLTRB(fixedBox.Right+20,wide.Top,fixedBox.Right+500,wide.Bottom);
            expect(Detect.Body(scene,fixedBox,other).Right<=other.Left,"never measured into the other card");
        }
        using(var dark=new Bitmap(2560,h)){
            using(var g=Graphics.FromImage(dark))g.Clear(Color.FromArgb(10,10,10));
            expect(Detect.Body(dark,fixedBox)==fixedBox,"dark on both sides keeps Detect's box");
            expect(Detect.Body(dark,Rectangle.Empty).IsEmpty,"no card, no body");
        }
        // A pair of wide cards at 1080: Detect's fixed boxes leave a gap past
        // Comparison.Read's 0.16 h limit; the measured bodies don't.
        using(var pair=new Bitmap(1920,1080)){
            int h2=pair.Height,w2=(int)(h2*.71);
            using(var g=Graphics.FromImage(pair)){
                g.Clear(Color.FromArgb(92,84,70));
                g.FillRectangle(Brushes.Black,183,230,w2,300);
                g.FillRectangle(Brushes.Black,183+w2+16,230,w2,900-230);
            }
            Func<int,Rectangle> box=c=>Rectangle.FromLTRB(c-(int)(h2*.253),230,c+(int)(h2*.253),530);
            var a=box(183+w2/2);
            var b=box(183+w2+16+w2/2);
            expect(b.Left-a.Right>h2*.16,"fixed boxes: gap "+(b.Left-a.Right)+" over the pair limit");
            var ba=Detect.Body(pair,a,b);
            var bb=Detect.Body(pair,b,a);
            expect(bb.Left-ba.Right<=h2*.16 && bb.Left>=ba.Right && Math.Abs(ba.Left-183)<=8,
                "measured bodies "+ba.Left+".."+ba.Right+" and "+bb.Left+".."+bb.Right+" pass the pair limit");
        }
        // An empty dark backpack grid beside a card gives no edge: keep Detect's.
        using(var grid=new Bitmap(2560,h)){
            using(var g=Graphics.FromImage(grid)){
                g.Clear(Color.FromArgb(92,84,70));
                g.FillRectangle(new SolidBrush(Color.FromArgb(6,8,20)),fixedBox.Left-60,0,2560-(fixedBox.Left-60),h);
                g.FillRectangle(Brushes.Black,fixedBox.Left-40,fixedBox.Top,fixedBox.Width+40,fixedBox.Height);
            }
            var measured=Detect.Body(grid,fixedBox);
            expect(measured.Right==fixedBox.Right,"dark grid to the frame edge keeps the right edge ("+measured.Right+")");
        }
        // Covered slots: the amulet and boots lie under the card's real right
        // edge but outside Detect's box. They must not read as changed.
        expect(fixedBox.Right<2245-h/40,"the amulet is outside Detect's box with its padding");
        using(var clean=Panel())
        using(var covered=Panel()){
            Card(covered,wide);
            var inv=new Inventory();
            string unused;
            var away=new Point(1300,1000);
            int seen=inv.Observe(clean,away,Rectangle.Empty,false,out unused);
            expect(seen==10 && inv.Pending.Count==0,"clean panel baseline");
            inv.Observe(covered,new Point(1900,1000),fixedBox,false,out unused);
            expect(inv.Pending.Count==0,"["+string.Join(",",inv.Pending)+"] a wide card flags no slot under its real edge");
            expect(!inv.Pending.Contains("amulets") && !inv.Pending.Contains("boots"),"amulet and boots stay unflagged");
            inv.Observe(clean,away,Rectangle.Empty,false,out unused);
            expect(inv.Pending.Count==0,"the next I finds nothing to recheck after the wide card");
        }
        // Usual worn side: left in the backpack, right in the stash or a shop.
        var size=new Size(2560,h);
        expect(Comparison.UsualSide(size,new Point(2200,900))==-1,"backpack: worn card on the left");
        expect(Comparison.UsualSide(size,new Point(400,700))==1,"stash or shop: worn card on the right");
        expect(Comparison.UsualSide(size,new Point(1280,300))==0 && Comparison.UsualSide(size,new Point(400,80))==0,
            "elsewhere: no usual side");
        var build=Build.Defaults()[0];
        Func<string[],Item> read=lines=>model.Read(lines,build);
        var worn=read(new[]{"Dusk Stride","Bound Boots","Evasion Rating: 279","20% increased Movement Speed",
            "+63 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        var spare=read(new[]{"Fleet March","Bound Boots","Evasion Rating: 345","30% increased Movement Speed",
            "+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        var right=Comparison.Match(spare,worn,false,false,build,Rectangle.Empty,true,false,1);
        expect(right!=null && right.SideGuessed && right.Delta("Life")=="+42" && !right.TrackEquipped(build) &&
            build.Saved("boots")==null,"stash layout: the right card is worn, nothing saved");
        var none=Comparison.Match(worn,spare,false,false,build,Rectangle.Empty,true,false,0);
        expect(none!=null && !none.SideGuessed && none.Delta("Life")=="","no usual side, no guess");
        var third=read(new[]{"Gale Stride","Bound Boots","Evasion Rating: 300","25% increased Movement Speed",
            "+80 to maximum Life","+30% to Fire Resistance","+20 to Dexterity"});
        expect(build.Inspect("boots",third),"save other boots on Alt");
        var unmatched=Comparison.Match(worn,spare,false,false,build,Rectangle.Empty,true,false,-1);
        expect(unmatched!=null && !unmatched.SideGuessed && unmatched.Delta("Life")=="",
            "an Alt save that matches neither card blocks the guess");
        // Held Shift glide over the stash: pointer only, one stash cell or more.
        var from=new Point(400,700);
        int cell=(int)Math.Ceiling(47.5*h/973);
        expect(Inventory.StashGlide(size,new Point(from.X+cell,from.Y),from),"one stash cell away gives the hint");
        expect(!Inventory.StashGlide(size,new Point(from.X+cell/2,from.Y+cell/2),from),"within the same cell stays quiet");
        expect(!Inventory.StashGlide(size,new Point(1280,700),from) && !Inventory.StashGlide(size,new Point(400,100),from),
            "outside the stash panel stays quiet");
        expect(!Inventory.StashGlide(new Size(1000,700),new Point(100,400),new Point(300,400)),"tiny windows stay quiet");
    }
}
