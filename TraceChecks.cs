using System;
using System.Drawing;
using System.IO;
using System.Linq;

// The --check-hover trace on the mock game: one line per change, the reason
// FrostLens waits, the keys it sees, an open dialog, and its own file.
static class TraceChecks {
    public static void Run(Action<bool,string> expect){
        var sink=new StringWriter();
        Func<string[]> lines=()=>sink.ToString().Split(new[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries);
        Func<string,bool> lastIs=text=>lines().Last().EndsWith("   "+text,StringComparison.Ordinal);
        using(var frame=new Bitmap(1800,1369))
        using(var lens=new Lens(false,true)){
            Game.Fixture=null;Game.Pointer=new Point(900,700);
            Game.AltDown=Game.ShiftDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Game.Shots=0;
            lens.TestTrace(sink);
            var start=lines();
            expect(start.Length==2 && start[0].Contains("Ready, build ") && start[1].Contains("   Start: session ") &&
                start[1].Contains("input desktop") && start[1].Contains("per-monitor DPI set"),"trace opens with build and process context");
            lens.TestTick();
            expect(lastIs("Waiting: no game window"),"trace names why it waits");
            int count=lines().Length;
            for(int i=0;i<5;i++)lens.TestTick();
            expect(lines().Length==count,"no repeat line while nothing changes");
            Game.Fixture=frame;lens.TestTick();
            expect(lastIs("Game found 1800x1369 (timer)"),"trace says when the game is found, and that the timer found it");
            Game.AltDown=true;lens.TestTick();
            expect(lastIs("Key Alt"),"trace shows a held key");
            lens.TestTick();
            Game.AltDown=false;lens.TestTick();
            expect(lastIs("Keys up") && lines().Length==count+3,"one line per press and release");
            Game.OtherKey=true;Game.AltDown=true;lens.TestTick();
            expect(lastIs(HoverTrace.Key(Hold.Blocked)),"trace shows a blocked chord");
            Game.OtherKey=false;Game.AltDown=false;lens.TestTick();
            Game.Pointer=new Point(1900,700);lens.TestTick();
            expect(lastIs("Waiting: pointer outside game"),"trace says the pointer left the game");
            Game.Pointer=new Point(900,700);lens.TestTick();
            expect(lastIs("Game found 1800x1369 (timer)"),"trace says when the game is back");
            lens.TestDialog(true);
            Game.AltDown=true;lens.TestTick();
            expect(lastIs("Dialog open (build picker or a tray dialog), keys ignored"),"trace says a dialog blocks keys");
            lens.TestTick();
            expect(lastIs("Dialog open (build picker or a tray dialog), keys ignored"),"no key line while a dialog is open");
            lens.TestDialog(false);Game.AltDown=false;lens.TestTick();
            expect(lastIs("Dialog closed"),"trace says the dialog closed");
            expect(Game.Shots==0,"tracing never captures the screen");
            Game.Fixture=null;lens.TestTick();
            Game.Fixture=frame;lens.TestFocus();
            expect(lastIs("Game found 1800x1369 (focus event)"),"trace says the foreground event found the game");
            Game.Fixture=null;
        }
        Window(expect);
        // Without the switch the same ticks run with no trace at all.
        using(var frame=new Bitmap(1800,1369))
        using(var quiet=new Lens(false,true)){
            Game.Fixture=null;quiet.TestTick();Game.Fixture=frame;Game.AltDown=true;quiet.TestTick();Game.AltDown=false;quiet.TestTick();
            Game.Fixture=null;
        }
        string folder=Path.Combine(Path.GetTempPath(),"frostlens-trace-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(folder,"check-hover.txt");
        try{
            using(var file=HoverTrace.Open(path)){
                file.Write(5,"first");
                using(var reader=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))
                    expect(reader.ReadToEnd()=="5 ms   first"+Environment.NewLine,"trace file is readable while FrostLens runs");
                HoverTrace.Append(path,"second start");
                file.Write(9,"third");
            }
            var text=File.ReadAllLines(path);
            expect(text.Length==3 && text[1]=="second start","a second start adds one line to the running trace");
            using(var again=HoverTrace.Open(path))again.Write(1,"new");
            expect(File.ReadAllLines(path).Length==1,"each start replaces the old trace");
        }finally{try{Directory.Delete(folder,true);}catch(IOException){}}
    }
    // The trace window counts from the first "Game found", caps at 60
    // minutes after start and ends with one CPU, tick and gap line. Holds
    // write their longest gap between key looks.
    static void Window(Action<bool,string> expect){
        Func<StringWriter,string[]> lines=w=>w.ToString().Split(new[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries);
        using(var frame=new Bitmap(1800,1369)){
            var sink=new StringWriter();
            using(var lens=new Lens(false,true)){
                Game.Fixture=null;Game.Pointer=new Point(900,700);Game.AltDown=false;Game.Shots=0;
                lens.TestTrace(sink);
                // Loading in: 15 minutes with no game still traces.
                lens.TestClock(15*60000);lens.TestTick();
                expect(!lines(sink).Any(l=>l.Contains("Trace ended")),"the 10 minutes wait for the first Game found");
                Game.Fixture=frame;lens.TestTick();
                Game.AltDown=true;lens.TestPulse();
                System.Threading.Thread.Sleep(40);lens.TestPulse();
                Game.AltDown=false;lens.TestPulse();
                var hold=lines(sink).LastOrDefault(l=>l.Contains("   Hold Alt longest gap "));
                long gap=hold==null?-1:long.Parse(hold.Split(new[]{"longest gap "},StringSplitOptions.None)[1].Split(' ')[0]);
                expect(gap>=40 && gap<2000,"a hold writes its longest gap between key looks "+hold);
                lens.TestClock(15*60000+9*60000);lens.TestTick();
                expect(!lines(sink).Any(l=>l.Contains("Trace ended")),"still tracing 9 minutes after the game was found");
                lens.TestClock(15*60000+10*60000);lens.TestTick();
                var end=lines(sink).Last();
                expect(end.Contains("Trace ended (10 minutes after the game was found): process CPU ") && end.Contains(" ticks ") &&
                    end.Contains("longest gap in a hold "+gap+" ms"),"the trace ends with CPU, ticks and longest gap "+end);
                int count=lines(sink).Length;
                Game.AltDown=true;lens.TestTick();Game.AltDown=false;lens.TestTick();lens.TestEndTrace();
                expect(lines(sink).Length==count,"nothing is written after the trace ended");
                Game.Fixture=null;
            }
            var capped=new StringWriter();
            using(var lens=new Lens(false,true)){
                Game.Fixture=null;
                lens.TestTrace(capped);
                lens.TestClock(60*60000);lens.TestTick();
                expect(lines(capped).Last().Contains("Trace ended (60 minutes after start)"),"no game for an hour: the trace stops");
            }
            var exited=new StringWriter();
            using(var lens=new Lens(false,true)){
                Game.Fixture=null;
                lens.TestTrace(exited);lens.TestTick();lens.TestEndTrace();
                expect(lines(exited).Last().Contains("Trace ended (FrostLens exited)"),"exit writes the last line");
            }
        }
    }
}
