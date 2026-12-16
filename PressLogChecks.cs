using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// The always-on press log: one line per I, Alt or Shift press through the real
// Lens key logic, each "no read" reason, one line for a held key, the 1 MB roll,
// an unwritable folder never breaking a read, and what a line costs.
static class PressLogChecks {
    public static void Run(Action<bool,string> expect){
        string root=Path.Combine(Path.GetTempPath(),"FrostLensPressLogCheck-"+Guid.NewGuid().ToString("N"));
        try{
            Store(root,expect);
            Presses(root,expect);
        }finally{
            try{if(Directory.Exists(root))Directory.Delete(root,true);}catch(Exception){}
        }
    }
    static void Store(string root,Action<bool,string> expect){
        var log=new PressLog(Path.Combine(root,"store"));
        var at=new DateTime(2026,12,15,12,4,2,471);
        log.Write(at,"I read 212 ms status 10/10 slots checked\r\nsecond\tline");
        log.Flush();
        var lines=File.ReadAllLines(log.File);
        expect(lines.Length==1 && lines[0]=="2026-12-15 12:04:02.471 I read 212 ms status 10/10 slots checked second line","one line per write, time to the ms, no line breaks");

        // Roll: a full log becomes presses.1.log, replacing the old one.
        File.WriteAllText(Path.Combine(log.Root,PressLog.Old),"older");
        using(var f=new FileStream(log.File,FileMode.Append))f.SetLength(PressLog.Roll);
        log.Write(at,"Alt no read released after 90 ms, reads at 125 ms");
        log.Flush();
        expect(new FileInfo(Path.Combine(log.Root,PressLog.Old)).Length==PressLog.Roll && File.ReadAllLines(log.File).Length==1,
            "at 1 MB the log rolls to presses.1.log and starts fresh");

        // Cost on the key path (queue) and on the background task (append), 200 presses.
        var quick=new PressLog(Path.Combine(root,"cost"));
        var queue=new Stopwatch();double worst=0;
        var all=Stopwatch.StartNew();
        for(int i=0;i<200;i++){
            var one=Stopwatch.StartNew();
            queue.Start();quick.Write(at.AddSeconds(i),"Alt read 187 ms slot amulet, item amulet, outcome Not saved, status Not saved, pending boots,ring2 crop 20261215-120412-218-alt");queue.Stop();
            worst=Math.Max(worst,one.Elapsed.TotalMilliseconds);
        }
        quick.Flush();all.Stop();
        long bytes=new FileInfo(quick.File).Length;
        Console.WriteLine("Press log: queue "+(queue.Elapsed.TotalMilliseconds/200).ToString("0.000")+" ms per press on the key path (worst "+worst.ToString("0.00")+
            "), written "+(all.Elapsed.TotalMilliseconds/200).ToString("0.00")+" ms per line on the background task, "+bytes/200+" bytes per line");
        expect(File.ReadAllLines(quick.File).Length==200,"200 presses, 200 lines");
        expect(queue.Elapsed.TotalMilliseconds/200<1,"queueing a line stays off the disk");

        // A folder that cannot be made: writes are dropped, nothing throws.
        string blocked=Path.Combine(root,"blocked");
        File.WriteAllText(blocked,"a file where the folder should be");
        var broken=new PressLog(blocked);
        broken.Write(at,"I read 1 ms");
        expect(broken.Flush(5000),"an unwritable log folder never throws or hangs");

        // The remembered tick.
        string reads=Path.Combine(root,"reads");
        expect(!SavedReads.Remembered(reads),"tick off until first ticked");
        new SavedReads(reads).Remember(true);
        expect(SavedReads.Remembered(reads),"a ticked box survives a restart");
        new SavedReads(reads).Remember(false);
        expect(!SavedReads.Remembered(reads),"an unticked box stays unticked after a restart");
        expect(new SavedReads(reads).Count()==0,"the setting file is never counted as a read");
    }

    sealed class Lines {
        readonly PressLog log;int seen;
        public Lines(PressLog log){this.log=log;}
        // Lines written since the last call, without the time stamp.
        public string[] New(){
            log.Flush();
            var all=File.Exists(log.File)?File.ReadAllLines(log.File):new string[0];
            var fresh=all.Skip(seen).Select(l=>l.Length>24?l.Substring(24):l).ToArray();
            seen=all.Length;
            return fresh;
        }
    }
    static void Presses(string root,Action<bool,string> expect){
        string profile=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        try{
            using(var scene=InventoryChecks.Scene())
            using(var blank=new Bitmap(scene.Width,scene.Height))
            using(var lens=new Lens(false,true,profile)){
                lens.TestPressLog(Path.Combine(root,"press"));
                lens.TestKeepReads(Path.Combine(root,"reads"),false);
                var lines=new Lines(lens.TestLog);
                Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
                Game.Fixture=scene;Game.Pointer=new Point(500,620);Game.Shots=0;
                Action tick=()=>lens.TestTick();
                Action finish=()=>{
                    var wait=Stopwatch.StartNew();
                    while(lens.Reading && wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                };
                Action<int> after=ms=>{Thread.Sleep(ms);tick();};
                tick();
                var got=lines.New();
                expect(got.Length==1 && got[0]=="game "+scene.Width+"x"+scene.Height,"game size line when the game is first found: "+string.Join(" | ",got));

                // I read, tick off: the line carries the answer and no crop.
                Game.InventoryDown=true;tick();Game.InventoryDown=false;tick();after(270);finish();
                got=lines.New();
                expect(Game.Shots==1 && got.Length==1 && got[0].StartsWith("I read ") && got[0].Contains(" ms status ") &&
                    got[0].Contains("slots checked") && got[0].Contains("pending ") && !got[0].Contains(" crop "),"I read logs its answer with the tick off: "+string.Join(" | ",got));

                // Alt over an empty spot: a read with its answer; holding writes nothing more.
                Game.Fixture=blank;tick();lines.New();
                Game.AltDown=true;tick();after(150);finish();
                for(int i=0;i<20;i++)after(15);
                Game.AltDown=false;tick();
                got=lines.New();
                expect(Game.Shots==2 && got.Length==1 && got[0].StartsWith("Alt read ") && got[0].Contains("status No readable gear"),
                    "a held Alt read writes exactly one line: "+string.Join(" | ",got));

                // Released before the delay.
                Game.AltDown=true;tick();Game.AltDown=false;tick();
                got=lines.New();
                expect(got.Length==1 && got[0].StartsWith("Alt no read released after ") && got[0].EndsWith("reads at 125 ms"),"released early: "+string.Join(" | ",got));

                // Pointer moved before the read.
                Game.AltDown=true;tick();Game.Pointer=new Point(900,620);tick();Game.AltDown=false;tick();
                got=lines.New();
                expect(got.Length==1 && got[0]=="Alt no read pointer moved 400 px before the read","pointer moved: "+string.Join(" | ",got));

                // Game loses focus before the read.
                Game.Pointer=new Point(500,620);
                Game.ShiftDown=true;tick();Game.Fixture=null;tick();Game.ShiftDown=false;tick();
                got=lines.New();
                expect(got.Length==1 && got[0]=="Shift no read game lost focus","focus lost: "+string.Join(" | ",got));

                // Key already down when the game comes to the front: one line, however long it is held.
                Game.AltDown=true;tick();tick();Game.Fixture=blank;
                for(int i=0;i<10;i++)after(15);
                Game.AltDown=false;tick();
                got=lines.New();
                expect(got.Length==1 && got[0]=="Alt no read key already down when the game came to the front" && Game.Shots==2,
                    "held key at focus logs once: "+string.Join(" | ",got));

                // Turned off in the tray.
                lens.TestAltEnabled(false);tick();Game.AltDown=true;tick();after(150);Game.AltDown=false;tick();lens.TestAltEnabled(true);tick();
                got=lines.New();
                expect(got.Length==1 && got[0]=="Alt no read Alt check turned off in the tray","off in the tray: "+string.Join(" | ",got));

                // A blocked chord with Alt logs; a game key alone (Space, Enter) never does.
                Game.OtherKey=true;tick();Game.OtherKey=false;tick();
                expect(lines.New().Length==0,"keys other than I, Alt and Shift are never logged");
                Game.OtherKey=true;Game.AltDown=true;tick();Game.AltDown=false;Game.OtherKey=false;tick();
                got=lines.New();
                expect(got.Length==1 && got[0].StartsWith("Blocked no read blocked chord"),"blocked chord: "+string.Join(" | ",got));

                // Paused: one line per press, no capture.
                lens.TestPause(true);
                for(int n=0;n<2;n++){Game.AltDown=true;tick();after(150);tick();Game.AltDown=false;tick();}
                lens.TestPause(false);tick();
                got=lines.New();
                expect(got.Length==2 && got.All(l=>l=="Alt no read paused in the tray") && Game.Shots==2,"paused: "+string.Join(" | ",got));

                // Shift+Alt after a Shift press that had not read yet.
                Game.ShiftDown=true;tick();Game.AltDown=true;tick();Game.ShiftDown=Game.AltDown=false;tick();
                got=lines.New();
                expect(got.Length==2 && got[0]=="Shift no read second key added, Shift+Alt reads instead" && got[1].StartsWith("Shift+Alt no read released after "),
                    "chord: "+string.Join(" | ",got));

                // A read dropped while it runs: I is read, then Alt arrives before the result is shown.
                Game.Fixture=scene;tick();lines.New();
                int shots=Game.Shots;
                Game.InventoryDown=true;tick();Game.InventoryDown=false;tick();after(270);
                bool running=lens.Reading;
                Game.AltDown=true;tick();Game.AltDown=false;tick();finish();
                got=lines.New();
                if(running)expect(Game.Shots==shots+1 && got.Any(l=>l.StartsWith("I read dropped, another key was pressed first, after ")),
                    "dropped read: "+string.Join(" | ",got));
                else Console.WriteLine("Press log: I read finished inside the tick, dropped-read check skipped");

                // Tick on: the line names the crop folder the read was saved to.
                lens.TestKeepReads(Path.Combine(root,"reads"),true);
                Game.Fixture=blank;tick();lines.New();
                Game.AltDown=true;tick();after(150);finish();Game.AltDown=false;tick();
                lens.TestReads.Flush();
                got=lines.New();
                var folder=Directory.GetDirectories(lens.TestReads.Root).Select(Path.GetFileName).SingleOrDefault();
                expect(got.Length==1 && folder!=null && got[0].EndsWith(" crop "+folder),"tick on names the saved crop folder: "+string.Join(" | ",got)+" / "+folder);

                // The exit line's press count is every press line this run wrote.
                lens.TestLog.Flush();
                int pressLines=File.ReadAllLines(lens.TestLog.File).Select(l=>l.Length>24?l.Substring(24):l)
                    .Count(l=>new[]{"I ","Alt ","Shift ","Shift+Alt ","Blocked "}.Any(k=>l.StartsWith(k)) && !l.StartsWith("Shift character "));
                expect(lens.session.Presses==pressLines && lens.session.Read>=3 && lens.session.Read<lens.session.Presses,
                    "exit line counts every press line: "+Lens.ExitLine(lens.session)+" / "+pressLines+" lines");

                // An unwritable log folder never breaks a read.
                string blocked=Path.Combine(root,"blocked-log");
                File.WriteAllText(blocked,"x");
                lens.TestPressLog(blocked);
                shots=Game.Shots;
                Game.AltDown=true;tick();after(150);finish();Game.AltDown=false;tick();
                expect(Game.Shots==shots+1 && lens.TestLog.Flush(5000) && lens.TestStatus=="Alt to check  /  Shift to compare","a read works when the log cannot be written");
                Game.Fixture=null;
            }
        }finally{
            Game.Mock=false;Game.Fixture=null;
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            foreach(var ext in new[]{"tsv","gear","gear.lock"}){var f=Path.ChangeExtension(profile,ext);if(File.Exists(f))File.Delete(f);}
        }
    }
}
