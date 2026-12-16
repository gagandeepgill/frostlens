using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

// The PoB build link per preset survives a restart. Only the file path is
// kept, in its own file beside profiles.tsv (an older FrostLens would reject
// unknown lines in profiles.tsv). The build itself is read again at each start,
// so a newer save of the same file is picked up without linking again.
static class PobLink {
    public static string FileFor(string profiles){
        return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(profiles)),
            Path.GetFileNameWithoutExtension(profiles)+".pob-link.tsv");
    }
    // Preset name to path. A bad line is skipped, never fatal: the worst case
    // is a preset that shows "not linked" until it is linked again.
    public static Dictionary<string,string> Read(string file){
        var links=new Dictionary<string,string>();
        if(!File.Exists(file))return links;
        foreach(var line in File.ReadAllLines(file)){
            var p=line.Split('\t');
            if(p.Length!=2 || p[0].Length==0 || !Path.IsPathRooted(p[1]) ||
                !p[1].EndsWith(".xml",StringComparison.OrdinalIgnoreCase))continue;
            links[p[0]]=p[1];
        }
        return links;
    }
    public static string[] Lines(IEnumerable<Build> builds){
        return builds.Where(b=>b.PobPath!=null && b.Name.IndexOf('\t')<0)
            .Select(b=>b.Name+"\t"+b.PobPath).ToArray();
    }
    public static void Write(string file,string[] lines){
        if(File.Exists(file) && File.ReadAllLines(file).SequenceEqual(lines))return;
        if(lines.Length==0){if(File.Exists(file))File.Delete(file);return;}
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var tmp=file+"."+Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp,lines);
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }

    // What the tray says about a saved build: header fields only.
    public sealed class Info {
        public string Name,Class,Tree;
        public int Level;
        public DateTime Saved;
    }
    public static Info Describe(string path){
        var info=new Info{Name=Path.GetFileNameWithoutExtension(path),Saved=File.GetLastWriteTimeUtc(path)};
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null};
        using(var reader=XmlReader.Create(path,settings)){
            while(reader.Read()){
                if(reader.NodeType!=XmlNodeType.Element)continue;
                if(reader.Name=="Build" && info.Class==null){
                    int level;
                    if(int.TryParse(reader.GetAttribute("level"),out level))info.Level=level;
                    var ascend=reader.GetAttribute("ascendClassName");
                    info.Class=string.IsNullOrEmpty(ascend) || ascend=="None"?reader.GetAttribute("className")??"":ascend;
                }else if(reader.Name=="Spec" && info.Tree==null){
                    info.Tree=reader.GetAttribute("treeVersion");
                }
                if(info.Class!=null && info.Tree!=null)break;
            }
        }
        return info;
    }
    // The newest tree the pinned engine knows, from its GameVersions.lua.
    public static string LatestTree(string gameVersions){
        var m=Regex.Match(File.ReadAllText(gameVersions),@"treeVersionList\s*=\s*\{([^}]*)\}");
        var all=Regex.Matches(m.Groups[1].Value,"\"([0-9]+_[0-9]+)\"").Cast<Match>().Select(x=>x.Groups[1].Value).ToList();
        return all.Count==0?null:all.Last();
    }
    // True only when both versions parse and tree is later than latest.
    public static bool Newer(string tree,string latest){
        int[] a=Parse(tree),b=Parse(latest);
        if(a==null || b==null)return false;
        return a[0]!=b[0]?a[0]>b[0]:a[1]>b[1];
    }
    static int[] Parse(string v){
        var m=v==null?null:Regex.Match(v,"^([0-9]+)_([0-9]+)$");
        return m==null || !m.Success?null:new[]{int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value)};
    }
    public static string Age(TimeSpan span){
        if(span<TimeSpan.FromMinutes(1))return "just now";
        if(span<TimeSpan.FromHours(1))return (int)span.TotalMinutes+" min ago";
        if(span<TimeSpan.FromDays(1))return (int)span.TotalHours+" h ago";
        int days=(int)span.TotalDays;
        return days==1?"1 day ago":days+" days ago";
    }
    public static string Line(Info info,DateTime now){
        var who=(info.Class+" "+(info.Level>0?info.Level.ToString():"")).Trim();
        return "PoB: "+info.Name+(who.Length>0?" · "+who:"")+" · saved "+Age(now-info.Saved);
    }
    // PoB's own exe when the build sits in a portable copy's Builds folder.
    public static string PobExe(string build){
        var builds=Path.GetDirectoryName(build);
        if(!string.Equals(Path.GetFileName(builds),"Builds",StringComparison.OrdinalIgnoreCase))return null;
        var exe=Path.Combine(Path.GetDirectoryName(builds),"Path of Building-PoE2.exe");
        return File.Exists(exe)?exe:null;
    }
    // Folders the link dialog looks in: the current link's folder, PoB 2's
    // Builds folder in Documents, then the Builds folder of a portable PoB 2
    // (its exe beside Builds) in FrostLens's own folder or up to two folders
    // above it, where the PC install keeps it. Without them the dialog opened
    // in the folder FrostLens was started from (C:\Windows\System32).
    public static string[] BuildFolders(string linked,string documents,string appBase){
        var folders=new List<string>();
        if(linked!=null)folders.Add(Path.GetDirectoryName(linked));
        if(documents!=null)folders.Add(Path.Combine(documents,"Path of Building (PoE2)","Builds"));
        var dir=appBase==null?null:new DirectoryInfo(appBase.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
        for(int up=0;up<3 && dir!=null;up++,dir=dir.Parent){
            DirectoryInfo[] subs;
            try{subs=dir.GetDirectories();}catch(Exception){continue;}
            foreach(var sub in subs.OrderBy(d=>d.Name,StringComparer.OrdinalIgnoreCase)){
                string builds=Path.Combine(sub.FullName,"Builds");
                if(File.Exists(Path.Combine(sub.FullName,"Path of Building-PoE2.exe")) && Directory.Exists(builds))folders.Add(builds);
            }
        }
        return folders.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    // The newest save in those folders, so linking is usually Open. A folder
    // that can't be listed is skipped.
    public static string NewestSave(IEnumerable<string> folders){
        return folders.Where(d=>d!=null && Directory.Exists(d))
            .SelectMany(d=>{try{return Directory.GetFiles(d,"*.xml");}catch(Exception){return new string[0];}})
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }
    // Remembers the linked save's file time, so FrostLens reads the save again
    // only when PoB wrote it since the last look. One file-time call per look.
    public sealed class Watch {
        string path;
        DateTime at;
        public bool Changed(string file){
            DateTime now;
            try{now=File.GetLastWriteTimeUtc(file);}catch(Exception){return false;}
            if(string.Equals(file,path,StringComparison.OrdinalIgnoreCase) && now==at)return false;
            path=file;at=now;
            return true;
        }
        // After a read that failed (PoB still writing), look again next time.
        public void Forget(){path=null;}
    }
    // Where the dialog starts when no folder holds a save yet: the first
    // folder that exists, else Documents. Never left to Windows.
    public static string StartFolder(IEnumerable<string> folders,string documents){
        return folders.FirstOrDefault(d=>d!=null && Directory.Exists(d))??documents;
    }
}

// Plain Shift judged by the linked character (owner, 15 Dec 2026, "A: my
// character judges every Shift"; picture 4 of the approved plan). Swap when
// damage or toughness is up 2% or more and the other is not down more than
// 1%. Anything else keeps yours, with both numbers. The 2% and 1% lines are
// the plan's starting guess; the owner may change them.
static class PobJudge {
    public const double Up=2.0,Flat=1.0;
    public const string Checking="Checking with your character…";
    public sealed class Answer {
        public string Skill;
        public double Dps,Ehp;
        public bool NewItem,WornCard;
    }
    static readonly Regex map=new Regex(
        @"^PoB map · (?<worn>worn card · )?(?<new>new item · )?(?<skill>[a-zA-Z0-9 '-]{1,24})(?: \(in range\))? DPS (?<dps>[+-][0-9]+\.[0-9])% · EHP (?<ehp>[+-][0-9]+\.[0-9])%$");
    // Only the worker's own result line; anything else is no answer.
    public static Answer Parse(string text){
        var m=text==null?null:map.Match(text);
        if(m==null || !m.Success)return null;
        double dps,ehp;
        if(!double.TryParse(m.Groups["dps"].Value,System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,out dps) ||
            !double.TryParse(m.Groups["ehp"].Value,System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,out ehp))return null;
        return new Answer{Skill=m.Groups["skill"].Value.Trim(),Dps=dps,Ehp=ehp,NewItem=m.Groups["new"].Success,WornCard=m.Groups["worn"].Success};
    }
    public static bool Swap(double dps,double ehp){
        return dps>=Up && ehp>=-Flat || ehp>=Up && dps>=-Flat;
    }
    static string Signed(double v){
        return (v<0?"−":"+")+Math.Abs(v).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"%";
    }
    public static string Numbers(Answer a){
        return a.Skill+" damage "+Signed(a.Dps)+" · toughness "+Signed(a.Ehp);
    }
    // The banner's reason line for the character's answer.
    public static string Detail(Answer a,bool swap,string veto){
        if(veto!=null)return a.Skill+" damage "+Signed(a.Dps)+", but you'd lose "+veto+".";
        if(swap)return Numbers(a)+".";
        if(Math.Abs(a.Dps)<Flat && Math.Abs(a.Ehp)<Flat)return "No real difference: "+Numbers(a)+".";
        if(Math.Max(a.Dps,a.Ehp)>=Flat && Math.Min(a.Dps,a.Ehp)<=-Flat)return "A trade: "+Numbers(a)+".";
        if(Math.Max(a.Dps,a.Ehp)<Flat)return "Worse for you: "+Numbers(a)+".";
        return "Too small a gain: "+Numbers(a)+".";
    }
    // What Path of Building can't price keeps a veto: movement speed, Spirit
    // and attributes (other gear may need them), and a spare whose
    // requirements nothing has checked. Rarity is not read by FrostLens.
    static readonly string[] vetoKeys={"Move speed","Spirit","Strength","Dexterity","Intelligence","All attributes"};
    public static string Veto(Reference worn,Reference spare,GearPick pick,bool newItem){
        foreach(var key in vetoKeys){
            decimal have=Number(worn.Get(key)),get=Number(spare.Get(key));
            if(have<0 || get<0 || get>=have)continue;
            string unit=(worn.Get(key)??"").EndsWith("%")?"%":"";
            string name=key=="Move speed"?"movement speed":key=="Spirit"?"Spirit":key.ToLowerInvariant();
            return (have-get).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+unit+" "+name;
        }
        // A new card's attributes are checked by the worker against the character.
        if(!newItem && pick!=null && pick.Action=="Check candidate requirements first")return "the chance to wear it now (requirements unknown)";
        return null;
    }
    // Missing means none; unreadable means don't use (-1).
    static decimal Number(string v){
        if(v==null)return 0;
        decimal d;
        return decimal.TryParse(v.TrimEnd('%'),System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture,out d)?d:-1;
    }
    // wornSlot: set when PoB wore the worn item from this card, because the
    // save has other gear there (a gear change since the last import).
    public static string By(string character,string wornSlot=null){
        return "Judged by Path of Building with your "+(string.IsNullOrEmpty(character)?"character":character)+
            (wornSlot==null?"":" · your "+Reference.Label(wornSlot)+" from this card");
    }
    // "Level 70 Deadeye, saved 2 days ago" from the linked save's header.
    public static string Character(PobLink.Info info,DateTime now){
        var who=((info.Level>0?"Level "+info.Level:"")+" "+info.Class).Trim();
        return (who.Length>0?who+", ":"")+"saved "+PobLink.Age(now-info.Saved);
    }
    // While the character is asked: the priority answer below is only a hint.
    public const string Meanwhile="Until it answers, this is your priorities' answer.";
    // A plain Shift the character did not judge, said plainly (16 Dec 2026:
    // a fallback must never pass as the character's verdict).
    public const string NoLink="no character linked";
    public static string NotJudged(string why){
        return "Your priorities' answer · "+(why==NoLink?why:"not judged by your character: "+why);
    }
    // The worker's two plain answers (pob_swap.py), and FrostLens's own for a
    // linked save it can't use (not found, unreadable, newer passive tree).
    public const string WornNotSaved="PoB plain · worn item not in saved character",SpareNotProven="PoB plain · spare not proven",
        Needs="PoB plain · attributes too low for the spare",Unlinked="PoB plain · save unusable";
    // Why the character's answer is missing, for NotJudged.
    public static string Fallback(string answer,string slot){
        return answer==WornNotSaved?"your worn "+Reference.Label(slot)+" isn't in your save and its card couldn't be checked":
            answer==SpareNotProven?"a row on the spare couldn't be checked":
            answer==Needs?"your saved character can't wear the spare yet":
            answer==Unlinked?"your saved character can't be read (see the tray)":"Path of Building didn't answer";
    }
    // The press log's word for any worker reply: no numbers or names.
    public static string Kind(string answer){
        var a=Parse(answer);
        return a==null?Reason(answer):a.WornCard?"answer, worn from its card":"answer";
    }
    public static string Reason(string answer){
        return answer==WornNotSaved?"worn not in save":answer==SpareNotProven?"spare not proven":answer==Needs?"attributes too low":answer==Unlinked?"save unusable":"PoB unavailable";
    }
}
