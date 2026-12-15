using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Check.exe replay <folder>: drive the whole Lens over private game frames.
// Case format: docs/testing/2026-12-15-clip-replay.md. Frames and cases stay
// on the PC (Documents\FrostLensReplay) and never enter the repo.
static class ReplayChecks {
    enum Result { Pass, Retry, Wrong, Broken, Skipped }
    static readonly string[] SlotNames={"quiver","helmet","body","gloves","boots","belt","amulet","ring1","ring2","bow"};
    static readonly string[] SlotKeys={"quivers","helmets","body armours","gloves","boots","belts","amulets","rings","rings2","bows"};
    static string Key(string name){int i=Array.IndexOf(SlotNames,name);return i<0?null:SlotKeys[i];}
    static string Name(string key){int i=Array.IndexOf(SlotKeys,key);return i<0?key:SlotNames[i];}
    static string Names(IEnumerable<string> keys){
        var list=keys.Select(Name).OrderBy(k=>Array.IndexOf(SlotNames,k)).ToArray();
        return list.Length==0?"none":string.Join(",",list);
    }
    // Examples.Items row standing in for each slot's save when OCR is stubbed.
    static readonly int[] StubItem={0,1,4,6,2,8,3,7,7,5};
    // Fields that need text recognition. A build with stubbed OCR (cloud) skips them.
    static readonly string[] NeedsOcr={"saved","read","panel","verdict","worn","hint"};
    public static bool StubbedOcr=false;

    // Fields a step without a press (import, restart, build) can check.
    static readonly string[] StateFields={"pending","stored","savedcount"};
    class Step {
        public string Gesture,Frame;public int X,Y;public bool Auto;
        public Size Game;public Point At;public bool Crop;
        public string[] Seed; // a "seed" line: no press, saves sample items for these slots
        // v2 kinds. Slide: the key of the step before stays down and the pointer moves
        // to this frame. Hold: a slide follows, so this step does not release its key.
        public bool Slide,Hold;
        public string Json;public int Set;public bool Old; // import <json> set <n> [old]
        public bool Restart;
        public int Select; // build <n> after the first step: switch preset like the picker
        public bool Press{get{return Seed==null && Json==null && !Restart && Select==0;}}
        public readonly List<KeyValuePair<string,string>> Expect=new List<KeyValuePair<string,string>>();
        public int Line;
    }
    class Case {
        public string Path,Name,Source,Stamp,Problem;public int Build=1;
        public readonly List<Step> Steps=new List<Step>();
        public readonly List<string> Observed=new List<string>();
        public bool Labelled{get{return Steps.Any(s=>s.Expect.Count>0);}}
    }

    static Case Parse(string path,string root){
        var c=new Case{Path=path,Name=path.Substring(root.Length).TrimStart('\\','/')};
        string[] lines;
        try{lines=File.ReadAllLines(path);}catch(Exception ex){c.Problem="unreadable: "+ex.Message;return c;}
        for(int n=0;n<lines.Length;n++){
            var line=lines[n].Trim();
            if(line.Length==0 || line.StartsWith("#"))continue;
            var f=line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            string where="line "+(n+1)+": ";
            switch(f[0]){
            case "source":c.Source=line.Substring(6).Trim();break;
            case "stamp":c.Stamp=f.Length>1?f[1]:"";break;
            case "observed":c.Observed.Add(line.Substring(8).Trim());break;
            case "build":{
                int b;
                if(f.Length!=2 || !int.TryParse(f[1],out b) || b<1 || b>4){c.Problem=where+"build must be 1 to 4";return c;}
                // Before the first step it picks the starting preset; after, it switches preset.
                if(c.Steps.Count==0)c.Build=b;else c.Steps.Add(new Step{Line=n+1,Gesture="build",Select=b});
                break;}
            case "import":{
                var s=new Step{Line=n+1,Gesture="import",Set=1};
                if(!(f.Length==4 || f.Length==5) || f[2]!="set" || !int.TryParse(f[3],out s.Set) || s.Set<1 || s.Set>2 || f.Length==5 && f[4]!="old"){
                    c.Problem=where+"import <json> set <1|2> [old]";return c;}
                s.Json=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),f[1]);s.Old=f.Length==5;
                if(!File.Exists(s.Json)){c.Problem=where+"missing file "+f[1];return c;}
                c.Steps.Add(s);break;}
            case "restart":
                if(f.Length!=1){c.Problem=where+"restart takes nothing";return c;}
                c.Steps.Add(new Step{Line=n+1,Gesture="restart",Restart=true});break;
            case "slide":
            case "step":{
                var s=new Step{Line=n+1,Slide=f[0]=="slide"};
                int at=s.Slide?1:2;
                if(f.Length!=at+3 && f.Length!=at+9){c.Problem=where+(s.Slide?"slide <frame> <x> <y>":"step <gesture> <frame> <x> <y>")+" [game <w> <h> at <left> <top>]";return c;}
                if(s.Slide){
                    var held=c.Steps.LastOrDefault();
                    if(held==null || !held.Press || held.Gesture=="I"){c.Problem=where+"slide must follow an Alt, Shift or Detail step (or another slide)";return c;}
                    held.Hold=true;s.Gesture=held.Gesture;
                }else{
                    s.Gesture=new[]{"I","Alt","Shift","Detail"}.FirstOrDefault(g=>g.Equals(f[1],StringComparison.OrdinalIgnoreCase));
                    if(s.Gesture==null){c.Problem=where+"gesture must be I, Alt, Shift or Detail";return c;}
                }
                s.Frame=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),f[at]);
                if(f[at+1]=="auto" && f[at+2]=="auto")s.Auto=true;
                else if(!int.TryParse(f[at+1],out s.X) || !int.TryParse(f[at+2],out s.Y)){c.Problem=where+"pointer must be two numbers or auto auto";return c;}
                if(f.Length==at+9){
                    int w,h,l,t;
                    if(f[at+3]!="game" || f[at+6]!="at" || !int.TryParse(f[at+4],out w) || !int.TryParse(f[at+5],out h) ||
                        !int.TryParse(f[at+7],out l) || !int.TryParse(f[at+8],out t) || w<600 || h<600){c.Problem=where+"crop tail must be game <w> <h> at <left> <top>";return c;}
                    s.Crop=true;s.Game=new Size(w,h);s.At=new Point(l,t);
                }
                if(!File.Exists(s.Frame)){c.Problem=where+"missing frame "+f[at];return c;}
                c.Steps.Add(s);break;}
            case "seed":{
                if(f.Length!=2 || f[1]!="all" && Slots(f[1])!=null){c.Problem=where+"seed <slot>[,<slot>...] or seed all";return c;}
                c.Steps.Add(new Step{Line=n+1,Gesture="seed",Seed=f[1]=="all"?SlotKeys:f[1].Split(',').Select(Key).ToArray()});
                break;}
            case "expect":{
                if(c.Steps.Count==0 || c.Steps.Last().Seed!=null){c.Problem=where+"expect must follow a step line";return c;}
                if(f.Length<3){c.Problem=where+"expect <field> <value>";return c;}
                string value=string.Join(" ",f.Skip(2)),problem=CheckValue(f[1],value);
                if(problem!=null){c.Problem=where+problem;return c;}
                if(!c.Steps.Last().Press && !StateFields.Contains(f[1])){c.Problem=where+"after import, restart or build only pending, stored and savedcount can be checked";return c;}
                c.Steps.Last().Expect.Add(new KeyValuePair<string,string>(f[1],value));break;}
            default:c.Problem=where+"unknown line \""+f[0]+"\"";return c;
            }
        }
        if(!c.Steps.Any(st=>st.Seed==null && st.Select==0))c.Problem="no step";
        return c;
    }
    static string Slots(string value){
        if(value=="none")return null;
        foreach(var s in value.Split(','))if(Key(s)==null)return "unknown slot \""+s+"\" (use "+string.Join(" ",SlotNames)+")";
        return null;
    }
    static string CheckValue(string field,string value){
        int n;
        switch(field){
        case "checked":return value=="none" || int.TryParse(value,out n) && n>=0 && n<=10?null:"checked must be 0 to 10 or none";
        case "saved":{
            var p=value.Split(' ');
            if(value=="none")return null;
            if(p.Length>2 || Key(p[0])==null || p.Length==2 && p[1]!="partial" && p[1]!="any")return "saved must be <slot>, <slot> partial, <slot> any or none";
            return null;}
        case "pending":return Slots(value);
        case "read":return value=="yes"||value=="no"?null:"read must be yes or no";
        case "panel":return value=="shown"||value=="none"?null:"panel must be shown or none";
        case "verdict":return new[]{"replace","keep","check","none"}.Contains(value)?null:"verdict must be replace, keep, check or none";
        case "worn":return new[]{"left","right","unknown"}.Contains(value)?null:"worn must be left, right or unknown";
        case "hint":return new[]{"one-card","held","none"}.Contains(value)?null:"hint must be one-card, held or none";
        case "stored":{
            var p=value.Split(' ');
            return p.Length==2 && Key(p[0])!=null && new[]{"import","alt","both","none"}.Contains(p[1])?null:"stored must be <slot> import, alt, both or none";}
        case "savedcount":{
            // <preset> <complete> [partial <m>]
            var p=value.Split(' ');int b,m;
            bool ok=(p.Length==2 || p.Length==4 && p[2]=="partial" && int.TryParse(p[3],out m) && m>=0 && m<=10) &&
                int.TryParse(p[0],out b) && b>=1 && b<=4 && int.TryParse(p[1],out n) && n>=0 && n<=10;
            return ok?null:"savedcount must be <preset 1-4> <n> [partial <m>]";}
        }
        return "unknown expect field \""+field+"\"";
    }

    // The topmost-left pixel of the game's magenta pointer crystal.
    static Point Tip(Bitmap b){
        var best=Point.Empty;int score=int.MaxValue;
        for(int y=0;y<b.Height;y++)for(int x=b.Width/2;x<b.Width;x++){
            var c=b.GetPixel(x,y);
            if(c.R>170 && c.B>150 && c.G<70 && x+y<score){score=x+y;best=new Point(x,y);}
        }
        return best;
    }
    static Bitmap Load(Step s){
        using(var raw=new Bitmap(s.Frame)){
            // Copy pixels one to one: Graphics.DrawImage can resample on a DPI mismatch.
            if(!s.Crop)return raw.Clone(new Rectangle(Point.Empty,raw.Size),PixelFormat.Format32bppArgb);
            var frame=new Bitmap(s.Game.Width,s.Game.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(frame))g.Clear(Color.Black);
            var area=Rectangle.Intersect(new Rectangle(s.At,raw.Size),new Rectangle(Point.Empty,s.Game));
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)
                frame.SetPixel(x,y,raw.GetPixel(x-s.At.X,y-s.At.Y));
            return frame;
        }
    }

    // What FrostLens answered for one step.
    class Answer {
        public string Checked="none",Read="no",Panel="none",Verdict="none",Worn="unknown",Hint="none",Status="";
        public HashSet<string> Saved=new HashSet<string>(),Partial=new HashSet<string>(),Pending=new HashSet<string>();
        // Where each slot's saved item came from, and per preset complete/partial counts.
        public Dictionary<string,string> Stored=new Dictionary<string,string>();
        public int[] Complete=new int[4],PartialCount=new int[4];
        public string Get(string field,string want=null){
            switch(field){
            case "stored":{var slot=want==null?"":want.Split(' ')[0];string from;
                return slot+" "+(Stored.TryGetValue(Key(slot)??"",out from)?from:"none");}
            case "savedcount":{int b=1;if(want!=null)int.TryParse(want.Split(' ')[0],out b);b=Math.Max(1,Math.Min(4,b));
                return b+" "+Complete[b-1]+" partial "+PartialCount[b-1];}
            case "checked":return Checked;case "read":return Read;case "panel":return Panel;
            case "verdict":return Verdict;case "worn":return Worn;case "hint":return Hint;
            case "pending":return Names(Pending);
            case "saved":return Saved.Count==0?"none":string.Join(",",Saved.Select(k=>Name(k)+(Partial.Contains(k)?" partial":"")));
            }
            return "";
        }
    }
    static void Wait(Lens lens){
        var sw=Stopwatch.StartNew();
        while(lens.Reading && sw.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
        Application.DoEvents();
    }
    static Answer Press(Lens lens,Step s,Bitmap frame,Point pointer){
        var build=lens.TestBuild;
        var before=SlotKeys.ToDictionary(k=>k,k=>build.AtPosition(k));
        var item=lens.TestItem;
        Game.Fixture=frame;Game.Pointer=pointer;
        Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
        lens.TestTick();
        lens.TestComparison=null;lens.TestClearHint();Comparison.TestRows=null;
        Game.InventoryDown=s.Gesture=="I";
        Game.AltDown=s.Gesture=="Alt"||s.Gesture=="Detail";
        Game.ShiftDown=s.Gesture=="Shift"||s.Gesture=="Detail";
        lens.TestTick();
        // Longest press delay is I at 200 ms.
        Thread.Sleep(240);lens.TestTick();
        Wait(lens);
        return Observe(lens,s,before,item,null);
    }
    // The key of the step before is still down. Show the new frame, move the
    // pointer there and give FrostLens time to react (the Shift slide hint
    // waits for 150 ms of rest), as a player gliding to the next item would.
    static Answer Slide(Lens lens,Step s,Bitmap frame,Point pointer){
        var build=lens.TestBuild;
        var before=SlotKeys.ToDictionary(k=>k,k=>build.AtPosition(k));
        var item=lens.TestItem;var shown=lens.TestComparison;
        lens.TestClearHint();Comparison.TestRows=null;
        Game.Fixture=frame;Game.Pointer=pointer;
        lens.TestTick();
        for(int i=0;i<2;i++){Thread.Sleep(200);lens.TestTick();}
        Wait(lens);
        return Observe(lens,s,before,item,shown);
    }
    // What FrostLens answered after a press or slide; releases the key unless a slide follows.
    static Answer Observe(Lens lens,Step s,Dictionary<string,Reference> before,Item item,Comparison shown){
        var build=lens.TestBuild;
        var a=new Answer{Status=lens.TestStatus};
        if(lens.TestSummary!=null)a.Checked=lens.TestSummary.Checked.ToString();
        foreach(var k in SlotKeys){
            var now=build.AtPosition(k);
            if(now!=null && !ReferenceEquals(now,before[k])){a.Saved.Add(k);if(now.Partial)a.Partial.Add(k);}
        }
        State(lens,a);
        var cmp=lens.TestComparison;
        if(s.Gesture=="Alt")a.Read=lens.TestItem!=null && !ReferenceEquals(lens.TestItem,item)?"yes":"no";
        // Say why an Alt read did not save: the card's own save line.
        if(a.Read=="yes" && lens.TestItem.SaveTitle!=null)a.Status="Alt "+lens.TestItem.Slot+": "+lens.TestItem.SaveTitle+", "+lens.TestItem.SaveDetail;
        // The rows an Alt save came from, so a later Shift mismatch can be compared.
        if(s.Gesture=="Alt" && a.Read=="yes")a.Status+=" | "+lens.TestItem.Name+" / "+lens.TestItem.Base+" {"+string.Join(", ",lens.TestItem.Properties)+"} ["+string.Join(", ",lens.TestItem.Stats.Select(t=>t.Text))+"]";
        if(s.Gesture=="Shift"||s.Gesture=="Detail"){
            // A slide counts only a comparison built after it; the panel is whatever is still on screen.
            a.Read=cmp!=null && !ReferenceEquals(cmp,shown)?"yes":"no";
            a.Panel=cmp!=null && lens.Showing?"shown":"none";
            if(cmp!=null){
                a.Verdict=cmp.Verdict==null?"none":cmp.Verdict.Kind==GearVerdict.Replace?"replace":cmp.Verdict.Kind==GearVerdict.Keep?"keep":"check";
                var side=(int)typeof(Comparison).GetField("equipped",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(cmp);
                a.Worn=side<0?"left":side>0?"right":"unknown";
            }
            // Say why a Shift read built no comparison or found no worn side: each card's OCR rows.
            if((a.Read=="no" || a.Worn=="unknown") && Comparison.TestRows!=null)a.Status+=" | left: "+Comparison.TestRows[0]+" | right: "+Comparison.TestRows[1];
            var hint=lens.TestHint;
            a.Hint=hint==null?"none":hint==ShiftHint.Held?"held":"one-card";
        }
        if(!s.Hold){
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=false;
            lens.TestTick();
        }
        return a;
    }
    // Saved state any step can check: pending set, where each slot's item came
    // from (import = the build's references, which a manual pick also fills;
    // alt = an Alt or Shift reading), and each preset's saved counts.
    static readonly FieldInfo References=typeof(Build).GetField("references",BindingFlags.NonPublic|BindingFlags.Instance),
        Tracked=typeof(Build).GetField("tracked",BindingFlags.NonPublic|BindingFlags.Instance),
        LensProfiles=typeof(Lens).GetField("profiles",BindingFlags.NonPublic|BindingFlags.Instance);
    static void State(Lens lens,Answer a){
        var build=lens.TestBuild;
        a.Pending=new HashSet<string>(build.Inventory.Pending);
        var imported=(Dictionary<string,Reference>)References.GetValue(build);
        var alt=(Dictionary<string,Reference>)Tracked.GetValue(build);
        foreach(var k in SlotKeys){
            bool i=imported.ContainsKey(k),t=alt.ContainsKey(k);
            if(i||t)a.Stored[k]=i&&t?"both":i?"import":"alt";
        }
        var all=((Profiles)LensProfiles.GetValue(lens)).All;
        for(int b=0;b<4;b++){a.Complete[b]=all[b].CompleteCount;a.PartialCount[b]=all[b].PartialCount;}
    }
    static string StoredText(Answer a){
        return a.Stored.Count==0?"none":string.Join(",",SlotKeys.Where(a.Stored.ContainsKey).Select(k=>Name(k)+" "+a.Stored[k]));
    }
    static void Call(Lens lens,string method,params object[] args){
        typeof(Lens).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(lens,args);
    }
    // build <n> mid-case: the picker's LensTray.SelectBuild, minus the tray menu
    // (the test Lens has none).
    static void Select(Lens lens,int n){
        var profiles=(Profiles)LensProfiles.GetValue(lens);
        Call(lens,"Reset");
        profiles.Selected.ConfirmedStats=null;profiles.Selected=profiles.All[n-1];
        Call(lens,"RefreshPob");
        profiles.Save();
    }
    // import: the tray import after Yes (LensTray.ImportGear), minus the dialogs.
    static string Import(Lens lens,Model model,Step s){
        Equipment gear;
        try{using(var file=File.OpenRead(s.Json))gear=Equipment.Read(file,model,s.Set);}
        catch(Exception ex){return "import refused the file ("+ex.GetType().Name+")";}
        if(lens.TestBuild.Custom)return "import needs a default preset";
        Call(lens,"Reset");
        gear.Apply(lens.TestBuild,s.Old);
        Call(lens,"SaveGear");Call(lens,"ClosePob");
        typeof(Lens).GetField("latest",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(lens,null);
        return null;
    }
    // standIns: the stubbed cloud run has stood in for an Alt save in this case,
    // so what is stored no longer matches what real OCR would have saved.
    static Result Judge(string field,string want,Answer a,bool standIns=false){
        if(StubbedOcr && NeedsOcr.Contains(field))return Result.Skipped;
        if(StubbedOcr && standIns && (field=="stored"||field=="savedcount"))return Result.Skipped;
        string got=a.Get(field,want);
        if(got==want)return Result.Pass;
        int w,g;
        switch(field){
        case "stored":return Result.Wrong;
        case "savedcount":{
            // Without "partial <m>" only the complete count is checked.
            var p=want.Split(' ');
            return p.Length==2 && got.StartsWith(want+" partial ")?Result.Pass:Result.Wrong;}
        case "checked":
            if(got=="none")return want=="none"?Result.Pass:Result.Retry;
            if(want=="none")return Result.Wrong;
            int.TryParse(want,out w);int.TryParse(got,out g);
            return g<w?Result.Retry:Result.Wrong;
        case "saved":{
            if(a.Saved.Count==0)return want=="none"?Result.Pass:Result.Retry;
            if(want=="none" || a.Saved.Count>1)return Result.Wrong;
            var p=want.Split(' ');
            if(Key(p[0])!=a.Saved.First())return Result.Wrong;
            if(p.Length==2 && p[1]=="any")return Result.Pass;
            // An honest partial where a full save was expected asks for another Alt.
            return p.Length==1?Result.Retry:Result.Wrong;}
        case "pending":return Result.Wrong;
        case "read":
        case "panel":return want=="yes"||want=="shown"?Result.Retry:Result.Wrong;
        case "verdict":
            if(got=="check"||got=="none")return Result.Retry;
            return Result.Wrong;
        case "worn":return got=="unknown"?Result.Retry:Result.Wrong;
        case "hint":
            if(got=="none")return a.Panel=="shown"?Result.Wrong:Result.Retry;
            return Result.Retry;
        }
        return Result.Wrong;
    }

    static readonly string[] Words={"pass","retry","WRONG","broken","skipped"};
    // Returns the process exit code: 0 only with no WRONG and no broken case.
    public static int Run(string folder){
        if(!Directory.Exists(folder)){Console.Error.WriteLine("Replay folder not found: "+folder);return 2;}
        var root=Path.GetFullPath(folder);
        var files=Directory.GetFiles(root,"*.case",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
        if(files.Length==0){Console.Error.WriteLine("No .case files under "+root);return 2;}
        // Leave the shared key and screen mock as found: the focused run calls this between other checks.
        bool wasMock=Game.Mock;var wasFixture=Game.Fixture;var wasPointer=Game.Pointer;
        try{return RunCases(files,root);}
        finally{Game.Mock=wasMock;Game.Fixture=wasFixture;Game.Pointer=wasPointer;
            Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;}
    }
    static int RunCases(string[] files,string root){
        var counts=new int[5];int unlabelled=0;
        var model=new Model();
        Console.WriteLine("Replay "+files.Length+" cases from "+root+(StubbedOcr?"  (OCR stubbed: saved, read, panel, verdict, worn and hint skipped; stored and savedcount too once a stand-in save was made)":""));
        foreach(var file in files){
            var c=Parse(file,root);
            if(c.Problem!=null){counts[(int)Result.Broken]++;Console.WriteLine("broken     "+c.Name+"   "+c.Problem);continue;}
            string path=Path.Combine(Path.GetTempPath(),"frostlens-replay-"+Guid.NewGuid().ToString("N")+".tsv");
            int judgedLines=0;var worst=Result.Pass;var notes=new List<string>();var answers=new List<string>();
            try{
                var store=new Profiles(path);store.Selected=store.All[c.Build-1];store.Save();
                Lens lens=null;
                try{
                    lens=new Lens(false,true,path);
                    bool standIns=false;
                    foreach(var s in c.Steps){
                        if(s.Seed!=null){
                            foreach(var key in s.Seed)
                                if(!Seed(lens,model,key)){worst=Result.Broken;notes.Add("line "+s.Line+": seed refused for "+Name(key));}
                            answers.Add("line "+s.Line+" seed "+Names(s.Seed)+": pending "+Names(lens.TestBuild.Inventory.Pending));
                            continue;
                        }
                        Answer a;string said;
                        if(!s.Press){
                            if(s.Json!=null){
                                var problem=Import(lens,model,s);
                                if(problem!=null){worst=Result.Broken;notes.Add("line "+s.Line+": "+problem);break;}
                                said="import "+Path.GetFileName(s.Json)+" set "+s.Set+(s.Old?" old":"");
                            }else if(s.Restart){
                                // A real exit saves gear (Lens.Dispose); the new Lens loads it from disk.
                                lens.Dispose();lens=null;
                                Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
                                lens=new Lens(false,true,path);
                                said="restart";
                            }else{
                                Select(lens,s.Select);
                                said="build "+s.Select;
                            }
                            a=new Answer();State(lens,a);
                            answers.Add("line "+s.Line+" "+said+": pending "+a.Get("pending")+", stored "+StoredText(a)+", saved "+a.Get("savedcount","1").Substring(2)+" on preset 1"+
                                (a.Pending.Count==0 && lens.TestBuild.Inventory.AwaitingIcon.Count==0?"":", awaiting I "+Names(lens.TestBuild.Inventory.AwaitingIcon)));
                        }else using(var frame=Load(s)){
                            var pointer=s.Auto?Tip(frame):new Point(s.X,s.Y);
                            if(pointer.IsEmpty){worst=Result.Broken;notes.Add("line "+s.Line+": no pointer found");break;}
                            a=s.Slide?Slide(lens,s,frame,pointer):Press(lens,s,frame,pointer);
                            // Stubbed OCR never saves. Stand in for the save the case expects with a
                            // sample item of that slot, so later steps see a saved slot and its baseline.
                            var expected=s.Expect.Where(e=>e.Key=="saved" && e.Value!="none").Select(e=>Key(e.Value.Split(' ')[0])).FirstOrDefault();
                            if(StubbedOcr && s.Gesture=="Alt" && expected!=null && a.Saved.Count==0){
                                bool stood=Seed(lens,model,expected);
                                standIns=true;
                                State(lens,a);
                                a.Status+="   (stub: "+(stood?"stand-in "+Name(expected)+" saved":"stand-in save refused")+")";
                            }
                            answers.Add("line "+s.Line+" "+(s.Slide?"slide "+s.Gesture:s.Gesture)+" at "+pointer.X+","+pointer.Y+": checked "+a.Checked+", saved "+a.Get("saved")+
                                ", pending "+a.Get("pending")+", read "+a.Read+(s.Gesture=="Shift"||s.Gesture=="Detail"?", panel "+a.Panel+", verdict "+a.Verdict+", worn "+a.Worn+", hint "+a.Hint:"")+
                                (a.Status==""?"":"   / "+a.Status));
                        }
                        foreach(var e in s.Expect){
                            var r=Judge(e.Key,e.Value,a,standIns);
                            if(r!=Result.Skipped)judgedLines++;
                            if(r==Result.Pass||r==Result.Skipped)continue;
                            if(Severity(r)>Severity(worst))worst=r;
                            notes.Add("line "+s.Line+" "+e.Key+": expected "+e.Value+", got "+a.Get(e.Key,e.Value)+" ("+Words[(int)r]+")");
                        }
                    }
                }finally{if(lens!=null)lens.Dispose();}
            }catch(Exception ex){
                if(ex is TargetInvocationException && ex.InnerException!=null)ex=ex.InnerException;
                worst=Result.Broken;notes.Add(ex.GetType().Name+": "+ex.Message+" "+(ex.StackTrace??"").Split('\n').FirstOrDefault());}
            finally{
                Game.Fixture=null;
                foreach(var ext in new[]{"tsv","gear","gear.lock"}){try{File.Delete(Path.ChangeExtension(path,ext));}catch(IOException){}}
            }
            bool labelled=c.Labelled;
            if(labelled && judgedLines==0 && worst==Result.Pass)worst=Result.Skipped;
            if(worst==Result.Broken)counts[(int)Result.Broken]++;
            else if(!labelled)unlabelled++;
            else counts[(int)worst]++;
            string word=worst==Result.Broken?"broken":labelled?Words[(int)worst]:"unlabelled";
            Console.WriteLine(word.PadRight(11)+c.Name+(c.Source==null?"":"   ("+c.Source+")"));
            foreach(var n in notes)Console.WriteLine("           "+n);
            if(worst!=Result.Pass || !labelled || Environment.GetEnvironmentVariable("REPLAY_VERBOSE")!=null){
                foreach(var line in answers)Console.WriteLine("           "+line);
                foreach(var o in c.Observed)Console.WriteLine("          observed live: "+o);
            }
        }
        int judged=counts[0]+counts[1]+counts[2];
        Console.WriteLine("cases "+files.Length+"  pass "+counts[0]+"  retry "+counts[1]+"  WRONG "+counts[2]+"  broken "+counts[3]+
            "  unlabelled "+unlabelled+(counts[4]>0?"  skipped "+counts[4]:"")+"  retry rate "+counts[1]+"/"+judged);
        return counts[2]==0 && counts[3]==0?0:1;
    }
    // Focused-run proof on a generated frame (no private data): a right case
    // exits 0, a case expecting the wrong slot exits 1, a bad line is broken.
    public static void SelfCheck(Action<bool,string> expect){
        string dir=Path.Combine(Path.GetTempPath(),"frostlens-replay-self-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var output=Console.Out;
        try{
            using(var frame=AltSlotChecks.Frame(1,545))frame.Save(Path.Combine(dir,"helmet.png"),ImageFormat.Png);
            // Helmet slot centre at 2560 x 1369 (AltSlotChecks.Slots[1]).
            File.WriteAllLines(Path.Combine(dir,"a.case"),new[]{"# generated","step Alt helmet.png 2137 207","expect read yes","expect saved helmet","expect pending none"});
            Console.SetOut(TextWriter.Null);
            int right=Run(dir);
            File.WriteAllLines(Path.Combine(dir,"b.case"),new[]{"step Alt helmet.png 2137 207","expect saved boots"});
            int wrong=Run(dir);
            File.Delete(Path.Combine(dir,"b.case"));
            File.WriteAllLines(Path.Combine(dir,"c.case"),new[]{"step Hover helmet.png 2137 207"});
            int broken=Run(dir);
            Console.SetOut(output);
            expect(right==0,"replay passes a right case on a generated frame");
            expect(wrong==1,"replay reports WRONG when the saved slot differs");
            expect(broken==1,"replay reports a broken case");
            V2(dir,expect);
        }finally{
            Console.SetOut(output);
            try{Directory.Delete(dir,true);}catch(IOException){}
        }
    }
    // v2 step kinds on the same generated frame and a synthetic PoB response
    // (no play, no real poe_api_response.json): Alt, slide off the item, restart,
    // import, restart, switch preset.
    const string SyntheticImport="{\"character\":{\"name\":\"Aster\",\"league\":\"Test\",\"realm\":\"poe2\",\"equipment\":["+
        "{\"inventoryId\":\"Ring\",\"baseType\":\"Iron Ring\",\"explicitMods\":[\"+30 to maximum Life\"]},"+
        "{\"inventoryId\":\"BodyArmour\",\"baseType\":\"Monastic Garb\",\"properties\":[{\"name\":\"Evasion Rating\",\"values\":[[\"279\",1]]}]}]}}";
    static void V2(string root,Action<bool,string> expect){
        string dir=Path.Combine(root,"v2");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"gear.json"),SyntheticImport);
        var output=Console.Out;
        try{
            File.WriteAllLines(Path.Combine(dir,"d.case"),new[]{"# generated",
                "step Alt ../helmet.png 2137 207","expect saved helmet",
                "slide ../helmet.png 400 400","expect read no","expect saved none","expect pending none",
                "restart","expect stored helmet alt","expect savedcount 1 1",
                "import gear.json set 1","expect stored helmet none","expect stored body import","expect stored ring1 import","expect savedcount 1 2",
                "restart","expect stored body import","expect savedcount 1 2 partial 0",
                "build 2","expect savedcount 2 0"});
            Console.SetOut(TextWriter.Null);
            int right=Run(dir);
            File.WriteAllLines(Path.Combine(dir,"e.case"),new[]{"import gear.json set 1","restart","expect stored body alt"});
            int wrong=Run(dir);
            File.Delete(Path.Combine(dir,"e.case"));
            File.WriteAllLines(Path.Combine(dir,"f.case"),new[]{"step I ../helmet.png 2137 207","slide ../helmet.png 400 400"});
            int broken=Run(dir);
            Console.SetOut(output);
            expect(right==0,"replay v2: Alt, slide, restart, import and preset switch keep the right saves");
            expect(wrong==1,"replay v2 reports WRONG when a stored source differs after restart");
            expect(broken==1,"replay v2 refuses a slide after I");
        }finally{Console.SetOut(output);}
    }
    // Save a sample item of this slot as if Alt had saved it (Build.Inspect), taking
    // the slot's icon from the last I or Alt as its baseline. No press, no OCR.
    static bool Seed(Lens lens,Model model,string key){
        var build=lens.TestBuild;
        return build.Inspect(key,model.Read(Examples.Items[StubItem[Array.IndexOf(SlotKeys,key)]],build));
    }
    static int Severity(Result r){return r==Result.Pass||r==Result.Skipped?0:r==Result.Retry?1:2;}
}
