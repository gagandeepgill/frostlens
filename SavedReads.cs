using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Saved reads, always on in the app (owner, 15 Dec 2026: "have it on always";
// keep-reads.txt from older builds is ignored). Each press
// hands over the crop it already took, with the pointer and what FrostLens said.
// A background task writes it as a replay case (frame.png + read.case, format in
// docs/testing/2026-12-15-saved-reads.md) under %LOCALAPPDATA%\FrostLens\reads
// and deletes the oldest beyond 200. A read that missed (see Miss) goes to
// reads\misses instead, kept apart from the rolling 200 and capped at 100, so a
// miss waits for the sweep instead of rolling away (owner, 16 Dec 2026, "Go, as
// planned" on the miss-loop plan). Nothing is captured for this, and nothing
// here touches saved gear.
sealed class SavedReads {
    public const int Keep=200,KeepMisses=100;
    public const string MissFolder="misses";
    public static readonly string DefaultRoot=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","reads");
    static readonly Regex folder=new Regex(@"^\d{8}-\d{6}-\d{3}-(i|alt|shift|detail)(-\d+)?$");
    readonly string root;
    readonly object gate=new object();
    Task last=Task.FromResult(0);
    public bool On;
    public SavedReads(string root){this.root=root;}
    public string Root {get{return root;}}
    public string Misses {get{return Path.Combine(root,MissFolder);}}

    public sealed class Read {
        public Hold Gesture;
        public DateTime At;
        public Point Pointer,Origin;   // game-window coordinates
        public Size Game;
        public string Stamp;
        public int Build;              // 1-4 for a default build, 0 for a custom one
        public Bitmap Frame;           // owned by the read once handed over
        // Why this read is a miss ("<kind> <detail>"), or null. Pin adds more.
        public readonly List<string> Missed=new List<string>();
        internal bool Handed;          // Save was called: later pins go through the writer
        internal string Dir;           // where Write put it, set on the writer task
        internal int Written;          // Missed lines already in its read.case
        public readonly List<KeyValuePair<string,string>> Observed=new List<KeyValuePair<string,string>>();
        public void Observe(string field,string value){
            if(string.IsNullOrWhiteSpace(value))return;
            Observed.RemoveAll(p=>p.Key==field);
            Observed.Add(new KeyValuePair<string,string>(field,Line(value)));
        }
    }

    // Takes ownership of read.Frame. Never throws and never waits for disk.
    public void Save(Read read){
        if(read==null)return;
        if(!On || read.Frame==null){Drop(read);return;}
        lock(gate){
            read.Handed=true;
            last=last.ContinueWith(t=>{
                try{Write(read);}catch(Exception){}
                finally{Drop(read);}
            },TaskScheduler.Default);
        }
    }
    // For checks: wait until every handed-over read is on disk.
    public void Flush(){Flush(Timeout.Infinite);}
    public bool Flush(int ms){Task t;lock(gate)t=last;return t.Wait(ms);}
    static void Drop(Read read){if(read.Frame!=null){read.Frame.Dispose();read.Frame=null;}}

    internal string Write(Read read){
        string home;
        lock(gate)home=read.Missed.Count>0?Misses:root;
        Directory.CreateDirectory(home);
        string name=FolderName(read);
        string dir=Path.Combine(home,name);
        for(int n=2;Directory.Exists(dir);n++)dir=Path.Combine(home,name+"-"+n);
        string tmp=dir+".tmp";
        if(Directory.Exists(tmp))Directory.Delete(tmp,true);
        Directory.CreateDirectory(tmp);
        try{
            read.Frame.Save(Path.Combine(tmp,"frame.png"),ImageFormat.Png);
            string text;
            lock(gate){text=CaseText(read);read.Written=read.Missed.Count;}
            File.WriteAllText(Path.Combine(tmp,"read.case"),text,new UTF8Encoding(false));
            Directory.Move(tmp,dir);
        }catch(Exception){
            try{Directory.Delete(tmp,true);}catch(Exception){}
            throw;
        }
        read.Dir=dir;
        if(home==root)Prune();else Prune(home,KeepMisses);
        return dir;
    }

    // A miss found after the read was handed over (the character's late answer).
    // Before the hand-over it only marks the read, so Write puts it with the
    // misses. After, it is queued behind the write: the folder moves to misses
    // and read.case gets the line. A read never written (no crop) stays unpinned.
    // Never throws and never waits for disk.
    public void Pin(Read read,string kind,string detail){
        if(read==null || string.IsNullOrEmpty(kind))return;
        string line=MissLine(kind,detail);
        lock(gate){
            if(read.Missed.Contains(line))return;
            read.Missed.Add(line);
            if(!read.Handed)return;
            int at=read.Missed.Count-1;
            last=last.ContinueWith(t=>{try{Move(read,line,at);}catch(Exception){}},TaskScheduler.Default);
        }
    }
    // index: the line's place in Missed; a line Write already put in read.case is not added again.
    internal void Move(Read read,string line,int index){
        string dir=read.Dir;
        if(dir==null || !Directory.Exists(dir))return;
        string home=Misses;
        if(!string.Equals(Path.GetDirectoryName(dir),home,StringComparison.OrdinalIgnoreCase)){
            Directory.CreateDirectory(home);
            string name=Path.GetFileName(dir),to=Path.Combine(home,name);
            for(int n=2;Directory.Exists(to);n++)to=Path.Combine(home,name+"-"+n);
            Directory.Move(dir,to);
            read.Dir=dir=to;
        }
        bool written;
        lock(gate)written=index<read.Written;
        if(!written)File.AppendAllText(Path.Combine(dir,"read.case"),"observed miss "+line+"\n",new UTF8Encoding(false));
        Prune(home,KeepMisses);
    }
    // Oldest first by folder name, which starts with the time of the press.
    internal void Prune(){Prune(root,Keep);}
    static void Prune(string home,int keep){
        // A folder left half-written by a crash or exit is never a read.
        foreach(var d in Directory.GetDirectories(home,"*.tmp"))
            if(folder.IsMatch(Path.GetFileNameWithoutExtension(d)))try{Directory.Delete(d,true);}catch(Exception){}
        var all=Folders(home);
        for(int i=0;i<all.Length-keep;i++){
            try{Directory.Delete(all[i],true);}catch(Exception){}
        }
    }
    string[] Folders(){return Folders(root);}
    static string[] Folders(string home){
        if(!Directory.Exists(home))return new string[0];
        return Directory.GetDirectories(home)
            .Where(d=>folder.IsMatch(Path.GetFileName(d)))
            .OrderBy(d=>Path.GetFileName(d),StringComparer.Ordinal).ToArray();
    }
    // The tick's own setting, beside the reads it keeps. Off unless "on" was written.
    public const string Setting="keep-reads.txt";
    public static bool Remembered(string root){
        try{string f=Path.Combine(root,Setting);return File.Exists(f) && File.ReadAllText(f).Trim()=="on";}
        catch(Exception){return false;}
    }
    public void Remember(bool on){
        try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,Setting),on?"on":"off");}
        catch(Exception){}
    }
    // The folder a read is written to, as the press log names it. A second read
    // in the same millisecond would get "-2", which one press at a time never does.
    internal static string FolderName(Read read){
        return read.At.ToString("yyyyMMdd-HHmmss-fff")+"-"+Gesture(read.Gesture).ToLowerInvariant();
    }
    public int Count(){try{return Folders().Length;}catch(Exception){return 0;}}
    public int MissCount(){try{return Folders(Misses).Length;}catch(Exception){return 0;}}
    // Deletes only folders FrostLens wrote, kept misses too. Returns how many could not be deleted.
    public int DeleteAll(){
        Flush();
        int left=0;
        var all=new List<string>();
        try{all.AddRange(Folders());}catch(Exception){}
        try{all.AddRange(Folders(Misses));}catch(Exception){}
        foreach(var d in all){try{Directory.Delete(d,true);}catch(Exception){left++;}}
        return left;
    }

    // Kinds of miss a read is kept for (docs/testing/2026-12-16-missed-reads.md).
    public const string AltNotSaved="alt-not-saved",AltPartial="alt-partial",ShiftNoCompare="shift-no-compare",
        ShiftCharacter="shift-character",Dropped="read-dropped",Failed="check-failed";
    internal static string MissLine(string kind,string detail){
        return string.IsNullOrWhiteSpace(detail)?kind:kind+" "+Line(detail);
    }
    // The miss a finished read shows on its own, from the fields it observed, or null.
    // Not misses: Shift with no card in view (Shift used in play), an Alt the
    // player clicked through, an Alt away from the inventory, and every I.
    internal static string[] Miss(Hold gesture,IList<KeyValuePair<string,string>> observed){
        Func<string,string> f=k=>{foreach(var p in observed)if(p.Key==k)return p.Value;return null;};
        if(gesture==Hold.Alt){
            string outcome=f("outcome"),detail=f("detail");
            if(outcome=="Not saved" && detail!=null && detail.StartsWith("Clicked during the read"))return null;
            if(outcome=="Not saved")return new[]{AltNotSaved,detail};
            if(outcome=="Partial")return new[]{AltPartial,detail};
            return null;
        }
        if(gesture==Hold.Shift || gesture==Hold.Detail){
            string cards=f("cards");
            if(cards!=null && !cards.EndsWith(", "+ShiftMiss.NoCard))return new[]{ShiftNoCompare,"cards "+cards};
        }
        return null;
    }
    // A plain Shift's late character line ("Shift character <outcome>") is a miss
    // when the character was linked and asked but did not judge the pair.
    internal static bool CharacterMissed(string outcome){
        return outcome!=null && (outcome.StartsWith("not shown") || outcome.StartsWith("priorities"));
    }

    internal static string CaseText(Read r){
        var s=new StringBuilder();
        s.Append("# Saved by the \"Keep my last 200 reads for testing\" tick. Add expect lines to label it.\n");
        s.Append("source saved read ").Append(r.At.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append('\n');
        if(!string.IsNullOrEmpty(r.Stamp))s.Append("stamp ").Append(Line(r.Stamp)).Append('\n');
        if(r.Build>=1 && r.Build<=4)s.Append("build ").Append(r.Build).Append('\n');
        else s.Append("# custom build: replay uses build 1\n");
        s.Append("step ").Append(Gesture(r.Gesture)).Append(" frame.png ")
            .Append(r.Pointer.X).Append(' ').Append(r.Pointer.Y)
            .Append(" game ").Append(r.Game.Width).Append(' ').Append(r.Game.Height)
            .Append(" at ").Append(r.Origin.X).Append(' ').Append(r.Origin.Y).Append('\n');
        foreach(var p in r.Observed)s.Append("observed ").Append(p.Key).Append(' ').Append(p.Value).Append('\n');
        // "observed", so a replay on an older build still reads the case.
        foreach(var m in r.Missed)s.Append("observed miss ").Append(m).Append('\n');
        return s.ToString();
    }
    internal static string Gesture(Hold h){
        return h==Hold.Inventory?"I":h==Hold.Detail?"Detail":h==Hold.Shift?"Shift":"Alt";
    }
    // Slot names as replay cases spell them.
    internal static string Slot(string key){
        switch(key){
            case "bows":return "bow";
            case "quivers":return "quiver";
            case "helmets":return "helmet";
            case "body armours":return "body";
            case "amulets":return "amulet";
            case "belts":return "belt";
            case "rings":return "ring1";
            case "rings2":return "ring2";
            case null:return "none";
            default:return key.Replace(' ','-');
        }
    }
    // An item's own slot: both rings read as "ring" until a worn slot is known.
    internal static string Item(string key){return key=="rings"?"ring":Slot(key);}
    internal static string Slots(IEnumerable<string> keys){
        var list=keys.Select(Slot).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
        return list.Length==0?"none":string.Join(",",list);
    }
    static string Line(string value){return Regex.Replace(value.Trim(),@"[\r\n\t]+"," ");}
}
