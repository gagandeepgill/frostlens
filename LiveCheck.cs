using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Drawing.Imaging;

// Opt-in validation. Only the test executable includes this. No stored images or profile changes.
static class LiveCheck {
    static bool Same(Point p,Rectangle r){
        Rectangle other;
        return Game.Active(out other)&&r==other&&Math.Abs(Cursor.Position.X-p.X)<=6&&Math.Abs(Cursor.Position.Y-p.Y)<=6;
    }
    static void Wait(int ms){
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(30);}
    }
    public static void Motion(){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
        using(var app=new Lens(false))
        using(var watch=new System.Windows.Forms.Timer{Interval=40}){
            HoverStamp previous=null;
            int identity=0,count=0,largest=0;
            Point origin=Point.Empty;
            var elapsed=Stopwatch.StartNew();
            watch.Tick+=(s,e)=>{
                var current=app.MarksShowing?app.VisibleStamp:null;
                if(current!=previous){
                    if(previous!=null)Console.WriteLine("Cleared "+identity+" after "+count+" samples, maximum movement "+largest+" px at "+elapsed.ElapsedMilliseconds);
                    if(current!=null){
                        count=0;largest=0;origin=Game.Mouse;
                        Console.WriteLine("Shown "+(++identity)+" at "+elapsed.ElapsedMilliseconds);
                    }
                    previous=current;
                }
                if(current!=null){
                    count++;
                    Point p=Game.Mouse;
                    int travel=Math.Max(Math.Abs(p.X-origin.X),Math.Abs(p.Y-origin.Y));
                    if(travel>largest){
                        largest=travel;
                        if(travel>6)Console.WriteLine("Held "+identity+" after "+count+" samples, movement "+travel+" px");
                    }
                }
                if(elapsed.Elapsed.TotalSeconds>=180 || System.IO.File.Exists("bin/motion.stop")){
                    watch.Stop();app.ExitThread();
                }
            };
            watch.Start();Application.Run(app);
        }
        Console.WriteLine("Done");
    }
    public static void Run(){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
        var model=new Model();var builds=Build.Defaults();
        var sw=Stopwatch.StartNew();long next=0;
        using(var marks=new Marks()){
            while(sw.Elapsed.TotalSeconds<45 && !System.IO.File.Exists("bin/live.stop")){
                Wait(200);
                Rectangle game;
                bool active=Game.Active(out game);
                if(sw.ElapsedMilliseconds>next){Console.WriteLine(active?"Foreground":"Waiting for game");next=sw.ElapsedMilliseconds+9000;}
                if(!active)continue;
                var mouse=Cursor.Position;
                var crop=Detect.Crop(game,mouse);
                using(var frame=Game.Take(crop)){
                    var rect=Detect.Find(frame,new Point(mouse.X-crop.X,mouse.Y-crop.Y),game.Height);
                    if(rect.IsEmpty)continue;
                    var first=Lens.Read(frame,rect,model,builds[0]).Result;
                    if(first==null||!Same(mouse,game))continue;
                    using(var source=frame.Clone(rect,PixelFormat.Format32bppArgb)){
                        rect.Offset(crop.Location);
                        var stamp=new HoverStamp(source,rect,first);
                        if(!stamp.Stable())continue;
                        Console.WriteLine("Hover "+first.Slot+" rows "+first.Stats.Count+" title offset "+first.TitleTop);
                        foreach(var build in builds){
                            if(!Same(mouse,game)||!stamp.Stable())break;
                            var item=Examples.Regrade(first,build);
                            bool tip;
                            var free=Legend.FreeSpace(frame,crop);
                            var key=Legend.Place(item,rect,game,mouse,out tip,free);
                            var inside=Corners.Find(source,item,game.Height,new Point(mouse.X-rect.X,mouse.Y-rect.Y),false);
                            if(!inside.IsEmpty){inside.Offset(rect.Location);key=inside;}
                            marks.Present(item,source,rect,game,mouse,build,free);
                            var start=sw.ElapsedMilliseconds;
                            while(sw.ElapsedMilliseconds-start<220 && Same(mouse,game))Wait(35);
                            if(!Same(mouse,game)||!stamp.Stable())break;
                            int legend=0;
                            if(!key.IsEmpty)using(var bar=Game.Take(key)){
                                for(int x=2;x<bar.Width-2;x++){
                                    var c=bar.GetPixel(x,bar.Height/2);
                                    if(c.G>143&&c.B>110)legend++;
                                }
                            }
                            using(var shown=Game.Take(rect)){
                                string line="";
                                foreach(var s in item.Stats){
                                    var box=Marks.Band(s,item,source.Size,game.Height);
                                    if(box.IsEmpty)continue;
                                    int total=0,match=0;
                                    var target=PanelView.colors[(int)s.Kind];
                                    for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++){
                                        var before=source.GetPixel(x,y);
                                        if(before.B<182||!Marks.Blue(before))continue;
                                        total++;
                                        var c=shown.GetPixel(x,y);
                                        if(Math.Abs(c.R-target.R)+Math.Abs(c.G-target.G)+Math.Abs(c.B-target.B)<100)match++;
                                    }
                                    line+=" "+s.Kind+"="+match+"/"+total;
                                }
                                Console.WriteLine(build.Name+" legend="+legend+" "+(key.IsEmpty?"hidden":key.Top<rect.Bottom?"above":"below")+line);
                            }
                            while(sw.ElapsedMilliseconds-start<1050 && Same(mouse,game)&&stamp.Stable())Wait(65);
                        }
                        marks.Hide();
                        while(sw.Elapsed.TotalSeconds<45&&!System.IO.File.Exists("bin/live.stop")&&Same(mouse,game)&&stamp.Stable())Wait(110);
                    }
                }
            }
        }
        Console.WriteLine("Completed");
    }
}
