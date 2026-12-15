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

// "Keep my last 200 reads for testing". Remembered across restarts (keep-reads.txt
// in the reads folder; off until first ticked). When on, each press
// hands over the crop it already took, with the pointer and what FrostLens said.
// A background task writes it as a replay case (frame.png + read.case, format in
// docs/testing/2026-12-15-saved-reads.md) under %LOCALAPPDATA%\FrostLens\reads
// and deletes the oldest beyond 200. Nothing is captured for this, and nothing
// here touches saved gear.
sealed class SavedReads {
    public const int Keep=200;
    public static readonly string DefaultRoot=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","reads");
    static readonly Regex folder=new Regex(@"^\d{8}-\d{6}-\d{3}-(i|alt|shift|detail)(-\d+)?$");
    readonly string root;
    readonly object gate=new object();
    Task last=Task.FromResult(0);
    public bool On;
    public SavedReads(string root){this.root=root;}
    public string Root {get{return root;}}

    public sealed class Read {
        public Hold Gesture;
        public DateTime At;
        public Point Pointer,Origin;   // game-window coordinates
        public Size Game;
        public string Stamp;
        public int Build;              // 1-4 for a default build, 0 for a custom one
        public Bitmap Frame;           // owned by the read once handed over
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
        Directory.CreateDirectory(root);
        string name=FolderName(read);
        string dir=Path.Combine(root,name);
        for(int n=2;Directory.Exists(dir);n++)dir=Path.Combine(root,name+"-"+n);
        string tmp=dir+".tmp";
        if(Directory.Exists(tmp))Directory.Delete(tmp,true);
        Directory.CreateDirectory(tmp);
        try{
            read.Frame.Save(Path.Combine(tmp,"frame.png"),ImageFormat.Png);
            File.WriteAllText(Path.Combine(tmp,"read.case"),CaseText(read),new UTF8Encoding(false));
            Directory.Move(tmp,dir);
        }catch(Exception){
            try{Directory.Delete(tmp,true);}catch(Exception){}
            throw;
        }
        Prune();
        return dir;
    }
    // Oldest first by folder name, which starts with the time of the press.
    internal void Prune(){
        // A folder left half-written by a crash or exit is never a read.
        foreach(var d in Directory.GetDirectories(root,"*.tmp"))
            if(folder.IsMatch(Path.GetFileNameWithoutExtension(d)))try{Directory.Delete(d,true);}catch(Exception){}
        var all=Folders();
        for(int i=0;i<all.Length-Keep;i++){
            try{Directory.Delete(all[i],true);}catch(Exception){}
        }
    }
    string[] Folders(){
        if(!Directory.Exists(root))return new string[0];
        return Directory.GetDirectories(root)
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
    // Deletes only folders this tick wrote. Returns how many could not be deleted.
    public int DeleteAll(){
        Flush();
        int left=0;
        string[] all;
        try{all=Folders();}catch(Exception){return 0;}
        foreach(var d in all){try{Directory.Delete(d,true);}catch(Exception){left++;}}
        return left;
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
