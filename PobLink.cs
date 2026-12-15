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
    // Folders the link dialog looks in for the newest save: the current
    // link's folder, then PoB 2's default Builds folder in Documents.
    public static string NewestSave(IEnumerable<string> folders){
        return folders.Where(d=>d!=null && Directory.Exists(d))
            .SelectMany(d=>Directory.GetFiles(d,"*.xml"))
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }
}
