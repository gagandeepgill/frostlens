using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static void AdvancedChecks(Model model){
        var build=Build.Defaults()[0];
        using(var frame=Sample(true)){
            var gameHeight=frame.Height;
            var card=Detect.Find(frame,new Point(1210,864),gameHeight);
            var seen=WornReader.Read(frame,card,model,build).Result;
            var life=seen.Stats.Single(s=>s.Text.ToLowerInvariant().Contains("maximum life"));
            var read=Reference.Read(seen);
            Expect(read!=null && read.Get("Life")=="16","Windows OCR keeps the actual life roll in "+life.Text);
            using(var original=frame.Clone(card,PixelFormat.Format32bppArgb))
            using(var layer=Marks.Render(seen,original,gameHeight,build,false)){
                var band=Marks.Band(life,seen,card.Size,gameHeight);
                Expect(!band.IsEmpty && band.IntersectsWith(life.Box) &&
                    Enumerable.Range(band.Left,band.Width).Any(x=>layer.GetPixel(x,band.Top+band.Height/2).A>0),
                    "advanced modifier text receives a visible tint on its own line");
            }
        }
        using(var crowded=Sample(true)){
            // A bright panel above the rare banner must not push the item
            // beyond the parser's eight-line title window.
            using(var g=Graphics.FromImage(crowded))
            using(var font=new Font("Georgia",19,GraphicsUnit.Pixel)){
                g.FillRectangle(Brushes.Black,847,134,686,218);
                g.DrawLine(Pens.Gold,848,168,1532,168);
                g.DrawString("+99 TO MAXIMUM LIFE",font,Brushes.White,1080,768);
                for(int i=0;i<8;i++)g.DrawString("INVENTORY",font,Brushes.Wheat,1125,147+i*25);
            }
            var pointer=new Point(1210,864);
            var wide=Detect.Find(crowded,pointer,crowded.Height);
            var one=Detect.Single(crowded,pointer,crowded.Height);
            Expect(wide.Top<147 && one.Top>=340 && one.Top<=352 && one.Bottom>=750 && one.Bottom<768,
                "Alt isolates the nearest title without changing the comparison crop");
            var gear=WornReader.Read(crowded,one,model,build).Result;
            Expect(gear!=null && gear.Name=="Skull Wrap" && gear.Stats.Count==6 &&
                Reference.Read(gear).Get("Life")=="16","read one crowded Alt tooltip through the last modifier");
        }
        using(var scene=Boots(true,20,true,advanced:true)){
            var pointer=new Point(1550,636);
            var regular=Comparison.Read(scene,pointer,model,build).Result;
            var detail=Comparison.Read(scene,pointer,model,build,true,true).Result;
            Expect(regular.Checklist.Reasons.Count==0 && detail.Checklist.Reasons.Count==3 &&
                detail.Verdict.Title==regular.Verdict.Title && detail.Keys.SequenceEqual(regular.Keys),"same Shift decision and rolls");
            Expect(detail.Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value.Contains("Move speed") && r.Value.Contains("30%")) &&
                detail.Checklist.Rows.Any(r=>r.Key=="Lose" && r.Value.Contains("Elemental resist") && r.Value.Contains("38%")),"explain each gain and loss");
            Expect(detail.Delta("Life")=="+42","compare actual life on both advanced cards");
            var panel=detail.Place(scene,pointer);
            Expect(!panel.IsEmpty && !detail.BannerBox.IntersectsWith(detail.Cards) && !panel.Contains(pointer) &&
                !detail.LeftTagBox.IntersectsWith(detail.LeftCard) && !detail.RightTagBox.IntersectsWith(detail.RightCard),
                "detail clears both cards and cursor");
            using(var layer=detail.Render(panel.Size))Expect(layer.GetPixel(10,10).A>0,"detail panel paints");
        }
        var box=new Rectangle(126,170,300,20);
        var advanced=model.Read(new[]{
            new Fragment{Text="Frost March"},new Fragment{Text="Bound Boots"},
            new Fragment{Text="T2  30(26-30)% increased Movement Speed",Box=box},
            new Fragment{Text="+105 (100–109) to maximum Life T3",Box=new Rectangle(150,202,256,20)},
            new Fragment{Text="+26% (25-29)% to Fire Resistance",Box=new Rectangle(134,234,286,20)},
            new Fragment{Text="T10",Box=new Rectangle(10,266,34,19)}},build);
        var values=Reference.Read(advanced);
        Expect(values!=null && values.Get("Move speed")=="30%" && values.Get("Life")=="105" &&
            values.Get("Fire resist")=="26%","advanced rows use actual values, never tier or range endpoints");
        Expect(advanced.Stats.Count==3 && advanced.Stats[0].Box==box && advanced.TextBoxes.Length==4,
            "keep original OCR geometry and reserve tier label space");
        var both=model.Read(new[]{"Iron Ring","Adds 5(4-6) to 9(8-10) Cold Damage to Attacks"},build);
        Expect(Reference.Read(both).Get("Cold to attacks")=="5–9","advanced damage keeps both actual values");
        foreach(string invalid in new[]{"35(20-30)% increased Movement Speed","25(30-20)% increased Movement Speed",
            "(20-30)% increased Movement Speed","25(20-30)% increased Movement Speed while moving"}){
            var suspect=model.Read(new[]{"Bound Boots",invalid},build);
            Expect(Reference.Read(suspect)==null,"no guessing about "+invalid);
        }
    }
    static void CornerChecks(Model model,Build build){
        int lastWidth=0;
        foreach(int h in new[]{720,900,1080,1369,1440,2160}){
            int w=(int)(h*.253)*2;
            var area=new Rectangle(-w-50,120,w,h/2);
            var screen=new Rectangle(-2*h,0,2*h,h);
            var first=new Point(-1,-1);
            using(var card=new Bitmap(w,area.Height)){
                using(var g=Graphics.FromImage(card))g.DrawLine(Pens.Gold,0,h/10,w-1,h/10);
                var item=model.Read(Examples.Items[1],build);
                item.TitleTop=h/20;
                item.TitleBox=new Rectangle(w/3,item.TitleTop,w/3,h/60);
                item.BaseBox=new Rectangle(w/3,h/12,w/3,h/60);
                foreach(var stat in item.Stats)stat.Box=new Rectangle(5,h/4,w-10,h/60);
                var left=Corners.Find(card,item,h,first,false);
                var right=Corners.Find(card,item,h,first,true);
                if(h<952){
                    Expect(left.IsEmpty && right.IsEmpty,"compact screen avoids tiny corners "+h);
                    bool tip;
                    var key=Legend.Place(item,area,screen,Point.Empty,out tip);
                    Expect(!key.IsEmpty && screen.Contains(key) && key.Bottom<=area.Top+item.TitleTop,"compact legend "+h);
                    if(h==720)Expect(key.Height>=52,"small width wraps legend");
                    continue;
                }
                Expect(left.Width>lastWidth && left.Width==right.Width && !left.IntersectsWith(right),"independent scaling "+h);
                lastWidth=left.Width;
                Expect(left.Top>item.BaseBox.Bottom && left.Bottom<h/4,"between name and mods "+h);
                item.TextBoxes=new[]{new Rectangle(left.Right-4,left.Top,8,20)};
                if(h==1080){
                    item.TextBoxes=new[]{new Rectangle(left.Right-8,left.Top,8,20)};
                    Expect(Corners.Find(card,item,h,first,false).IsEmpty,"1080 fallback preserves padding at the minimum size");
                    item.TextBoxes=new[]{new Rectangle(left.Right-4,left.Top,8,20)};
                }
                var reduced=Corners.Find(card,item,h,first,false);
                Expect(!reduced.IsEmpty && reduced.Width<left.Width && reduced.Right<=left.Right-4,"shrink around a long property "+h);
                Expect(Corners.Find(card,item,h,first,true)==right,"right retains full width "+h);
                item.TextBoxes=new Rectangle[0];
                Expect(Corners.Find(card,item,h,left.Location,false).IsEmpty,"cursor at left "+h);
                Expect(Corners.Find(card,item,h,left.Location,true)==right,"right unaffected "+h);
                using(var g=Graphics.FromImage(card)){
                    g.FillRectangle(Brushes.White,10,h/8,6,7);
                    g.FillRectangle(Brushes.White,10+h/100,h/8,6,7);
                }
                Expect(Corners.Find(card,item,h,first,false).IsEmpty,"unrecognized icon "+h);
                Expect(Corners.Find(card,item,h,first,true)==right,"icon on opposite side "+h);
                item.TextBoxes=new[]{new Rectangle(0,h/8,w,8)};
                Expect(Corners.Find(card,item,h,first,true).IsEmpty,"long OCR row "+h);
                item.TextBoxes=new Rectangle[0];
                using(var g=Graphics.FromImage(card))g.FillRectangle(Brushes.Black,w-55,0,55,h/8);
                Expect(Corners.Find(card,item,h,first,true).IsEmpty,"missing banner edge "+h);
            }
        }
        using(var capture=new Bitmap(1000,860)){
            var game=new Rectangle(-1100,45,1000,860);
            var free=Legend.FreeSpace(capture,game);
            var card=new Rectangle(-950,145,690,540);
            var item=model.Read(Examples.Items[2],build);
            item.TitleTop=45;
            bool tip;
            var above=Legend.Place(item,card,game,Point.Empty,out tip,free);
            Expect(above.Bottom<card.Top+item.TitleTop && !above.IsEmpty && tip,"clear fallback on second monitor");
            using(var g=Graphics.FromImage(capture))g.FillRectangle(Brushes.White,400,above.Top-game.Top+10,120,10);
            var below=Legend.Place(item,card,game,Point.Empty,out tip,free);
            Expect(below.Top>=card.Bottom && !tip,"avoid upper text");
            using(var g=Graphics.FromImage(capture))g.FillRectangle(Brushes.Gold,390,card.Bottom-game.Top+10,200,10);
            Expect(Legend.Place(item,card,game,Point.Empty,out tip,free).IsEmpty && !tip,"no fallback over an extra modifier");
            Expect(!free(new Rectangle(game.Left-10,game.Top,100,100)),"uncaptured area is unavailable");
        }
        foreach(var lines in Examples.Items){
            var item=model.Read(lines,build);
            item.TitleTop=45;
            item.TitleBox=new Rectangle(250,45,190,24);
            item.BaseBox=new Rectangle(250,78,190,24);
            foreach(var stat in item.Stats)stat.Box=new Rectangle(85,190,500,20);
            using(var source=new Bitmap(692,500)){
                using(var g=Graphics.FromImage(source))g.DrawLine(Pens.Gold,0,113,691,113);
                Expect(Corners.Find(source,item,1369,Point.Empty,false).IsEmpty,"short header "+item.Slot);
                foreach(var stat in item.Stats)stat.Box=new Rectangle(85,320,500,20);
                var row=new Rectangle(0,153,692,22);
                item.TextBoxes=new[]{row};
                var area=new Rectangle(-800,240,692,500);
                Point at;
                using(var layer=Legend.Compose(item,source,area,new Rectangle(-1920,0,1920,1369),Point.Empty,build,true,out at)){
                    Expect(at.Y<area.Y,"outside on long line "+item.Slot);
                    Expect(Enumerable.Range(0,row.Width).All(x=>layer.GetPixel(x,row.Y+area.Y-at.Y).A==0),"clear across row "+item.Slot);
                }
            }
        }
    }
    static void BlockedLabels(Item item,Build build){
        // The title is flush with the top of the game. Busy scenery denies
        // both corners and both external bars, but a guide can dock safely.
        var game=new Rectangle(0,0,2560,1369);
        var card=new Rectangle(1109,0,692,673);
        var mouse=new Point(1890,295);
        var crop=Detect.Crop(game,mouse);
        using(var frame=new Bitmap(crop.Width,crop.Height))
        using(var source=new Bitmap(card.Width,card.Height)){
            using(var g=Graphics.FromImage(frame))g.Clear(Color.Gray);
            using(var g=Graphics.FromImage(source))g.Clear(Color.Gray);
            var free=Legend.FreeSpace(frame,crop);
            var dock=StatGuide.Scenery(frame,crop,game,card,mouse,Rectangle.Empty);
            Action<Item,bool,DateTime,GuideRows> verify=(gear,show,when,expected)=>{
                var guide=StatGuide.Place(gear,card,game,mouse,free,dock,expected);
                Expect(!guide.IsEmpty && guide.Top>=card.Bottom && !guide.IntersectsWith(Inventory.Crop(game))
                    && !guide.Contains(mouse),"blocked labels stay below the card outside inventory");
                Point at;
                using(var layer=Legend.Compose(gear,source,card,game,mouse,build,show,out at,free,dock,when))
                using(var reference=new Bitmap(layer.Width,layer.Height,PixelFormat.Format32bppPArgb)){
                    Expect(Rectangle.Union(card,guide)==new Rectangle(at,layer.Size),"guide size for "+expected);
                    guide.Offset(-at.X,-at.Y);
                    using(var g=Graphics.FromImage(reference))StatGuide.Paint(g,guide,gear,build,expected);
                    int purple=0,changed=0;
                    for(int y=guide.Top;y<guide.Bottom;y+=2)for(int x=guide.Left;x<guide.Right;x+=2){
                        var c=layer.GetPixel(x,y);
                        if(c!=reference.GetPixel(x,y))changed++;
                        if(y>=guide.Bottom-32 && c.A>180 && c.R>170 && c.B>185 && c.G+25<c.R)purple++;
                    }
                    Expect(changed==0,"expected guide content for "+expected);
                    Expect((purple>2)==((expected&GuideRows.Key)!=0),"priority key follows legend toggle");
                }
            };
            verify(item,true,Market.Checked,GuideRows.Key|GuideRows.Price);
            verify(item,false,Market.Checked,GuideRows.Price);
            verify(item,true,Market.Checked.AddHours(25),GuideRows.Key|GuideRows.Refresh);
            var other=Examples.Regrade(item,build);
            other.ReadyToCompare=true;
            verify(other,true,Market.Checked,GuideRows.Key|GuideRows.Price);
            other.ReadyToCompare=false;
            other.Base="Cavalry Bow";
            verify(other,true,Market.Checked,GuideRows.Key);
            verify(other,false,Market.Checked,GuideRows.None);
            Point origin;
            foreach(var limit in new[]{175,150}){
                Func<Rectangle,bool> narrow=r=>r.Height<=limit && dock(r);
                var rows=limit==175?GuideRows.Price:GuideRows.None;
                var smaller=StatGuide.Place(item,card,game,mouse,free,narrow,rows);
                using(var layer=Legend.Compose(item,source,card,game,mouse,build,true,out origin,free,narrow,Market.Checked))
                    Expect(!smaller.IsEmpty && new Rectangle(origin,layer.Size)==Rectangle.Union(card,smaller),"keep what fits at "+limit);
            }
            using(var layer=Legend.Compose(item,source,card,game,mouse,build,true,out origin,free,r=>false,Market.Checked))
                Expect(new Rectangle(origin,layer.Size)==card,"no fallback without safe room");
        }
    }
    static void StatGuideChecks(Model model){
        foreach(var build in Build.Defaults())
        foreach(var lines in Examples.Items.Take(9)){
            var item=model.Read(lines,build);
            Expect(item.Targets.Length>0 && item.Targets.All(t=>!string.IsNullOrEmpty(t.Why)),build.Name+" reasons "+item.Slot);
            foreach(int h in new[]{720,1080,1440,2160}){
                var screen=new Rectangle(-h*16/9,50,h*16/9,h);
                var card=new Rectangle(screen.Left+h/2,50+h/4,h/2,h/2);
                var guide=StatGuide.Place(item,card,screen,Point.Empty,r=>true);
                Expect(!guide.IsEmpty && screen.Contains(guide) && !guide.IntersectsWith(card),"guide fits "+h);
                var cursor=new Point(guide.Left+5,guide.Top+5);
                var moved=StatGuide.Place(item,card,screen,cursor,r=>true);
                Expect(!moved.IsEmpty && !moved.Contains(cursor),"avoid pointer "+h);
            }
        }
        var early=Build.Defaults()[0];
        Expect(Model.Grade("+12% increased Attack and Cast Speed",false)==Kind.Attack,"signed combined speed");
        var quiver=model.Read(Examples.Items[0].Concat(new[]{"12% increased Attack and Cast Speed"}),early);
        Expect(quiver.Targets.Single(t=>t.Name=="Attack speed").Hit &&
            Reference.Read(quiver,true).Get("Attack speed")=="12%","combined attack and cast speed");
        foreach(var text in new[]{"12% increased Cast Speed","12% reduced Attack and Cast Speed","12 increased Attack and Cast Speed","12% increased Attack and Cast Speed while moving"}){
            var other=model.Read(Examples.Items[0].Concat(new[]{text}),early);
            Expect(!other.Targets.Single(t=>t.Name=="Attack speed").Hit,"exclude "+text);
        }
        var savedGame=new Rectangle(0,23,2560,1369);
        var pointer=new Point(2120,900);
        var cardBox=new Rectangle(1793,70,692,776);
        var crop=Detect.Crop(savedGame,pointer);
        using(var frame=new Bitmap(crop.Width,crop.Height)){
            using(var g=Graphics.FromImage(frame))g.Clear(Color.Gray);
            var free=Legend.FreeSpace(frame,crop);
            var dock=StatGuide.Scenery(frame,crop,savedGame,cardBox,pointer,Rectangle.Empty);
            var guide=StatGuide.Place(quiver,cardBox,savedGame,pointer,free,dock);
            Expect(!guide.IsEmpty && crop.Contains(guide) && guide.Right<Inventory.Crop(savedGame).Left,"dock beside inventory");
            Expect(!StatGuide.Scenery(frame,crop,savedGame,cardBox,pointer,guide)(guide),"reserve details panel");
        }
        using(var pair=Pair()){
            var bounds=new Rectangle(Point.Empty,pair.Size);
            var cursor=new Point(960,650);
            var first=Detect.Find(pair,cursor,pair.Height);
            var dock=StatGuide.Scenery(pair,bounds,bounds,first,cursor,Rectangle.Empty);
            Expect(!first.IsEmpty && !dock(new Rectangle(10,50,200,100)),"second tooltip blocks scenery fallback");
        }
        var custom=new Build("My rules"){Custom=true,Gear="boots",Want="life,life,cast speed"};
        var game=new Rectangle(0,0,1920,1080);
        var area=new Rectangle(600,200,600,450);
        var ring=model.Read(Examples.Items[7],custom);
        Expect(StatGuide.Place(ring,area,game,Point.Empty,r=>true).IsEmpty,"no off-build custom advice");
        var boots=model.Read(Examples.Items[2],custom);
        Expect(boots.Targets.Length==2 && boots.Matched==1,"custom targets");
        Expect(StatGuide.Place(boots,area,game,Point.Empty,r=>false).IsEmpty,"occupied frame");
        Expect(StatGuide.Place(boots,area,game,Point.Empty,null).IsEmpty,"uncaptured frame");
    }
    static void AltFrame(Bitmap scene,Rectangle area,Point mouse,Item item,Build build,string path){
        Point at;
        var game=new Rectangle(Point.Empty,scene.Size);
        using(var card=scene.Clone(area,PixelFormat.Format32bppArgb))
        using(var layer=Legend.Compose(item,card,area,game,mouse,build,true,out at,Legend.FreeSpace(scene,game))){
            Expect(layer.Height>area.Height+100 || layer.Width>area.Width+100,"Alt guide rendered "+area+" "+layer.Size+" "+item.State+" "+item.Slot);
            Point originalAt;
            using(var original=Legend.Compose(item,card,area,game,mouse,build,true,out originalAt)){
                using(var expected=new Bitmap(original.Width,original.Height,PixelFormat.Format32bppPArgb)){
                    using(var g=Graphics.FromImage(expected))g.DrawImageUnscaled(layer,at.X-originalAt.X,at.Y-originalAt.Y);
                    Expect(Enumerable.Range(0,original.Height).All(y=>Enumerable.Range(0,original.Width).All(x=>
                        original.GetPixel(x,y)==expected.GetPixel(x,y))),"unchanged marks, legend and price");
                }
            }
            if(path==null)return;
            var crop=Rectangle.Intersect(game,Rectangle.Inflate(new Rectangle(at,layer.Size),20,20));
            using(var frame=scene.Clone(crop,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,at.X-crop.X,at.Y-crop.Y);
                frame.Save(path,ImageFormat.Png);
            }
        }
    }
}
