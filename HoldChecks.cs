using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    // Drive the actual timer path on synthetic frames without touching the system cursor.
    static void MotionChecks(){
        using(var frame=Sample())
        using(var lens=new Lens(false,true)){
            Game.Fixture=frame;
            Game.Pointer=new Point(1210,864);
            Game.Shots=0;
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading&&wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                Expect(!lens.Reading,"OCR finished");
            };
            lens.TestTick();Thread.Sleep(135);lens.TestTick();finish();
            Expect(Game.Shots==0,"no screen read without a manual keypress");
            Action<bool> alt=held=>{Game.AltDown=held;lens.TestTick();};
            Action settle=()=>{Thread.Sleep(155);lens.TestTick();};
            alt(true);alt(false);settle();
            Expect(Game.Shots==0,"a short Alt tap never captures");
            alt(true);
            Expect(Game.Shots==0,"wait for the advanced tooltip to draw");
            settle();finish();
            Expect(lens.Showing && Game.Shots==1,"Alt hold checks one item");
            for(int i=0;i<20;i++)alt(true);
            Expect(lens.Showing && Game.Shots==1,"no periodic reread while Alt is held");
            var first=lens.TestItem;
            alt(false);
            Expect(!lens.Showing && first!=null && first==lens.TestItem,"release clears marks but keeps last checked item");
            // Hold OCR so Alt is released while recognition is running. The
            // same frame's cached read can otherwise finish inside the tick.
            using(var hold=new ManualResetEventSlim(false)){
                Reader.TestHold=hold;
                try{
                    alt(true);settle();
                    Expect(lens.Reading && Game.Shots==2,"recognition running at Alt release");
                    alt(false);
                }finally{Reader.TestHold=null;hold.Set();}
                finish();
            }
            Expect(!lens.Showing && Game.Shots==2 && lens.TestItem==first,"release during recognition discards late result");
            alt(true);settle();finish();lens.TestExpire();settle();
            Expect(!lens.Showing && Game.Shots==3,"Alt timeout never rearms");
            alt(false);alt(true);settle();Game.Fixture=null;lens.TestTick();finish();
            Game.Fixture=frame;alt(true);settle();
            Expect(!lens.Showing && Game.Shots==4,"Alt held across focus loss");
            alt(false);alt(true);settle();Game.Pointer=new Point(1240,910);lens.TestTick();finish();settle();
            Expect(!lens.Showing && Game.Shots==5,"discard delayed result after motion");
            alt(false);alt(true);Game.Pointer=new Point(1210,864);settle();settle();
            Expect(!lens.Showing && Game.Shots==5,"motion cancels pending Alt check");
            alt(false);alt(true);Game.ShiftDown=true;lens.TestTick();Game.ShiftDown=false;settle();
            Expect(Game.Shots==5,"Alt and Shift cannot turn into a separate check");
            alt(false);Game.OtherKey=true;alt(true);Game.OtherKey=false;settle();
            Expect(Game.Shots==5,"ignore shortcut chords until release");
            alt(false);alt(true);lens.TestPause(true);settle();lens.TestPause(false);settle();settle();
            Expect(Game.Shots==5,"unpausing while held cannot capture");
            lens.TestAltEnabled(false);alt(false);alt(true);settle();
            Expect(Game.Shots==5,"Alt disabled");
            lens.TestAltEnabled(true);alt(false);
            using(var blank=new Bitmap(frame.Width,frame.Height)){
                Game.Fixture=blank;alt(true);settle();finish();
                Thread.Sleep(450);lens.TestTick();finish();
                Expect(!lens.Showing && Game.Shots==6,"blank screen never retries");
            }
            Game.Fixture=frame;alt(false);
            Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(180);lens.TestTick();finish();
            Expect(Game.Shots==7 && !lens.Showing,"one Shift press reads once, single tooltip is insufficient");
            Game.ShiftDown=false;lens.TestTick();
            var lastAlt=lens.TestItem;
            using(var pair=Pair()){
                Game.Fixture=pair;Game.Pointer=new Point(1550,636);
                Action<bool> shift=held=>{Game.ShiftDown=held;lens.TestTick();};
                shift(true);settle();
                Expect(Game.Shots==7,"ignore Shift already held when activated");
                shift(false);shift(true);shift(false);settle();
                Expect(Game.Shots==7,"short tap cancelled before capture");
                shift(true);Game.Pointer=new Point(1590,636);settle();settle();
                Expect(Game.Shots==7,"motion cancels pending capture without rearming");
                var totals=Requirements.Parse(new[]{"Level 80, 100 Dex, 90 Int, 70 Str"});
                lens.TestBuild.ConfirmedStats=totals;
                shift(false);shift(true);settle();finish();
                Expect(lens.TestBuild.ConfirmedStats==null,"Shift consumes entered totals");
                for(int i=0;i<15;i++)shift(true);
                Expect(lens.Showing && Game.Shots==8,"one hold reads both cards once");
                var boots=lens.TestBuild.Saved("boots");
                Expect(boots!=null && boots.Get("Life")=="63" && boots.Get("Move speed")=="20%","Shift remembers only the marked equipped boots");
                shift(false);
                Expect(!lens.Showing,"release hides comparison");
                lens.TestBuild.Forget("boots");
                shift(true);settle();shift(false);finish();
                Expect(!lens.Showing && Game.Shots==9,"release during OCR discards result");
                shift(true);settle();Game.Fixture=null;lens.TestTick();finish();
                Game.Fixture=pair;settle();settle();
                Expect(!lens.Showing && Game.Shots==10,"focus loss cancels without rearming");
                Expect(lens.TestBuild.Saved("boots")==null,"release and focus loss discard pending gear updates");
                shift(false);shift(true);settle();finish();lens.TestExpire();settle();
                Expect(!lens.Showing && Game.Shots==11,"timeout cannot repeat while held");
                lens.TestShiftEnabled(false);shift(false);shift(true);settle();
                Expect(!lens.Showing && Game.Shots==11,"Shift disabled");
                lens.TestShiftEnabled(true);
                using(var swapped=Boots(true,20,false,true)){
                    Game.Fixture=swapped;
                    shift(false);shift(true);settle();finish();
                    var current=lens.TestBuild.Saved("boots");
                    Expect(lens.Showing && Game.Shots==12 && current!=null && current.Get("Life")=="105" &&
                        current.Get("Move speed")=="30%" && lens.TestItem==lastAlt,"next Shift refreshes a right-side swap without replacing the last Alt card");
                    Game.Fixture=pair;
                    shift(false);shift(true);settle();lens.TestTracking(false);finish();
                    Expect(Game.Shots==13 && lens.TestBuild.Saved("boots")==null,"turning off tracking drops pending and previous observations");
                    shift(false);shift(true);settle();finish();
                    Expect(Game.Shots==14 && lens.Showing && lens.TestBuild.Saved("boots")==null,"comparison remains available without tracking");
                }
                shift(false);
                Action detail=()=>{Thread.Sleep(215);lens.TestTick();finish();};
                lens.TestBuild.ConfirmedStats=totals;
                shift(true);alt(true);detail();detail();
                Expect(lens.TestBuild.ConfirmedStats==null,"Shift + Alt consumes entered totals with tracking off");
                Expect(lens.Showing && Game.Shots==15,"Shift then Alt reads one detailed comparison");
                alt(false);detail();
                Expect(!lens.Showing && Game.Shots==15,"releasing Alt never starts Shift");
                shift(false);alt(true);shift(true);detail();
                Expect(lens.Showing && Game.Shots==16,"Alt then Shift reads the pair");
                shift(false);detail();alt(false);
                Expect(!lens.Showing && Game.Shots==16,"releasing Shift never starts Alt");
                Action<bool> click=down=>{Game.ClickDown=down;lens.TestTick();};
                Action release=()=>{Game.AltDown=false;shift(false);};
                Game.AltDown=true;shift(true);click(true);click(false);detail();
                Expect(!lens.Showing && Game.Shots==16,"native click cancels pending pair");
                release();Game.AltDown=true;Game.ShiftDown=true;Game.ClickDown=true;lens.TestPulse();
                Game.ClickDown=false;lens.TestPulse();detail();
                Expect(!lens.Showing && Game.Shots==16,"a sampled price click blocks capture even with tracking off");
                release();Game.AltDown=true;shift(true);detail();
                Expect(lens.Showing && Game.Shots==17,"simultaneous modifiers");
                click(true);click(false);detail();
                Expect(!lens.Showing && Game.Shots==17,"price check clears detail until both keys released");
                release();Game.AltDown=true;shift(true);Thread.Sleep(215);lens.TestTick();
                click(true);finish();click(false);detail();
                Expect(!lens.Showing && Game.Shots==18,"click invalidates OCR result");
                lens.TestShiftEnabled(false);release();alt(true);shift(true);detail();
                lens.TestShiftEnabled(true);lens.TestAltEnabled(false);release();shift(true);alt(true);detail();
                Expect(!lens.Showing && Game.Shots==18,"detail respects both opt outs");
                lens.TestAltEnabled(true);release();shift(true);settle();finish();alt(true);
                Expect(!lens.Showing && Game.Shots==19,"second press clears existing Shift immediately");
                detail();
                Expect(lens.Showing && Game.Shots==20,"one fresh comparison after the second press");
                release();
            }
            Game.Mock=false;Game.Fixture=null;
        }
    }
    // First press after the game comes to the front (audit 4, B1). Mock
    // game, no OCR: Game.Shots counts the one screen crop a press may take.
    public static void FocusChecks(Action<bool,string> expect){
        using(var frame=new Bitmap(1800,1369))
        using(var lens=new Lens(false,true)){
            Game.Fixture=null;Game.Pointer=new Point(900,700);
            Game.AltDown=Game.ShiftDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Game.Shots=0;
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading&&wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
            };
            // Hold Alt past its delay on timer pulses, then release.
            Func<int> hold=()=>{
                int before=Game.Shots;
                lens.TestPulse();Thread.Sleep(80);lens.TestPulse();Thread.Sleep(80);lens.TestPulse();finish();
                Game.AltDown=false;lens.TestPulse();
                return Game.Shots-before;
            };
            Action away=()=>{Game.Fixture=null;Game.AltDown=false;lens.TestTick();Thread.Sleep(70);};
            // Timer only (main before this fix): the first look after focus
            // already sees Alt down, so the press never arms.
            away();
            Game.Fixture=frame;Game.AltDown=true;
            expect(hold()==0,"timer only: Alt pressed before the first look after focus is lost");
            // Foreground event: Windows says the game came to the front, one
            // tick runs at once with Alt still up, and Alt 5 ms later reads.
            away();
            Game.Fixture=frame;lens.TestFocus();
            Thread.Sleep(5);Game.AltDown=true;
            expect(hold()==1,"focus event: Alt pressed 5 ms after focus reads once");
            away();
            Game.Fixture=frame;lens.TestFocus();
            Thread.Sleep(5);Game.InventoryDown=true;
            lens.TestPulse();Thread.Sleep(220);lens.TestPulse();finish();
            Game.InventoryDown=false;lens.TestPulse();finish();
            expect(Game.Shots==2,"focus event: I tapped 5 ms after focus reads once");
            // A key held across the focus change (Alt from Alt+Tab) never reads.
            away();
            Game.AltDown=true;Game.Fixture=frame;lens.TestFocus();
            expect(hold()==0,"Alt held across the focus change never reads");
            // Game in front, pointer outside it: look every pulse, 15 ms.
            away();
            Game.Fixture=frame;Game.Pointer=new Point(1900,700);
            lens.TestFocus();
            expect(lens.TestInterval==15,"game in front, pointer outside: 15 ms pulses "+lens.TestInterval);
            Game.Pointer=new Point(900,700);lens.TestPulse();
            Game.AltDown=true;
            expect(hold()==1,"Alt pressed right after the pointer comes back in reads once");
            Game.Fixture=null;lens.TestTick();Thread.Sleep(70);lens.TestPulse();
            expect(lens.TestInterval==65,"no game in front: back to 65 ms "+lens.TestInterval);
            Game.Fixture=null;Game.AltDown=false;
        }
    }
    static void NativeMotion(){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        using(var scene=Sample())
        using(var f=new Form{Text="FrostLens • Motion check",ClientSize=new Size(716,560),StartPosition=FormStartPosition.CenterScreen})
        using(var marks=new Marks())
        using(var lens=new Lens(false,true))
        using(var timer=new System.Windows.Forms.Timer{Interval=65}){
            Game.Fixture=scene;Game.Pointer=new Point(1210,864);
            var origin=new Point(833,263);
            var rc=Detect.Find(scene,Game.Pointer,scene.Height);
            var starter=Build.Defaults()[0];
            var item=WornReader.Read(scene,rc,new Model(),starter).Result;
            int shown=0;
            bool prior=false;
            f.Paint+=(s,e)=>e.Graphics.DrawImageUnscaled(scene,-origin.X,-origin.Y);
            f.MouseMove+=(s,e)=>Game.Pointer=new Point(origin.X+e.X,origin.Y+e.Y);
            f.MouseClick+=(s,e)=>{
                Game.Pointer=new Point(origin.X+e.X,origin.Y+e.Y);
                f.Text="FrostLens • Motion check   /   "+e.X+", "+e.Y+"   /   display "+shown;
            };
            timer.Tick+=(s,e)=>{
                Game.AltDown=(Control.ModifierKeys & Keys.Alt)!=0;
                lens.TestTick();
                var stamp=lens.Showing;
                if(stamp==prior)return;
                prior=stamp;
                if(!stamp){marks.Hide();return;}
                shown++;
                var bounds=rc;
                bounds.Offset(f.PointToScreen(Point.Empty));bounds.Offset(-origin.X,-origin.Y);
                using(var card=scene.Clone(rc,PixelFormat.Format32bppArgb))
                    marks.Present(item,card,bounds,new Rectangle(bounds.Left,bounds.Top-180,1800,1369),Point.Empty,starter);
            };
            timer.Start();f.ShowDialog();timer.Stop();Game.Mock=false;
        }
    }
}
