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
            Misses(root,expect);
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
    // Missed reads are kept apart from the rolling 200 (owner, 16 Dec 2026, miss-loop plan step 1).
    static void Misses(string root,Action<bool,string> expect){
        var kv=new Func<string,string,System.Collections.Generic.KeyValuePair<string,string>>((k,v)=>new System.Collections.Generic.KeyValuePair<string,string>(k,v));
        Func<Hold,System.Collections.Generic.KeyValuePair<string,string>[],string> kind=(h,o)=>{var m=SavedReads.Miss(h,o);return m==null?"none":m[0]+(m[1]==null?"":" "+m[1]);};
        expect(kind(Hold.Alt,new[]{kv("slot","amulet"),kv("outcome","Not saved"),kv("detail","Slot unclear. Reopen with I, retry Alt.")})=="alt-not-saved Slot unclear. Reopen with I, retry Alt.","Alt not saved is a miss");
        expect(kind(Hold.Alt,new[]{kv("outcome","Partial"),kv("detail","Hidden modifiers need an import")})=="alt-partial Hidden modifiers need an import","Alt partial is a miss");
        expect(kind(Hold.Alt,new[]{kv("outcome","Saved"),kv("detail","Saved for this build.")})=="none" &&
            kind(Hold.Alt,new[]{kv("outcome","Not saved"),kv("detail","Clicked during the read. Hold Alt again to save.")})=="none" &&
            kind(Hold.Alt,new[]{kv("status","No readable gear")})=="none","a saved Alt, a clicked Alt and an Alt away from the inventory are not misses");
        expect(kind(Hold.Shift,new[]{kv("cards","2, types bow / unread, a card unread")})=="shift-no-compare cards 2, types bow / unread, a card unread" &&
            kind(Hold.Detail,new[]{kv("cards","1, one card")})=="shift-no-compare cards 1, one card","a Shift or Shift+Alt that built no comparison is a miss");
        expect(kind(Hold.Shift,new[]{kv("cards","0, no card")})=="none" && kind(Hold.Shift,new[]{kv("item","bow"),kv("verdict","keep")})=="none" &&
            kind(Hold.Inventory,new[]{kv("status","Inventory not visible")})=="none","Shift with no card in view, a comparison and every I are not misses");
        expect(SavedReads.CharacterMissed("not shown, the comparison closed first, PoB unavailable") && SavedReads.CharacterMissed("priorities, Path of Building didn't answer") &&
            !SavedReads.CharacterMissed("keep") && !SavedReads.CharacterMissed("swap") && !SavedReads.CharacterMissed("keep, attributes too low") &&
            !SavedReads.CharacterMissed(null),"the character's late line is a miss only when it did not judge");

        var store=new SavedReads(Path.Combine(root,"misses-store")){On=true};
        var start=new DateTime(2026,12,16,13,0,0);
        Func<int,Hold,SavedReads.Read> make=(i,h)=>new SavedReads.Read{Gesture=h,At=start.AddSeconds(i),Game=new Size(2560,1369),Frame=Noise(16,16,i)};
        // A miss known before the hand-over goes straight to reads\misses.
        var alt=make(0,Hold.Alt);alt.Observe("outcome","Not saved");
        store.Pin(alt,SavedReads.AltNotSaved,"Slot unclear. Reopen with I, retry Alt.");
        store.Save(alt);store.Flush();
        string altDir=Path.Combine(store.Misses,"20261216-130000-000-alt");
        expect(Directory.Exists(altDir) && store.Count()==0 && store.MissCount()==1,"a missed read is kept in reads\\misses, not in the rolling 200");
        var lines=File.ReadAllLines(Path.Combine(altDir,"read.case"));
        expect(lines.Count(l=>l=="observed miss alt-not-saved Slot unclear. Reopen with I, retry Alt.")==1,"read.case names the miss once");
        // A miss known after the write (the character's late answer) moves the folder.
        var shift=make(1,Hold.Shift);shift.Observe("character","asked");
        store.Save(shift);store.Flush();
        expect(store.Count()==1,"a plain Shift that asked the character is first a normal read");
        store.Pin(shift,SavedReads.ShiftCharacter,"not shown, the comparison closed first, PoB unavailable");
        store.Pin(shift,SavedReads.ShiftCharacter,"not shown, the comparison closed first, PoB unavailable");
        store.Flush();
        string shiftDir=Path.Combine(store.Misses,"20261216-130001-000-shift");
        expect(store.Count()==0 && store.MissCount()==2 && Directory.Exists(shiftDir),"a late miss moves its read into misses");
        expect(File.ReadAllLines(Path.Combine(shiftDir,"read.case")).Count(l=>l.StartsWith("observed miss shift-character not shown"))==1,"a late miss is written once");
        // A pin right after the hand-over, before the writer runs: one folder, one line.
        var dropped=make(2,Hold.Alt);
        store.Save(dropped);store.Pin(dropped,SavedReads.Dropped,"key released");store.Flush();
        string droppedDir=Path.Combine(store.Misses,"20261216-130002-000-alt");
        expect(Directory.Exists(droppedDir) && File.ReadAllLines(Path.Combine(droppedDir,"read.case")).Count(l=>l=="observed miss read-dropped key released")==1,
            "a pin racing the writer still gives one folder and one line");
        // A read with no crop is never written, so a pin leaves nothing on disk.
        var none=new SavedReads.Read{Gesture=Hold.Shift,At=start.AddSeconds(3)};
        store.Save(none);store.Pin(none,SavedReads.ShiftCharacter,"priorities, x");store.Flush();
        expect(store.MissCount()==3,"a press without a crop pins nothing");
        // Cap: 100 misses, oldest out; the rolling 200 never deletes a miss.
        for(int i=10;i<110;i++){var r=make(i,Hold.Alt);store.Pin(r,SavedReads.AltPartial,"x");store.Save(r);}
        for(int i=200;i<405;i++)store.Save(make(i,Hold.Shift));
        store.Flush();
        expect(store.MissCount()==SavedReads.KeepMisses && store.Count()==SavedReads.Keep,"misses keep the newest 100, reads the newest 200");
        expect(!Directory.Exists(altDir) && Directory.Exists(Path.Combine(store.Misses,"20261216-130149-000-alt")),"the oldest miss goes first");
        // A saved miss is still a replay case an older build reads: only observed lines.
        expect(File.ReadAllLines(Path.Combine(store.Misses,"20261216-130149-000-alt","read.case")).All(l=>l.StartsWith("#") || l.StartsWith("source ") ||
            l.StartsWith("step ") || l.StartsWith("observed ") || l.StartsWith("build ")),"a kept miss adds no line an older replay runner refuses");
        // Tray wording and delete cover the misses.
        expect(Lens.ReadsLine(200,3)=="Open saved reads   /   200 of 200, 3 missed kept" && Lens.ReadsLine(5,0)=="Open saved reads   /   5 of 200","tray line counts kept misses");
        expect(Lens.DeleteAsk(1,0)=="Delete the 1 saved read on this PC?" && Lens.DeleteAsk(4,1).StartsWith("Delete the 4 saved reads and the 1 kept missed read on this PC?"),
            "delete names the kept misses");
        string mine=Path.Combine(store.Misses,"my notes");
        Directory.CreateDirectory(mine);
        expect(store.DeleteAll()==0 && store.Count()==0 && store.MissCount()==0 && Directory.Exists(mine),"delete clears kept misses too, and only folders FrostLens wrote");
        expect(Lens.ExitLine(new Lens.Session{Presses=42,Read=37,Misses=3})=="exit, 42 presses, 37 read, 3 missed","exit line format");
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
