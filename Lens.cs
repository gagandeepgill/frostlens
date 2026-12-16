using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

partial class Lens : ApplicationContext {
    readonly Marks marks=new Marks();
    Item latest;
    bool inline=true,details,guessSide=true;
    bool altEnabled=true,shiftEnabled=true,trackEquipped=true,inventoryKey=true,armed;
    Hold current;
    long captureAt;
    const int AltDelayMs=125,ShiftDelayMs=110,DetailDelayMs=165,InventoryDelayMs=200;
    readonly PanelView panel=new PanelView();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Model model=new Model();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=65};
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly ToolStripMenuItem status=new ToolStripMenuItem("Waiting for Path of Exile 2"){Enabled=false};
    bool paused,busy,closing,choosing;
    readonly EventWaitHandle request=new EventWaitHandle(false, EventResetMode.AutoReset,@"Local\FrostLensPicker");
    // "FrostLens.exe --exit" sets this. Checked in the existing tick, no new timer.
    internal const string ExitName=@"Local\FrostLensExit",RunningName=@"Local\FrostLensIceShot";
    readonly EventWaitHandle exitAsk=new EventWaitHandle(false,EventResetMode.AutoReset,ExitName);
    // An exit asked while a FrostLens dialog is open waits for the dialog to close.
    bool exitPending;
    CloseWindow closeWindow;
    long previewUntil,expires;
    Point anchor;
    Rectangle holdArea,travel;
    int version;
    // A Shift or Alt hold cancelled by moving while the key stays down. The
    // next check needs a fresh press, so say so once the pointer rests on an
    // item. Alt speaks only if that hold already showed a result (shownAt is
    // the version of the hold that did), so Alt held for ground labels never does.
    Hold slidKey;
    int shownAt=-1;
    // The game is the foreground window, wherever the pointer is.
    bool gameFront;
    Point slidFrom,restAt;
    long restSince,hintUntil;
    HoverTrace trace;
    // The trace runs 10 minutes from the first "Game found" (loading in can
    // take a while), 60 minutes after start at the latest, then writes one
    // last line with this process's CPU time, tick count and longest gap.
    bool Tracing{get{return trace!=null && !traceEnded;}}
    bool traceEnded,fromFocus;
    long traceFrom=-1,lastPulse=-1,holdGap,longestGap,ticks,clockShift;
    Hold gapHold;
    internal const long TraceMs=10*60000,TraceCapMs=60*60000;
    void TraceWindow(){
        if(!Tracing)return;
        long now=time.ElapsedMilliseconds+clockShift;
        if(now>=TraceCapMs)EndTrace("60 minutes after start");
        else if(traceFrom>=0 && now-traceFrom>=TraceMs)EndTrace("10 minutes after the game was found");
    }
    void EndTrace(string why){
        if(!Tracing)return;
        long cpu=-1;
        try{using(var self=Process.GetCurrentProcess())cpu=(long)self.TotalProcessorTime.TotalMilliseconds;}catch(Exception){}
        TraceHover("Trace ended ("+why+"): process CPU "+cpu+" ms, ticks "+ticks+", longest gap in a hold "+longestGap+" ms");
        traceEnded=true;
    }
    // Gaps between timer pulses while a key is held. Pulses are 15 ms apart
    // in game, so a long gap means the UI thread stalled (screen copy, overlay).
    void TraceGap(long now){
        if(!Tracing)return;
        if(current!=Hold.None && lastPulse>=0)holdGap=Math.Max(holdGap,now-lastPulse);
        lastPulse=now;
    }
    void TraceHoldEnd(){
        if(!Tracing)return;
        if(gapHold!=Hold.None && current!=gapHold){
            TraceHover("Hold "+gapHold+" longest gap "+holdGap+" ms");
            longestGap=Math.Max(longestGap,holdGap);
            holdGap=0;
        }
        gapHold=current;
    }
    void TraceHover(string state){
        if(Tracing)trace.Write(time.ElapsedMilliseconds,state);
    }
    // One line when a topic changes, never one per tick.
    void TraceChange(string topic,string state){
        if(Tracing)trace.Change(time.ElapsedMilliseconds,topic,state);
    }
    void StartTrace(HoverTrace sink,bool dpi){
        trace=sink;
        trace.Seed("key",HoverTrace.Key(Hold.None));
        trace.Seed("dialog","Dialog closed");
        TraceHover("Ready, build "+BuildInfo.Sha+", waiting for foreground game");
        TraceHover(HoverTrace.Context(dpi));
    }
    Rectangle lastGame;
    static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","profiles.tsv");

    readonly Profiles profiles;
    ToolStripMenuItem builds;
    readonly ToolStripMenuItem lastAlt=new ToolStripMenuItem{Enabled=false,Visible=false};
    readonly ToolStripMenuItem gearStatus=new ToolStripMenuItem{Enabled=false};
    void SaveGear(){
        bool failed=profiles.GearError;
        profiles.SaveGear();
        if(!failed && profiles.GearError)WarnSave();
        healthDirty=true;
        // An import or clear that dropped a link must not bring it back at the next start.
        SaveLinks();
    }
    void WarnSave(){
        // FrostLens's own refusal names the slot; a Windows failure keeps its wording.
        if(tray.Visible)tray.ShowBalloonTip(5000,"Gear not saved",profiles.GearProblem??"Windows could not update saved gear. Check the FrostLens tray menu.",ToolTipIcon.Warning);
    }
    [STAThread] static void Main(string[] args){
        if(args.Contains("--exit")){Environment.ExitCode=AskExit(10000);return;}
        bool dpi=Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        bool tracing=args.Contains("--check-hover");
        bool first;
        using(var mutex=new Mutex(true,RunningName,out first)){
            if(!first){
                if(tracing)HoverTrace.Append(HoverTrace.DefaultPath,"Second start with --check-hover ignored: FrostLens is already running. Exit it from the tray first.");
                // The running copy says it is already running. It opens no window,
                // which a borderless game would hide while keys stayed paused.
                EventWaitHandle other;
                if(EventWaitHandle.TryOpenExisting(@"Local\FrostLensPicker",out other))using(other){other.Set();}
                return;
            }
            try{
                if(!Reader.Ready){MessageBox.Show("English text recognition is unavailable. Install English OCR under Windows language options, then reopen FrostLens.","FrostLens");return;}
                var app=new Lens(args.Contains("--preview"));
                Application.ThreadException+=(s,e)=>app.Recover(e.Exception);
                if(tracing){
                    try{app.StartTrace(HoverTrace.Open(HoverTrace.DefaultPath),dpi);}
                    catch(IOException){}
                    catch(UnauthorizedAccessException){}
                }
                Application.Run(app);
            }catch(Exception ex){MessageBox.Show(ex.Message,"FrostLens could not start");}
        }
    }
    // "FrostLens.exe --exit": ask the running copy to take its tray Exit path
    // and wait for it. 0 closed, 1 still running (a FrostLens dialog is open:
    // it exits when that closes), 2 none running, 3 the running copy is older
    // than --exit (exit it from the tray). Never force-stops anything.
    internal static int AskExit(int waitMs){
        Mutex running;
        if(!Mutex.TryOpenExisting(RunningName,out running))return 2;
        running.Dispose();
        EventWaitHandle ask;
        if(!EventWaitHandle.TryOpenExisting(ExitName,out ask))return 3;
        using(ask)ask.Set();
        var watch=Stopwatch.StartNew();
        // A one-off wait in this short-lived process, not in the running app.
        while(watch.ElapsedMilliseconds<waitMs){
            Thread.Sleep(100);
            if(!Mutex.TryOpenExisting(RunningName,out running))return 0;
            running.Dispose();
        }
        return 1;
    }
#if TEST
    public Lens(bool preview,bool test,string testProfile=null){
        profiles=new Profiles(testProfile);
        Game.Mock=test;
        log=null;
    }
    public InventorySummary TestSummary {get;private set;}
    public Comparison TestComparison;
    public void TestInventoryKey(bool value){inventoryKey=value;Reset();}
    public Build TestBuild {get{return profiles.Selected;}}
    public bool Reading {get{return busy;}}
    public bool Showing {get;private set;}
    public string TestHint {get;private set;}
    public void TestClearHint(){TestHint=null;}
    public bool TestClicked {get{return clicked;}}
    public Item TestItem {get{return latest;}}
    public void TestAltEnabled(bool value){altEnabled=value;Reset();}
    public void TestPause(bool value){paused=value;Reset();}
    public void TestTracking(bool value){SetTracking(value);}
    public void TestShiftEnabled(bool value){shiftEnabled=value;Reset();}
    public void TestExpire(){expires=0;TestTick();}
    public void TestPulse(){Pulse(null,EventArgs.Empty);}
    public void TestFocus(){Foreground();}
    public void TestClock(long ms){clockShift=ms;}
    public void TestEndTrace(){EndTrace("FrostLens exited");}
    public int TestInterval {get{return timer.Interval;}}
    public void TestTick(){Tick(null,EventArgs.Empty);}
    public void TestTrace(System.IO.TextWriter sink){StartTrace(new HoverTrace(sink),true);}
    public void TestDialog(bool open){choosing=open;}
    public bool DialogOpen {get{return choosing;}}
    public string TestStatus {get{return status.Text;}}
    public string TestNotice {get;private set;}
    public void TestSecondStart(){askedAgain=true;}
    public int TestExits;
    public void TestAskExit(){RequestExit(false);}
    public void TestEndSession(){RequestExit(true);}
    public Func<Build> TestPick;
    public void TestChoose(){Choose();}
    public bool TestThrowOnce;
    public void TestRecover(Exception ex){Recover(ex);}
#endif
    public Lens(bool preview){
        profiles=new Profiles(config);
        foreach(var linked in profiles.All.Where(b=>b.PobPath!=null))CheckPob(linked);
        // Always on, whatever an older keep-reads.txt says (owner, 15 Dec 2026).
        reads.On=true;
        var menu=TrayMenu();
        tray.Icon=MakeIcon();tray.Text="FrostLens  •  Alt to check  /  Shift to compare";
        tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Choose();};
        // A normal close (taskkill without /F) or a Windows sign-out reaches
        // these windows, never a main form: make it the tray Exit.
        closeWindow=new CloseWindow(RequestExit);
        Glass.CloseAsked=()=>RequestExit(false);
        if(profiles.GearError)tray.ShowBalloonTip(5000,"Saved gear unavailable","The original profiles.gear file was kept. Changes are temporary.",ToolTipIcon.Warning);
        else tray.ShowBalloonTip(5000,"FrostLens","I checks inventory icons. Alt reads one item. Shift compares two. Shift + Alt shows details. Each press can capture one screen area, including while typing or closing inventory. Gear saves on this PC for each build. Turn checks off in the tray.",ToolTipIcon.Info);
        // Last run's exit line, read before this run writes its start line.
        if(log!=null)lastSession=Health.LastSession(log.File);
        RefreshHealth();
        LogStart();
        timer.Tick+=Pulse;
        timer.Start();
        // Look as soon as Windows says the front window changed, not up to a
        // timer period later. The timer stays as the fallback.
        Game.WatchFocus(Foreground);
        if(preview)Preview();
    }
    void SetTracking(bool enabled){
        Reset();
        trackEquipped=enabled;lastAlt.Visible=false;
        if(!enabled)foreach(var build in profiles.All)build.ClearTracked();
        SaveGear();
    }
    CancellationTokenSource simulation;
    PobSession pob;
    void ClosePob(){
        if(pob!=null){pob.Dispose();pob=null;}
    }
    // Ready before you press (owner, 16 Dec 2026, option A): when the game is
    // in front and the preset has a usable link, the helper starts once and
    // loads the character, so the first Shift after a break is answered in
    // about half a second. It stays until the game window closes (one
    // IsWindow call per tick while it runs), not five idle minutes as before.
    // About 300 MB while the game runs; no timer of its own.
    IntPtr pobGame;
    string warmed;
    void RefreshPob(){
        ClosePob();warmed=null;
    }
    // A newer save of the linked build is picked up without opening the tray:
    // each time the game comes back to the front (the owner saves in PoB, then
    // returns), one file-time call; the save is read again only when PoB wrote
    // it since. CheckPob closes the old helper and KeepPob warms the new one.
    readonly PobLink.Watch pobSave=new PobLink.Watch();
    bool pobFront;
    void SeeNewSave(bool front){
        if(choosing || closing)return;
        bool back=front && !pobFront;
        pobFront=front;
        var b=profiles.Selected;
        if(!back || b.Custom || b.PobPath==null || !pobSave.Changed(b.PobPath))return;
        string before=b.PobRevision;
        CheckPob(b);
        if(b.PobRevision==null)pobSave.Forget();
        if(before!=b.PobRevision)Log(DateTime.Now,"PoB save "+(b.PobRevision==null?"not usable":"picked up")+": "+Path.GetFileName(b.PobPath));
    }
    void KeepPob(bool front){
#if TEST
        if(Game.Mock)return;
#endif
        if(pob!=null && simulation==null && pobGame!=IntPtr.Zero && !Game.Open(pobGame)){
            ClosePob();warmed=null;pobGame=IntPtr.Zero;
            Log(DateTime.Now,"character helper closed with the game");
            return;
        }
        if(!front || paused || !shiftEnabled || closing || choosing)return;
        pobGame=Game.Window;
        var b=profiles.Selected;
        if(b.Custom || b.PobPath==null || b.PobRevision==null)return;
        if(pob!=null && pob.Path==b.PobPath && pob.Revision==b.PobRevision)return;
        string key=b.PobPath+"\n"+b.PobRevision;
        if(warmed==key)return;
        warmed=key;
        ClosePob();
        var session=pob=new PobSession(b.PobPath,b.PobRevision);
        var at=DateTime.Now;
        // The answer goes back to the UI thread for the tray health line.
        var ui=SynchronizationContext.Current;
        Task.Run(()=>{try{return session.Warm();}catch(Exception){return null;}}).ContinueWith(t=>{
            Log(at,"character helper "+(t.Result=="ready"?"ready":"not ready, "+PobJudge.Kind(t.Result))+" after "+
                (int)(DateTime.Now-at).TotalMilliseconds+" ms");
            if(ui!=null)ui.Post(_=>Warmed(session,key,t.Result),null);
        },TaskScheduler.Default);
    }
    // Only a linked swap needs
    // more time, and a late result must never revive an expired hold.
    internal static long SwapDeadline(long expires,long now,ShiftChecklist check){
        return check.SwapRequest!=null && now<expires?expires+12000:expires;
    }
    void DrawPair(Comparison pair,Rectangle box){
        using(var layer=pair.Render(box.Size))marks.ShowLayer(layer,box.Location);
    }
    // Give an exact repeat one frame to return before painting a pending label.
    // A slower calculation must not block the ordinary verdict.
    internal static async Task<string> FirstFrame(Task<string> answer,Action pending,CancellationToken token){
        if(!answer.IsCompleted)await Task.WhenAny(answer,Task.Delay(16));
        if(!token.IsCancellationRequested && !answer.IsCompleted)pending();
        return await answer;
    }
    async void Simulate(Comparison pair,Build active,Rectangle box,int revision,Hold held,SavedReads.Read read){
        var request=pair.Checklist.SwapRequest;
        if(request==null)return;
        var path=active.PobPath;
        var hash=active.PobRevision;
        if(path==null || hash==null)return;
        bool plain=pair.Checklist.Plain;
        DateTime asked=DateTime.Now;
        if(pob==null || pob.Path!=path || pob.Revision!=hash){
            ClosePob();
            pob=new PobSession(path,hash);
        }
        var session=pob;
        using(var source=new CancellationTokenSource()){
            simulation=source;
            string result="PoB unavailable · Check saved build";
            try{
                // Plain Shift: letting go drops the answer but not the helper,
                // so a quick tap never kills a helper that is still starting.
                var stop=plain?CancellationToken.None:source.Token;
                var answer=Task.Run(()=>session.Run(request,stop));
                result=await FirstFrame(answer,()=>{
                    if(session!=pob || !Valid(revision,held) || active!=profiles.Selected ||
                        path!=active.PobPath || hash!=active.PobRevision)return;
                    try{DrawPair(pair,box);}catch(Exception){Reset();}
                },source.Token);
                // The helper answered after all: the tray stops saying it did not start.
                if(helperFailed!=null && session==pob && PobJudge.Parse(result)!=null){helperFailed=null;healthDirty=true;}
            }catch(Exception){/* Keep the visible gear comparison on engine failure. */}
            finally{if(simulation==source)simulation=null;}
            if(source.IsCancellationRequested || session!=pob || !Valid(revision,held) ||
                active!=profiles.Selected || path!=active.PobPath || hash!=active.PobRevision){
                // Plain Shift: the comparison closed first, so the answer is not
                // shown. Say when it came, so a slow helper reports itself.
                if(plain){
                    string shown="not shown, the comparison closed first, "+PobJudge.Kind(result);
                    Log(asked,"Shift character "+shown+" after "+(int)(DateTime.Now-asked).TotalMilliseconds+" ms");
                    CharacterMissed(read,shown);
                }
                return;
            }
            expires=Math.Min(expires,time.ElapsedMilliseconds+8000);
            if(plain){
                // The banner names the character's level, class and save age.
                string character=null;
                try{character=PobJudge.Character(PobLink.Describe(path),DateTime.UtcNow);}catch(Exception){}
                string outcome=pair.Judge(result,character);
                if(outcome!=null){
                    Log(asked,"Shift character "+outcome+" after "+(int)(DateTime.Now-asked).TotalMilliseconds+" ms");
                    CharacterMissed(read,outcome);
                }
            }else pair.Checklist.Simulation=result;
            try{DrawPair(pair,box);}
            catch(Exception){Reset();}
        }
    }
    void HideAll(){
#if TEST
        Showing=false;TestSummary=null;
#endif
        marks.Hide();panel.Hide();
    }
    // over: when nothing fits beside the cards, sit by the pointer over them
    // rather than say nothing (the read built nothing else to show).
    void ShowHint(string text,Rectangle near,bool over=false){
        hintUntil=time.ElapsedMilliseconds+ShiftHint.ShowMs;
#if TEST
        TestHint=text;
        if(Game.Mock)return;
#endif
        using(var layer=ShiftHint.Render(text,lastGame.Height)){
            var box=ShiftHint.Place(lastGame,near,Game.Mouse,layer.Size);
            if(box.IsEmpty && over){
                var p=Game.Mouse;
                box=ShiftHint.Place(lastGame,Rectangle.Inflate(new Rectangle(p,new Size(1,1)),lastGame.Height/50,lastGame.Height/50),p,layer.Size);
            }
            if(box.IsEmpty){hintUntil=0;return;}
            marks.ShowLayer(layer,box.Location);
        }
    }
    // A second start of the exe. Keys keep working and no window opens.
    bool askedAgain;
    void AlreadyRunning(){
        const string title="FrostLens is already running",text="Keys still work. Click the snowflake in the tray for the gear guide.";
#if TEST
        TestNotice=title;
#endif
        if(Tracing)TraceHover("Second start: already running, no window opened");
        if(tray.Visible)tray.ShowBalloonTip(5000,title,text,ToolTipIcon.Info);
    }
    // Any error that escapes a tick or a tray item. No .NET error box, which
    // could sit behind the game: drop the hold, say so and keep reading keys.
    // An open dialog keeps its own flag; each one clears it in finally.
    void Recover(Exception ex){
        if(closing)return;
        try{
            Reset();
            if(Tracing)TraceChange("error","Check failed: "+ex.GetType().Name);
            failedUntil=0;Status("Check failed, press again");
            failedUntil=time.ElapsedMilliseconds+5000;
        }catch(Exception){}
    }
    void Reset(){NotRead("cancelled");clicked=false;hintUntil=0;holdArea=Rectangle.Empty;version++;if(simulation!=null)simulation.Cancel();captureAt=0;armed=false;current=Hold.None;previewUntil=0;HideAll();expires=0;}
    void Preview(){
        Reset();
        previewUntil=time.ElapsedMilliseconds+12000;
        var demo=model.Read(new[]{"Frost Stride","Bound Boots","Boots","Evasion Rating: 279","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity","20% increased Spell Damage"},profiles.Selected);
        panel.Present(demo,Screen.FromPoint(Game.Mouse).WorkingArea,Rectangle.Empty,Game.Mouse,true,profiles.Selected);
    }
    // Sample taps more frequently while the game is active. Keep the usual
    // foreground checks at their prior cadence unless the gesture changes.
    bool FastPoll {get{return (inventoryKey && trackEquipped) || altEnabled || shiftEnabled;}}
    long nextTick;
    Hold lastGesture;
    void Pulse(object sender,EventArgs e){
        bool watch=!lastGame.IsEmpty && !paused && !choosing && FastPoll;
        var gesture=watch?Game.Inspection:Hold.None;
        bool due=captureAt!=0 && !busy && time.ElapsedMilliseconds>=captureAt;
        TraceGap(time.ElapsedMilliseconds);
        // Game in front, pointer outside it: look on every pulse so the
        // neutral sample is taken within one pulse of the pointer coming in.
        bool outside=gameFront && lastGame.IsEmpty && FastPoll;
        if(!due && !outside && time.ElapsedMilliseconds<nextTick && gesture==lastGesture)return;
        lastGesture=gesture;
        Tick(sender,e);
        if(closing)return;
        TraceHoldEnd();
        nextTick=time.ElapsedMilliseconds+60;
        timer.Interval=(!lastGame.IsEmpty || gameFront) && FastPoll?15:65;
    }
    // Windows foreground event (Game.WatchFocus). Runs one tick now, on the
    // UI thread, from inside a native callback: nothing may escape it.
    void Foreground(){
        if(closing)return;
        try{nextTick=0;fromFocus=true;Pulse(null,EventArgs.Empty);}
        catch(Exception ex){Recover(ex);}
        finally{fromFocus=false;}
    }
    void Tick(object sender,EventArgs e){
        if(closing)return;
        ticks++;
        TraceWindow();
        if(Tracing)TraceChange("dialog",choosing?"Dialog open (build picker or a tray dialog), keys ignored":"Dialog closed");
#if TEST
        if(!Game.Mock)
#endif
        if(exitAsk.WaitOne(0))exitPending=true;
        if(exitPending){RequestExit(false);if(closing)return;}
        if(healthDirty && current==Hold.None && !busy)RefreshHealth();
        if(choosing){Status(exitPending?"Exit asked: close the open dialog":"Dialog open, checks paused");return;}
#if TEST
        if(!Game.Mock)
#endif
        if(request.WaitOne(0))askedAgain=true;
        if(askedAgain){askedAgain=false;AlreadyRunning();}
#if TEST
        if(TestThrowOnce){TestThrowOnce=false;throw new InvalidOperationException("test");}
#endif
        if(previewUntil>time.ElapsedMilliseconds)return;
        if(previewUntil!=0)Reset();
        Rectangle game=Rectangle.Empty;
        bool active=false,front=false;
        try{active=!paused && Game.Active(out game,out front);}
        catch(ArgumentException){}
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception){}
        gameFront=front;
        SeeNewSave(front);
        KeepPob(front);
        if(!active){
            if(Tracing)TraceChange("wait",paused?"Waiting: paused":"Waiting: "+Game.WaitReason());
            NotRead(paused?"paused in the tray":"game lost focus");
            if(!lastGame.IsEmpty){Reset();lastGame=Rectangle.Empty;}
            PausedKey();
            Status(paused?"Paused":"Waiting for Path of Exile 2");return;
        }
        if(Tracing){
            if(traceFrom<0)traceFrom=time.ElapsedMilliseconds+clockShift;
            TraceChange("wait","Game found "+game.Width+"x"+game.Height+(fromFocus?" (focus event)":" (timer)"));
        }
        bool fronted=game!=lastGame;
        if(fronted){NotRead("game window changed");Reset();lastGame=game;slidKey=Hold.None;GameFound(game.Size);}
        if(hintUntil!=0 && time.ElapsedMilliseconds>=hintUntil){hintUntil=0;marks.Hide();}
        var down=HeldKeys();
        bool fresh=down!=seen;seen=down;
        if(Tracing)TraceChange("key",HoverTrace.Key(down));
        if(current==Hold.Inventory){
            // A tap is enough. Releasing I arms the next gesture without
            // dismissing the scan or tying it to the original pointer.
            bool next=armed && down!=Hold.None;
            if(!next && (down==Hold.Inventory || down==Hold.None) && Still(game)){
                if(down==Hold.None)armed=true;
                CaptureOnce();
                return;
            }
            NotRead(next?"another key was pressed first":Cancel(down,game));
            Reset();
            armed=next;
        }
        // Adding the second modifier is a fresh press. Cancel the pending
        // single-key read or invalidate its result before starting the pair.
        if(down==Hold.Detail && (current==Hold.Shift || current==Hold.Alt) && Still(game)){
            NotRead("second key added, Shift+Alt reads instead");
            Reset();
            armed=true;
        }
        if(current!=Hold.None && (down!=current || !Still(game))){
            bool slid=down==current && game==lastGame && time.ElapsedMilliseconds<expires &&
                (current==Hold.Shift || current==Hold.Alt && shownAt==version);
            var from=anchor;
            NotRead(Cancel(down,game));
            Reset();
            if(slid){slidKey=down;slidFrom=from;restAt=Point.Empty;}
        }
        // A neutral sample in the foreground is required after every hold,
        // cancelled read, focus change or chord. A held key never rearms.
        if(fresh && !armed && current==Hold.None && down!=Hold.None)
            Unread(down,fronted?"key already down when the game came to the front":"key already down, release all keys and press again");
        if(down!=slidKey)slidKey=Hold.None;
        if(slidKey!=Hold.None && !armed && current==Hold.None)Slid(game);
        if(down==Hold.None){
            armed=true;
            if(altEnabled && profiles.Selected.Inventory.Pending.Count>0){
                Status(profiles.Selected.Inventory.Reminder());
                return;
            }
            Status(altEnabled?(shiftEnabled?"Alt to check  /  Shift to compare":"Hold Alt to check gear"):
                shiftEnabled?"Hold Shift to compare":trackEquipped && inventoryKey && !profiles.Selected.Custom?"I to check inventory":"Item checks off");
            return;
        }
        if(armed){
            armed=false;
            string off=Refused(down);
            if(off!=null){Unread(down,off);return;}
            current=down;
            anchor=Game.Mouse;
            StartPress(down);
            travel=new Rectangle(anchor,new Size(1,1));
            if(down!=Hold.Inventory){
                holdArea=Inventory.AltArea(game.Size,new Point(anchor.X-game.X,anchor.Y-game.Y));
                if(!holdArea.IsEmpty)holdArea.Offset(game.Location);
            }
            captureAt=time.ElapsedMilliseconds+(down==Hold.Inventory?InventoryDelayMs:down==Hold.Alt?AltDelayMs:down==Hold.Detail?DetailDelayMs:ShiftDelayMs);
            expires=captureAt+(down==Hold.Inventory?3000:8000);
        }
        CaptureOnce();
    }
    // Pointer position only: no capture. Speak once the pointer has rested
    // for 150 ms on a different inventory square than the cancelled press.
    void Slid(Rectangle game){
        var p=Game.Mouse;
        if(p!=restAt){restAt=p;restSince=time.ElapsedMilliseconds;return;}
        if(time.ElapsedMilliseconds-restSince<150)return;
        var at=new Point(p.X-game.X,p.Y-game.Y);
        var from=new Point(slidFrom.X-game.X,slidFrom.Y-game.Y);
        var cell=Inventory.AltArea(game.Size,at);
        bool moved=!cell.IsEmpty && !cell.Contains(from);
        // Stash and shop cells need a frame to measure; use the panel region
        // and a move of at least one stash cell instead.
        if(!moved && !Inventory.StashGlide(game.Size,at,from))return;
        var text=slidKey==Hold.Alt?ShiftHint.HeldAlt:ShiftHint.Held;
        slidKey=Hold.None;
        ShowHint(text,Rectangle.Inflate(new Rectangle(p,new Size(1,1)),game.Height/50,game.Height/50));
    }
    void CaptureOnce(){
        if(captureAt!=0 && time.ElapsedMilliseconds>=captureAt && !busy){
            // Consume the request before capture. Even an empty crop or OCR error
            // must wait for a new manual press.
            captureAt=0;
            Scan(current);
        }
    }
    bool Still(Rectangle game){
        if(game!=lastGame || time.ElapsedMilliseconds>=expires)return false;
        if(current==Hold.Inventory)return true;
        var mouse=Game.Mouse;
        // A provisional highlight can shrink after OCR. Returning to the
        // first cell cannot undo a sampled move outside the confirmed item.
        travel=Rectangle.Union(travel,new Rectangle(mouse,new Size(1,1)));
        return (holdArea.IsEmpty?new Rectangle(anchor.X-6,anchor.Y-6,13,13):holdArea).Contains(travel);
    }
    // The keys for this tick. A click with Alt is a blocked chord, and never
    // starts a read. Once an Alt press has taken its picture (captureAt is 0
    // only after Scan has captured) a click can't change those pixels, so the
    // read finishes and stays up while Alt is held. It never saves (CheckWorn):
    // the click may have moved the item.
    bool clicked;
    Hold HeldKeys(){
        var down=Game.Inspection;
        if(down==Hold.Blocked && current==Hold.Alt && captureAt==0 && Game.AltClick){
            if(!clicked)Observe("click","during the read");
            clicked=true;
            return Hold.Alt;
        }
        return down;
    }
    bool Valid(int revision,Hold requested){
        Rectangle game;
        if(closing || revision!=version || current!=requested || !Game.Active(out game) || !Still(game))return false;
        var down=HeldKeys();
        if(requested==Hold.Inventory)return down==Hold.None || (down==Hold.Inventory && !armed);
        return down==requested;
    }
    void SetHoldArea(Bitmap frame,Point pos,Rectangle crop,bool shift,bool panel,string slot=null){
        holdArea=Rectangle.Empty;
        if(shift && crop.Left==lastGame.Left && pos.X<frame.Height*.62)
            holdArea=Inventory.StashArea(frame,pos,slot);
        else if(panel || shift && crop.Right==lastGame.Right){
            holdArea=Inventory.AltArea(frame.Size,pos,frame,slot);
            // A pair of tooltips can cover the inventory heading. In that case
            // require a complete highlighted group, never a guessed grid cell.
            if(!panel && holdArea==Inventory.AltArea(frame.Size,pos))holdArea=Rectangle.Empty;
        }
        if(!holdArea.IsEmpty)holdArea.Offset(crop.Location);
    }
    string CheckWorn(Build build,string slot,string hovered,Item item){
        if(slot==null || !trackEquipped || build.Custom)return null;
        string label=Inventory.Label(slot);
        string title="Not saved",detail;
        if(item==null)detail="Hold Alt until the tooltip appears.";
        else if(hovered!=slot)detail="Slot unclear. Reopen with I, retry Alt.";
        else if((slot=="rings2"?"rings":slot)!=item.Slot || !model.KnownBase(item.Base,item.Slot))
            detail="Item type unclear. Retry Alt.";
        else if(clicked)detail="Clicked during the read. Hold Alt again to save.";
        else if(!build.Inspect(slot,item))detail="Rolls unclear. Check the worn item.";
        else{
            SaveGear();
            var saved=build.AtPosition(slot);
            if(profiles.GearError)detail="File unavailable. Temporary only.";
            else{
                item.SaveConfirmed=!saved.Partial;
                title=saved.Partial?"Partial":"Saved";
                detail=saved.Partial?saved.RecheckReason(item):
                    slot=="rings" || slot=="rings2"?label+" saved for this build.":
                    item.ReadyToCompare?"Hold Shift over the spare to compare.":"Saved for this build.";
            }
        }
        if(item!=null){
            item.SaveTitle=title;item.SaveDetail=detail;
            if(profiles.GearError){item.Focus="Temporary only";item.Why="Windows could not save gear.";}
        }
        // Says only what happened to this item; the totals line above names pending slots.
        string outcome=title=="Saved"?"saved":title=="Partial"?"partly saved":"not saved";
        lastAlt.Text="Last Alt: "+label+" "+outcome+"   /   "+detail;
        lastAlt.Visible=true;
        TraceHover("Alt "+slot+" "+title+" "+detail);
        Observe("detail",detail);
        return title;
    }
    async void Scan(Hold requested){
        // This read now owns the press and writes its log line when it ends.
        var pressed=TakePress();
        if(closing||choosing||busy||paused||previewUntil!=0)return;
        int revision=version;
        Bitmap shot=null;
        try{
            var game=lastGame;
            if(!holdArea.IsEmpty){
                var point=Game.Mouse;
                if(!holdArea.Contains(point)){Reset();return;}
                anchor=point;
            }
            var crop=requested==Hold.Inventory?Inventory.Crop(game):Detect.Crop(game,anchor,requested==Hold.Shift || requested==Hold.Detail);
            if(!Valid(revision,requested)){Reset();return;}
            busy=true;
            var b=shot=Game.Take(crop);
            KeepRead(requested,game,crop);
            {
                var pos=new Point(anchor.X-crop.X,anchor.Y-crop.Y);
                var active=profiles.Selected;
                var build=active.Snapshot();
                if(requested==Hold.Shift || requested==Hold.Detail)active.ConfirmedStats=null;
                if(requested==Hold.Inventory){
                    // Where the pointer rests now: its icon, key hint and plain box stay unchecked.
                    var at=Game.Mouse;
                    var tip=new Point(at.X-crop.X,at.Y-crop.Y);
                    int count=await Task.Run(()=>build.Inventory.ScanPanel(b,tip));
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    if(count<0){TraceHover("Inventory not visible");Say("Inventory not visible");return;}
                    build.FilterChanges();
                    active.Inventory=build.Inventory;
                    var summary=new InventorySummary(count,active);
                    var bounds=summary.Place(game);
                    TraceHover("Inventory slots="+count+" saved="+summary.Saved+" pending="+active.Inventory.Pending.Count);
                    Say(count+"/10 slots checked");
#if TEST
                    if(Game.Mock){TestSummary=summary;Showing=!bounds.IsEmpty;return;}
#endif
                    if(!bounds.IsEmpty)using(var layer=summary.Render(bounds.Size))marks.ShowLayer(layer,bounds.Location);
                    return;
                }
                bool detailed=requested==Hold.Detail;
                bool shift=requested==Hold.Shift || detailed;
                var rc=shift?Rectangle.Empty:Detect.Single(b,pos,game.Height);
                bool hasPanel=crop.Right==game.Right && (Inventory.PanelEdges(b) || (!shift && (Inventory.DimTitle(b,rc,pos) || build.Inventory.KnownPanel(b,rc,pos))));
                bool inventory=trackEquipped && !active.Custom && crop.Right==game.Right && (shift || hasPanel);
                // Use the selected cells while OCR runs, then check their dimensions
                // against the slot from this same frame before publishing any result.
                SetHoldArea(b,pos,crop,shift,hasPanel);
                string hovered=null;
                Fragment[] rows=null;
                if(inventory && !shift && !rc.IsEmpty){
                    // Work on independent bitmaps. Filter changed references
                    // before comparing the recognized rows with saved stats.
                    using(var roi=b.Clone(rc,PixelFormat.Format32bppArgb)){
                        var icons=Task.Run(()=>build.Inventory.Read(b,pos,rc,false));
                        var text=Task.Run(()=>Reader.Scan(roi));
                        await Task.WhenAll(icons,text);
                        if(!Valid(revision,requested) || active!=profiles.Selected)return;
                        hovered=icons.Result;
                        Observe("slot",SavedReads.Slot(hovered));
                        rows=text.Result;
                    }
                    build.FilterChanges();
                }else if(inventory){
                    hovered=await Task.Run(()=>build.Inventory.Read(b,pos,rc,shift));
                    Observe("slot",SavedReads.Slot(hovered));
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    build.FilterChanges();
                }
                if(shift){
                    var canInspect=altEnabled && trackEquipped;
                    // From the window, not the crop: a crop near a window edge is narrower.
                    int manual=guessSide?Comparison.UsualSide(game.Size,new Point(pos.X+crop.Left-game.Left,pos.Y+crop.Top-game.Top)):0;
                    ShiftMiss why=null;
                    var comparison=await Task.Run(()=>Comparison.Read(b,pos,model,build,canInspect,detailed,manual,w=>why=w));
                    if(revision!=version)return;
                    if(comparison!=null)SetHoldArea(b,pos,crop,true,hasPanel,comparison.Slot);
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    // A Shift crop without inventory must not reuse an observation from a prior gesture.
                    if(trackEquipped)active.Inventory=build.Inventory;
                    if(comparison==null){
                        // Never silent when a card showed: say on screen what went wrong
                        // and what to do, beside the cards (Read already found them).
                        Say(why==null?"Need two readable items of the same type":why.Status);
                        if(why!=null)Observe("cards",why.Log);
                        string note=why==null?null:why.Note(detailed);
                        if(note==null)return;
                        var near=await Task.Run(()=>Comparison.Found(b,pos));
                        if(near.IsEmpty || !Valid(revision,requested))return;
                        near.Offset(crop.Location);
                        ShowHint(note,near,true);
                        return;
                    }
                    if(trackEquipped)comparison.TrackEquipped(active);
                    Observe("item",SavedReads.Item(comparison.Slot));
                    Observe("verdict",comparison.Verdict==null?"none":comparison.Verdict.Kind==GearVerdict.Replace?"replace":comparison.Verdict.Kind==GearVerdict.Keep?"keep":"check");
                    Observe("worn",comparison.Side<0?"left":comparison.Side>0?"right":"unknown");
                    var box=comparison.Place(b,pos);
                    if(box.IsEmpty){
                        Say("No space for comparison");
                        var near=comparison.Cards;near.Offset(crop.Location);
                        ShowHint(ShiftHint.NoRoom,near,true);
                        return;
                    }
                    expires=SwapDeadline(expires,time.ElapsedMilliseconds,comparison.Checklist);
#if TEST
                    if(Game.Mock){Showing=true;TestComparison=comparison;return;}
#endif
                    box.Offset(crop.Location);
                    // Plain Shift: the priority verdict shows at once and the
                    // linked character's answer replaces it while Shift is held.
                    // The press log and saved read say whether the character was asked, and why not.
                    if(comparison.Checklist.SwapRequest!=null && active.PobRevision!=null){
                        if(comparison.Checklist.Plain)Observe("character","asked");
                        Simulate(comparison,active,box,revision,requested,reading);
                    }else{
                        if(comparison.Checklist.Plain && comparison.Verdict!=null)
                            Observe("character",comparison.Judge(PobJudge.Unlinked,null));
                        else if(comparison.Checklist.PlainSkip!=null && comparison.Verdict!=null && !comparison.Verdict.Question)
                            Observe("character","skipped, "+comparison.Checklist.PlainSkip);
                        DrawPair(comparison,box);
                    }
                    Say(detailed?"Release Shift or Alt to clear":"Release Shift to clear");
                    return;
                }
                Item item=null;
                if(!rc.IsEmpty){
                    if(rows==null)item=await Task.Run(()=>WornReader.Read(b,rc,model,build));
                    else item=await Task.Run(()=>WornReader.Wide(b,rc,rows,model,build));
                }
                if(hovered!=null && item!=null && (hovered=="rings2"?"rings":hovered)==item.Slot)
                    item=await WornReader.WornSlot(b,rc,model,build,item,hovered);
                if(revision!=version)return;
                if(hasPanel && item!=null)SetHoldArea(b,pos,crop,false,true,item.Slot);
                if(!Valid(revision,requested) || active!=profiles.Selected)return;
                if(inventory)active.Inventory=build.Inventory;
                if(item!=null)Observe("item",SavedReads.Item(item.Slot));
                if(crop.Right==game.Right){
                    var outcome=CheckWorn(active,Inventory.AtSlot(b.Size,pos),hovered,item);
                    Observe("outcome",outcome);
                    if(outcome!=null)shownAt=revision;
                }
                if(item==null){Say("No readable gear");return;}
                shownAt=revision;
                latest=item;
#if TEST
                if(Game.Mock){Showing=true;return;}
#endif
                using(var original=b.Clone(rc,PixelFormat.Format32bppArgb)){
                    rc.Offset(crop.Location);
                    if(details||!inline)panel.Present(item,game,Rectangle.Inflate(rc,game.Height/35,0),anchor,false,active);
                    if(inline){
                        var clear=Legend.FreeSpace(b,crop);
                        var reserved=panel.Visible?panel.Bounds:Rectangle.Empty;
                        marks.Present(item,original,rc,game,anchor,active,r=>!reserved.IntersectsWith(r)&&clear(r),
                            StatGuide.Scenery(b,crop,game,rc,anchor,reserved));
                    }
                }
                TraceHover("Read "+item.Slot+" rows="+item.Stats.Count+" shared="+item.Changes.Length);
                Say(item.State+" • "+item.Matched+" matches");
            }
        }catch(Exception ex){
            if(pressed!=null)pressed.Error=ex.GetType().Name;
            if(!closing && revision==version){Reset();TraceHover(ex.GetType().Name);Say("Check failed");}
        }finally{if(!closing)SaveGear();busy=false;HandRead(shot,revision,requested,pressed);}
    }
    // The one way out: tray Exit, --exit, a normal close and a Windows
    // sign-out all come here. An open dialog delays it (a pending exit is
    // retried each tick), except when Windows is ending the session.
    void RequestExit(bool now){
        if(closing)return;
        if(choosing && !now){exitPending=true;return;}
#if TEST
        if(Game.Mock){TestExits++;exitPending=false;return;}
#endif
        ExitThread();
    }
    protected override void ExitThreadCore(){
        if(closing)return;
        EndTrace("FrostLens exited");
        closing=true;Game.StopFocus();profiles.SaveGear();reads.Flush(2000);Exiting();version++;if(simulation!=null)simulation.Cancel();ClosePob();timer.Stop();timer.Dispose();marks.Dispose();panel.Dispose();request.Dispose();exitAsk.Dispose();Glass.CloseAsked=null;
        tray.Visible=false;tray.Icon.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
        base.ExitThreadCore();
    }
}

// A hidden top-level window that exists only to hear Windows ask FrostLens to
// close. FrostLens has no main form, so a normal close (taskkill without /F)
// used to reach only the tray's own window, which destroyed itself and took
// the icon with it while the program kept running.
sealed class CloseWindow : NativeWindow {
    const int WM_CLOSE=0x10,WM_QUERYENDSESSION=0x11,WM_ENDSESSION=0x16;
    readonly Action<bool> exit;
    public CloseWindow(Action<bool> exit){
        this.exit=exit;
        CreateHandle(new CreateParams{Caption="FrostLens"});
    }
    protected override void WndProc(ref Message m){
        switch(m.Msg){
            case WM_CLOSE: exit(false); return;
            case WM_QUERYENDSESSION: m.Result=new IntPtr(1); return;
            // Windows ends the process once this returns: save first.
            case WM_ENDSESSION: if(m.WParam!=IntPtr.Zero)exit(true); m.Result=IntPtr.Zero; return;
        }
        base.WndProc(ref m);
    }
}
