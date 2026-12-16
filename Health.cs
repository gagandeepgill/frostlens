using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Tray health (owner, 16 Dec 2026, "Go, as mocked"): the first tray line says
// "Ready" or how many things need the owner, the line that is the problem turns
// amber, and the tray icon turns amber while anything does. Pure: facts in,
// lines and level out. Lens fills the facts from flags it already holds, at
// start, when the menu opens and from events it already has. No timer, no
// capture, no file read (the last-session row reads the press log once at start).
//
// Amber: an unreadable gear file, slots waiting for Alt or never saved, an Ice
// Shot preset with no PoB link or an unusable one, a character helper that did
// not start, and a check turned off or paused. Never amber: character age,
// partial saves, kept misses, an unclean last close, display ticks, custom builds.
sealed class Health {
    internal sealed class Facts {
        public bool GearError,Custom,Paused,AltOn=true,ShiftOn=true,IOn=true,TrackOn=true;
        // Build.AltAsk: "Hold Alt again: boots, quiver", or null when all ten are saved.
        public string AltAsk;
        public bool Linked,LinkUsable=true,HelperFailed;
        // The PoB line the tray shows (CheckLink), used to name an unusable link.
        public string PobLine;
    }
    // Short texts in menu order; the first one names the tray hover.
    public readonly List<string> Problems=new List<string>();
    public bool GearAmber,PobAmber;
    // Rows that exist only while they are a problem.
    public string Checks,Helper;
    public bool NeedsYou {get{return Problems.Count>0;}}
    public string Headline {get{
        int n=Problems.Count;
        return "FrostLens   /   "+(n==0?"Ready":n==1?"1 thing needs you":n+" things need you");
    }}
    public string Hover {get{return NeedsYou?"Needs you: "+Problems[0]:null;}}
    public const string HelperRow="Character helper did not start   /   restart FrostLens";

    public static Health Of(Facts f){
        var h=new Health();
        if(f.Paused)h.Checks="Paused   /   untick Pause all item checks below";
        else{
            var off=new List<string>();
            if(!f.AltOn)off.Add("Alt");
            if(!f.ShiftOn)off.Add("Shift");
            // With tracking off the I tick is greyed: name tracking only.
            if(!f.IOn && f.TrackOn)off.Add("I");
            if(!f.TrackOn)off.Add("tracking");
            if(off.Count>0)h.Checks="Off: "+string.Join(", ",off)+"   /   tick "+(off.Count==1?"it":"them")+" below";
        }
        if(h.Checks!=null)h.Problems.Add(Short(h.Checks));
        if(f.GearError){h.GearAmber=true;h.Problems.Add("Gear file unavailable");}
        else if(!f.Custom && f.AltAsk!=null){h.GearAmber=true;h.Problems.Add(f.AltAsk);}
        if(!f.Custom){
            if(!f.Linked){h.PobAmber=true;h.Problems.Add("PoB not linked");}
            else if(!f.LinkUsable){h.PobAmber=true;h.Problems.Add(Short(Unprefixed(f.PobLine)??"PoB link unusable"));}
            else if(f.HelperFailed){h.Helper=HelperRow;h.Problems.Add(Short(HelperRow));}
        }
        return h;
    }
    static string Short(string row){int at=row.IndexOf("   /   ",StringComparison.Ordinal);return at<0?row:row.Substring(0,at);}
    static string Unprefixed(string line){return line==null?null:line.StartsWith("PoB: ")?line.Substring(5):line;}

    // A pop-up once per problem per run, only for faults that happen by
    // themselves: the linked character file and the helper. (The gear file has
    // its own pop-ups.) Null when the line is not one of them.
    internal static string[] LinkBalloon(string pobLine,string file){
        if(pobLine==null)return null;
        string name=Path.GetFileName(file??"");
        if(pobLine.Contains(" not found"))
            return new[]{"Character file not found","Shift uses your priorities until "+name+" is linked again. Open the FrostLens tray menu."};
        if(pobLine.Contains("could not be read"))
            return new[]{"Character file could not be read","Shift uses your priorities until "+name+" is saved again in PoB. Open the FrostLens tray menu."};
        if(pobLine.Contains("newer passive tree"))
            return new[]{"Character file is newer than FrostLens","Shift uses your priorities until FrostLens reads that passive tree. Open the FrostLens tray menu."};
        return null;
    }
    internal static readonly string[] HelperBalloon={"Character helper did not start",
        "Shift uses your priorities, not your character. Restart FrostLens from the tray."};

    // The last run, from the end of the press log: its exit line, or that it
    // did not write one. Read once at start, before this run writes its own.
    internal sealed class Session {public bool Clean,Counted;public int Presses,Missed;}
    static readonly Regex exit=new Regex(@"^exit(, (\d+) presses, \d+ read, (\d+) missed)?$");
    internal static Session LastSession(IEnumerable<string> lines){
        Session last=null;
        foreach(var line in lines){
            // "2026-12-16 13:40:01.511 " then the text.
            if(line.Length<25 || line[23]!=' ')continue;
            string text=line.Substring(24);
            var m=exit.Match(text);
            if(m.Success){
                last=new Session{Clean=true,Counted=m.Groups[1].Success};
                if(last.Counted){last.Presses=int.Parse(m.Groups[2].Value);last.Missed=int.Parse(m.Groups[3].Value);}
            }else if(text.StartsWith("start build ",StringComparison.Ordinal))last=new Session();
            else if(last==null)last=new Session();
        }
        return last;
    }
    internal const int TailBytes=64*1024;
    // The last 64 KB is enough: a clean run ends with its exit line, and a
    // tail with no exit line after the last start means the run did not close.
    internal static Session LastSession(string logFile){
        try{
            if(!File.Exists(logFile))return null;
            using(var f=new FileStream(logFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                long from=Math.Max(0,f.Length-TailBytes);
                f.Seek(from,SeekOrigin.Begin);
                var bytes=new byte[f.Length-from];
                int read=0,n;
                while(read<bytes.Length && (n=f.Read(bytes,read,bytes.Length-read))>0)read+=n;
                var lines=Encoding.UTF8.GetString(bytes,0,read).Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);
                // A cut first line is not a whole line.
                return LastSession(from>0?lines.Skip(1):lines);
            }
        }catch(Exception){return null;}
    }
    internal static string SessionRow(Session s,int keptMisses){
        if(s==null)return null;
        if(!s.Clean)return "Last session: did not close cleanly";
        if(!s.Counted)return "Last session: closed cleanly";
        return "Last session: "+s.Presses+" press"+(s.Presses==1?"":"es")+", "+s.Missed+" missed"+(s.Missed>0 && keptMisses>0?" kept":"");
    }
}
