using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

// The Shift answer tags (owner's design A, 15 Dec 2026) on the drawn
// ShiftFrameChecks pairs at 2560 x 1369 and scaled to 1920 x 1080 (right
// edge anchored, as the game scales its UI). Card finding, tag and banner
// placement and drawing only: no OCR, runs anywhere.
static class CompareTagChecks {
    // The 2560 scene scaled by client height, keeping its right edge. The
    // game draws each card's frame at the client's own size, so the 1 px top
    // rule is drawn again after scaling instead of being blurred away.
    static Bitmap Scaled(Bitmap scene,ShiftFrameChecks.Layout l,int w,int h,out Func<Point,Point> map){
        float k=(float)h/scene.Height;
        int full=(int)Math.Round(scene.Width*k),shift=full-w;
        var b=new Bitmap(w,h);
        Func<Point,Point> to=p=>new Point((int)Math.Round(p.X*k)-shift,(int)Math.Round(p.Y*k));
        using(var g=Graphics.FromImage(b)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(scene,new Rectangle(-shift,0,full,h));
            if(k!=1)
                using(var edge=new Pen(Color.FromArgb(165,129,73)))
                    foreach(var c in new[]{l.Worn,l.Spare}){
                        var from=to(new Point(c.Bounds.Left,c.Bounds.Top));var end=to(new Point(c.Bounds.Right,c.Bounds.Top));
                        g.DrawLine(edge,from.X,from.Y,end.X,end.Y);
                    }
        }
        map=to;
        return b;
    }
    static Comparison Pair(Model model,ShiftFrameChecks.Layout l,Bitmap frame,Point pointer,bool known,out Rectangle cardA,out Rectangle cardB){
        var build=Build.Defaults()[0].Snapshot();
        var worn=model.Read(l.Worn.Rows,build);
        var spare=model.Read(l.Spare.Rows,build);
        if(known)build.Inspect(l.Slot,worn);
        int h=frame.Height;
        var a=Detect.Find(frame,pointer,h);
        var b=Detect.Find(frame,pointer,h,a);
        if(a.Left>b.Left){var t=a;a=b;b=t;}
        var bodyA=Detect.Body(frame,a,b);
        var bodyB=Detect.Body(frame,b,a);
        cardA=Comparison.Visible(frame,a,bodyA,a.Bottom);
        cardB=Comparison.Visible(frame,b,bodyB,b.Bottom);
        // As Comparison.Read: both cards with the caption room above.
        var cards=Rectangle.Union(Rectangle.FromLTRB(bodyA.Left,a.Top-h/18,bodyA.Right,a.Bottom),
            Rectangle.FromLTRB(bodyB.Left,b.Top-h/18,bodyB.Right,b.Bottom));
        var pair=Comparison.Match(worn,spare,false,false,build,cards,true,false);
        if(pair!=null){pair.LeftCard=cardA;pair.RightCard=cardB;}
        return pair;
    }
    public static void Run(Model model,Action<bool,string> expect){
        var cost=new Stopwatch();
        int draws=0;
        foreach(var size in new[]{new Size(1920,1080),new Size(2560,1369)})
        foreach(var l in ShiftFrameChecks.Layouts()){
            string name=l.Name+" "+size.Width;
            using(var scene=ShiftFrameChecks.Scene(l)){
                Func<Point,Point> map;
                using(var frame=Scaled(scene,l,size.Width,size.Height,out map)){
                    var pointer=map(l.Pointer);
                    var wornTop=map(new Point(l.Worn.Bounds.Left,l.Worn.Bounds.Top)).Y;
                    var spareTop=map(new Point(l.Spare.Bounds.Left,l.Spare.Bounds.Top)).Y;
                    Rectangle a,b;
                    var pair=Pair(model,l,frame,pointer,true,out a,out b);
                    expect(pair!=null && pair.Verdict!=null && !pair.Verdict.Question,"an answer for the "+name);
                    expect(!a.IsEmpty && !b.IsEmpty && Math.Abs(a.Top-wornTop)<=2 && Math.Abs(b.Top-spareTop)<=2,
                        "each card's top is its title rule "+name+" "+a.Top+"/"+wornTop+" "+b.Top+"/"+spareTop);
                    cost.Start();
                    var whole=pair.Place(frame,pointer);
                    using(var layer=pair.Render(whole.Size)){
                        cost.Stop();draws++;
                        var tl=pair.LeftTagBox;var tr=pair.RightTagBox;var banner=pair.BannerBox;
                        expect(pair.Tagged && tl.Bottom<=a.Top && a.Top-tl.Bottom<=6 && tr.Bottom<=b.Top && b.Top-tr.Bottom<=6,
                            "tags sit just above both cards "+name);
                        expect(tl.Left==a.Left && tl.Right==a.Right && tr.Left==b.Left && tr.Right==b.Right,"tags are card-wide "+name);
                        int th=Comparison.TagHeight(size.Height);
                        expect(tl.Height==th && th>=size.Height*36/1000,"tag height scales with the window "+name);
                        expect(new Rectangle(Point.Empty,frame.Size).Contains(whole) && !tl.Contains(pointer) && !tr.Contains(pointer) &&
                            !banner.Contains(pointer),"nothing covers the pointer "+name);
                        expect(!banner.IntersectsWith(tl) && !banner.IntersectsWith(tr) && !banner.IntersectsWith(a) && !banner.IntersectsWith(b),
                            "the banner clears the tags and cards "+name);
                        expect(pair.Verdict.Winner==-1 && pair.Verdict.Headline==pair.Verdict.Title,"the worn left card gets the answer "+name);
                        var other=string.Join("",pair.TagParts(1).Select(p=>p.Key));
                        expect(other.StartsWith("Spare"),"the other card is the spare "+name+": "+other);
                        // A green border on the card to wear only; the gap between the parts stays see-through.
                        Func<Rectangle,int> border=r=>{int n=0;int y=r.Top-whole.Top+1;
                            for(int x=r.Left-whole.Left+4;x<r.Right-whole.Left-4;x++){
                                var c=layer.GetPixel(x,y);if(c.G>150 && c.G>c.R+30 && c.G>c.B+20)n++;}return n;};
                        expect(border(tl)>tl.Width/2 && border(tr)==0,"one green tag, on the card to wear "+name);
                        int gapX=(tl.Right+tr.Left)/2-whole.Left,gapY=Math.Min(a.Bottom,b.Bottom)-whole.Top-4;
                        expect(tr.Left-tl.Right<3 || gapX<0 || gapX>=layer.Width || gapY<0 || gapY>=layer.Height ||
                            layer.GetPixel(gapX,gapY).A==0,"the layer is see-through between its parts "+name);
                    }
                    // A question: plain tags, no green.
                    var unknown=Pair(model,l,frame,pointer,false,out a,out b);
                    unknown.Place(frame,pointer);
                    expect(unknown.Verdict.Question && unknown.Tagged && unknown.TagParts(-1).Single().Key=="Left card" &&
                        unknown.TagParts(1).Single().Key=="Right card","a question names the cards and picks none "+name);
                    // The pointer on a tag's spot: no tags there, the banner names the side.
                    var blocked=Pair(model,l,frame,pointer,true,out a,out b);
                    var spot=new Point(a.Left+a.Width/2,a.Top-TagRoom(size)/2-2);
                    blocked.Place(frame,spot);
                    expect(!blocked.LeftTagBox.Contains(spot) && !blocked.RightTagBox.Contains(spot) &&
                        (blocked.Tagged || blocked.Verdict.Headline=="Keep yours: the left card"),"tags step aside from the pointer "+name);
                }
            }
        }
        // A card at the top of the window: the tags go under the cards, the banner under them.
        var top=ShiftFrameChecks.Layouts()[1];
        using(var scene=ShiftFrameChecks.Scene(top))
        using(var raised=new Bitmap(scene.Width,scene.Height)){
            using(var g=Graphics.FromImage(raised))g.DrawImageUnscaled(scene,0,-(top.Worn.Bounds.Top-30));
            var pointer=new Point(top.Pointer.X,top.Pointer.Y-(top.Worn.Bounds.Top-30));
            Rectangle a,b;
            var pair=Pair(model,top,raised,pointer,true,out a,out b);
            pair.Place(raised,pointer);
            expect(pair.Tagged && pair.LeftTagBox.Top>=a.Bottom && pair.BannerBox.Top>=pair.LeftTagBox.Bottom,
                "no room above: tags under the cards, banner under the tags "+pair.LeftTagBox+" "+pair.BannerBox);
        }
        double ms=cost.Elapsed.TotalMilliseconds/Math.Max(1,draws);
        Console.WriteLine("Shift tags: place and draw "+ms.ToString("0.0")+" ms per press (mean of "+draws+")");
        expect(ms<40,"tags add little to a Shift press");
    }
    static int TagRoom(Size s){return Comparison.TagHeight(s.Height);}
}
