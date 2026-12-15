using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// "Keep my last 200 reads for testing": what one press leaves on disk, the cap of 200,
// that the tick changes no answer, and what it costs per press.
static class SavedReadsChecks {
    public static void Run(Action<bool,string> expect){
        string root=Path.Combine(Path.GetTempPath(),"FrostLensReadsCheck-"+Guid.NewGuid().ToString("N"));
        try{
            Store(root,expect);
            Press(root,expect);
        }finally{
            try{if(Directory.Exists(root))Directory.Delete(root,true);}catch(Exception){}
        }
    }
    static Bitmap Noise(int w,int h,int seed){
        var b=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var r=new Random(seed);
        using(var g=Graphics.FromImage(b))
            for(int i=0;i<400;i++)
                using(var brush=new SolidBrush(Color.FromArgb(r.Next(256),r.Next(256),r.Next(256))))
                    g.FillRectangle(brush,r.Next(w),r.Next(h),r.Next(8,120),r.Next(8,120));
        return b;
    }
    static bool Same(Bitmap a,Bitmap b){
        if(a.Size!=b.Size)return false;
        for(int y=0;y<a.Height;y+=7)for(int x=0;x<a.Width;x+=5)
            if(a.GetPixel(x,y).ToArgb()!=b.GetPixel(x,y).ToArgb())return false;
        return true;
    }
    static void Store(string root,Action<bool,string> expect){
        var store=new SavedReads(Path.Combine(root,"store"));
        // Off: the crop is freed and nothing is written.
        var off=new SavedReads.Read{Gesture=Hold.Alt,At=DateTime.Now,Frame=new Bitmap(10,10)};
        store.Save(off);store.Flush();
        expect(off.Frame==null && store.Count()==0 && !Directory.Exists(store.Root),"tick off writes nothing and frees the crop");

        store.On=true;
        var start=new DateTime(2026,12,15,16,0,0);
        // An Alt-sized crop at the owner's 2560 x 1369 client: the cost a press pays.
        var hand=new Stopwatch();
        var write=Stopwatch.StartNew();
        Bitmap first=Noise(1000,1369,1);
        using(var copy=(Bitmap)first.Clone()){
            for(int i=0;i<22;i++){
                var read=new SavedReads.Read{Gesture=i%4==0?Hold.Inventory:i%4==1?Hold.Alt:i%4==2?Hold.Shift:Hold.Detail,
                    At=start.AddSeconds(i),Pointer=new Point(2268,308),Origin=new Point(1560,0),Game=new Size(2560,1369),
                    Stamp="5ad67cb",Build=1,Frame=i==21?first:Noise(1000,1369,i+2)};
                read.Observe("slot","amulet");read.Observe("status","Not saved\r\nline\ttwo");
                read.Observe("pending","none");read.Observe("empty","  ");
                hand.Start();store.Save(read);hand.Stop();
            }
            store.Flush();write.Stop();
            // 180 more small reads: 202 in all, the newest 200 stay.
            for(int i=22;i<202;i++){
                var read=new SavedReads.Read{Gesture=i%4==0?Hold.Inventory:i%4==1?Hold.Alt:i%4==2?Hold.Shift:Hold.Detail,
                    At=start.AddSeconds(i),Game=new Size(2560,1369),Frame=Noise(16,16,i)};
                store.Save(read);
            }
            store.Flush();
            var folders=Directory.GetDirectories(store.Root).Select(Path.GetFileName).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
            expect(folders.Length==200 && store.Count()==200,"keeps the newest 200 reads");
            expect(folders[0]=="20261215-160002-000-shift" && folders[199]=="20261215-160321-000-alt","oldest deleted first, gesture in the folder name");
            var newest=Path.Combine(store.Root,"20261215-160021-000-alt");
            using(var png=new Bitmap(Path.Combine(newest,"frame.png")))
                expect(Same(png,copy),"frame.png is the press's own crop");
            var lines=File.ReadAllLines(Path.Combine(newest,"read.case"));
            expect(lines.Contains("step Alt frame.png 2268 308 game 2560 1369 at 1560 0"),"step line in client coordinates with crop origin");
            expect(lines.Contains("stamp 5ad67cb") && lines.Contains("build 1") && lines.Any(l=>l.StartsWith("source saved read 2026-12-15 16:00:21")),
                "stamp, build and source");
            expect(lines.Contains("observed slot amulet") && lines.Contains("observed status Not saved line two") &&
                !lines.Any(l=>l.StartsWith("observed empty")),"observed answers on one line each");
            expect(!lines.Any(l=>l.StartsWith("expect")),"a saved read is unlabelled: no expect line");
            expect(!Directory.GetDirectories(store.Root).Any(d=>d.EndsWith(".tmp")),"no half-written folder left");
        }
        Console.WriteLine("Saved reads: hand-over "+(hand.Elapsed.TotalMilliseconds/22).ToString("0.000")+
            " ms per press on the key path, background write "+(write.Elapsed.TotalMilliseconds/22).ToString("0")+" ms per read (1000 x 1369 crop)");
        expect(hand.Elapsed.TotalMilliseconds/22<5,"hand-over stays off the disk");

        // Delete removes only the tick's own folders.
        string other=Path.Combine(store.Root,"my notes");
        Directory.CreateDirectory(other);
        expect(store.DeleteAll()==0 && store.Count()==0 && Directory.Exists(other),"delete keeps folders the tick did not write");
        expect(SavedReads.Slots(new[]{"rings2","amulets","body armours"})=="amulet,body,ring2" && SavedReads.Slots(new string[0])=="none" &&
            SavedReads.Item("rings")=="ring" && SavedReads.Slot("rings")=="ring1","slot names match replay cases");
    }
    // A real I press through Lens: the saved crop is the same pixels Lens read,
    // and the answer is the same with the tick on and off.
    static void Press(string root,Action<bool,string> expect){
        var shots=new System.Collections.Generic.List<string>();
        string profile=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        string[] answers=new string[2];
        try{
            for(int pass=0;pass<2;pass++){
                bool on=pass==1;
                using(var scene=InventoryChecks.Scene())
                using(var lens=new Lens(false,true,profile)){
                    lens.TestKeepReads(Path.Combine(root,"press"),on);
                    Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
                    Game.Fixture=scene;Game.Pointer=new Point(500,620);Game.Shots=0;
                    lens.TestTick();Game.InventoryDown=true;lens.TestTick();Game.InventoryDown=false;lens.TestTick();
                    Thread.Sleep(270);lens.TestTick();
                    var watch=Stopwatch.StartNew();
                    while(lens.Reading && watch.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                    lens.TestReads.Flush();
                    expect(Game.Shots==1 && lens.TestSummary!=null,"I press read once, tick "+(on?"on":"off"));
                    answers[pass]=lens.TestSummary==null?"":lens.TestSummary.Checked+"/"+lens.TestSummary.Saved+"/"+
                        string.Join(",",lens.TestBuild.Inventory.Pending.OrderBy(k=>k));
                    expect(lens.TestReads.Count()==(on?1:0),"the tick alone decides whether the press is kept, "+(on?"on":"off"));
                    if(on){
                        string dir=Directory.GetDirectories(lens.TestReads.Root).Single();
                        var lines=File.ReadAllLines(Path.Combine(dir,"read.case"));
                        var crop=Inventory.Crop(new Rectangle(Point.Empty,scene.Size));
                        expect(lines.Contains("step I frame.png 500 620 game "+scene.Width+" "+scene.Height+" at "+crop.X+" "+crop.Y),
                            "I step names the pointer, client size and crop origin");
                        expect(lines.Contains("observed status "+lens.TestSummary.Checked+"/10 slots checked") &&
                            lines.Any(l=>l.StartsWith("observed pending ")),"I answer and pending set observed");
                        using(var png=new Bitmap(Path.Combine(dir,"frame.png")))
                        using(var want=scene.Clone(crop,PixelFormat.Format32bppArgb))
                            expect(Same(png,want),"saved crop matches the frame Lens read");
                    }
                    Game.Fixture=null;
                }
                foreach(var ext in new[]{"gear","gear.lock"}){var f=Path.ChangeExtension(profile,ext);if(File.Exists(f))File.Delete(f);}
            }
            expect(answers[0]==answers[1] && answers[0].Length>0,"same I answer with the tick on and off");
        }finally{Game.Mock=false;}
    }
}
