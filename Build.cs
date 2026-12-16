using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;

partial class Build {
    public string Name, Want="", Avoid="", Gear="";
    public bool Crit, Hybrid, Custom, Mid;
    // Explicit confirmation for this session. Gear alone cannot prove a passive.
    public bool StageConfirmed;
    Dictionary<string,Reference> references=new Dictionary<string,Reference>();
    // A fresh observation takes precedence while tracking is on. Keep the
    // user's original manual or PoB reference available when they turn it off.
    Dictionary<string,Reference> tracked=new Dictionary<string,Reference>();
    // Keep invalidation of the fallback separate from the current automatic read.
    HashSet<string> stale=new HashSet<string>();
    public Inventory Inventory=new Inventory();
    // Presets share a change notification, never another preset's gear.
    List<Build> presets;
    string sourceKey;
    public string PobPath,PobRevision;
    public string LastImportKey {get;private set;}
    public static string ImportLabel(string key){
        return key==null?null:string.Join("   /   ",key.Split('\t').Where(s=>s.Length>0));
    }
    public string Source {get{return ImportLabel(sourceKey);}}
    public bool DifferentImport {get{return sourceKey!=null && sourceKey!=LastImportKey;}}
    public string LoadoutLabel {get{
        return Source==null?"":(DifferentImport?"Different import   /   ":"")+Source;
    }}
    // An import key is "Set n", name, league and realm. The weapon set is
    // not part of who the character is (owner, 15 Dec 2026).
    public static string Character(string key){
        if(key==null)return null;
        var parts=key.Split('\t');
        return parts.Length>1 && parts[0].StartsWith("Set ",StringComparison.Ordinal)?string.Join("\t",parts.Skip(1)):key;
    }
    // A preset that was never imported has no known character: it keeps its
    // saves and takes the imported character as its own.
    bool ClearedBy(string source){
        return !Custom && LastImportKey!=null && Character(LastImportKey)!=Character(source);
    }
    // Other presets an import of source would clear, before anything changes.
    public IEnumerable<Build> OthersClearedBy(string source){
        return presets==null?Enumerable.Empty<Build>():presets.Where(other=>other!=this && other.ClearedBy(source));
    }
    public int AltOnlyCount {get{return tracked.Keys.Count(key=>!references.ContainsKey(key));}}
    public int ImportedNotPendingCount {get{return references.Keys.Count(key=>!Inventory.Pending.Contains(key));}}
    // An import keeps this preset's PoB link: since the link is remembered and
    // a newer save is picked up, dropping it only made the owner link again
    // (owner, 16 Dec 2026). Only an import of a different character than this
    // preset's last import drops it, because the link belongs to that character.
    // A preset never imported keeps its link; its character is unknown.
    public bool ImportDropsLink(string source){
        return PobPath!=null && !Custom && LastImportKey!=null && Character(LastImportKey)!=Character(source);
    }
    public void SetImport(string source){
        if(ImportDropsLink(source))PobPath=PobRevision=null;
        sourceKey=source;
        LastImportKey=source;
        if(presets==null)return;
        foreach(var other in presets){
            if(other==this || other.Custom)continue;
            if(other.LastImportKey==null){other.LastImportKey=source;continue;}
            if(!other.ClearedBy(source))continue;
            other.LastImportKey=source;
            other.Inventory.Pending.UnionWith(other.references.Keys);
            other.ClearTracked();
        }
    }
    public Requirements ConfirmedStats;
    public int Ring=1;
    string Key(string slot){return slot=="rings" && Ring==2?"rings2":slot;}
    public Build ForRing(int n){
        var draft=Snapshot();
        draft.Ring=n;
        return draft;
    }
    public Build Snapshot(){
        var draft=(Build)MemberwiseClone();
        draft.references=new Dictionary<string,Reference>(references);
        draft.Inventory=Inventory.Snapshot();
        draft.presets=null;
        draft.stale=new HashSet<string>(stale);
        draft.tracked=new Dictionary<string,Reference>(tracked);
        return draft;
    }
    public int SavedCount {
        get{return references.Keys.Union(tracked.Keys).Count(key=>At(key)!=null);}
    }
    public int PartialCount {get{return tracked.Count(pair=>pair.Value.Partial && At(pair.Key)!=null);}}
    public int CompleteCount {get{return SavedCount-PartialCount;}}
    public string SaveProgress {get{return CompleteCount+" of 10 saved"+PartialNote;}}
    string PartialNote {get{return PartialCount==0?"":"   ·   "+PartialCount+" partial";}}
    // Tray line: what is saved, then which slots need Alt by name.
    public string TrayProgress {get{
        string ask=AltAsk;
        return "Gear saved: "+CompleteCount+" of 10"+PartialNote+(ask==null?"":"   /   "+ask);}}
    public static readonly string[] Positions={"bows","quivers","helmets","body armours","gloves","boots","belts","amulets","rings","rings2"};
    // Slots waiting for Alt again first, then slots never saved; null when all
    // ten hold an item (a partial one counts: it is partial by design).
    public string AltAsk {get{
        var pending=Inventory.Pending.OrderBy(k=>k,StringComparer.Ordinal).ToArray();
        var names=pending.Concat(Positions.Where(k=>!Inventory.Pending.Contains(k) && At(k)==null).OrderBy(k=>k,StringComparer.Ordinal))
            .Select(Inventory.Label).ToArray();
        if(names.Length==0)return null;
        return (pending.Length>0?"Hold Alt again: ":"Hold Alt on: ")+string.Join(", ",names.Take(3))+(names.Length>3?" +"+(names.Length-3):"");}}
    public Reference Saved(string slot){return At(Key(slot));}
    public Reference AtPosition(string key){return At(key);}
    Reference At(string key){
        return Inventory.Pending.Contains(key)?null:Stored(key);
    }
    // A pending reference cannot be scored, but still protects against
    // replacing known stats with an incomplete reread of the same item.
    Reference Stored(string key){
        Reference value;
        if(tracked.TryGetValue(key,out value))return value;
        return references.TryGetValue(key,out value)?value:null;
    }
    public void FilterChanges(){
        Inventory.Pending.RemoveWhere(key=>Stored(key)==null);
    }
    public bool HasTracked {get{return tracked.Count>0;}}
    public bool IsTracked(string slot){return !NeedsCheck(slot) && tracked.ContainsKey(Key(slot));}
    public bool NeedsCheck(string slot){return Inventory.Pending.Contains(Key(slot));}
    public bool Restored(string slot){return Inventory.AwaitingIcon.Contains(Key(slot));}
    public Reference ConfirmedPartner(string slot){
        var saved=Saved(slot);
        return Restored(slot) || saved==null || saved.Partial?null:saved;
    }
    public bool SeenOnAlt(string slot){return !NeedsCheck(slot) && !Restored(slot) && Inventory.Inspected.Contains(Key(slot));}
    // Check the snapshot without invalidating a live reference during OCR.
    public bool IncompleteCaption(Reference next){
        if(Custom)return false;
        var previous=Stored(next.Slot);
        if(previous!=null && (previous.Partial || !next.CanTrackOver(previous)))return true;
        // A caption establishes a worn ring, never its position.
        var second=next.Slot=="rings"?Stored("rings2"):null;
        return second!=null && (second.Partial || !next.CanTrackOver(second));
    }
    public void ClearTracked(){
        StageConfirmed=false;
        ConfirmedStats=null;
        stale.UnionWith(Inventory.Pending.Where(references.ContainsKey));
        var awaiting=Inventory.AwaitingIcon.Where(references.ContainsKey).ToArray();
        tracked.Clear();
        Inventory=new Inventory();
        Inventory.AwaitingIcon.UnionWith(awaiting);
        Inventory.Pending.UnionWith(stale);
    }
    void CheckFallback(string key,Reference next){
        Reference original;
        if(!references.TryGetValue(key,out original))return;
        if(next.Same(original))stale.Remove(key);
        else stale.Add(key);
    }
    bool AcceptReading(string key,Reference next){
        if(next!=null && next.CanTrackOver(Stored(key)))return true;
        // An incomplete new reading cannot confirm the older Alt identity.
        if(Inventory.Inspected.Remove(key))Inventory.Pending.Add(key);
        return false;
    }
    public bool Track(Reference item){
        // The equipped caption doesn't say which ring position it belongs to.
        if(Custom || item==null || item.Partial || item.Slot=="rings" || !AcceptReading(item.Slot,item))return false;
        // A reading the save file could not hold is turned away unchanged.
        if(!item.Savable(false))return false;
        var previous=Stored(item.Slot);
        bool replacement=!item.Same(previous);
        if(replacement)ConfirmedStats=null;
        CheckFallback(item.Slot,item);
        if(NeedsCheck(item.Slot) || previous==null || !previous.MatchesAlt(item))
            Inventory.Inspected.Remove(item.Slot);
        Inventory.Confirm(item.Slot,replacement);
        tracked[item.Slot]=item.KeepSplit(previous);
        return true;
    }
    public bool Inspect(string position,Item item){
        if(Custom || position==null || item==null || (position=="rings2"?"rings":position)!=item.Slot)return false;
        var read=Reference.ReadWorn(item);
        if(!AcceptReading(position,read)){
            Inventory.FailedAlt.Add(position);
            return false;
        }
        if(!read.Savable(false)){
            Inventory.FailedAlt.Add(position);
            return false;
        }
        var previous=Stored(position);
        bool replacement=!read.Same(previous);
        if(replacement)ConfirmedStats=null;
        CheckFallback(position,read);
        tracked[position]=read.KeepSplit(previous);
        // A centered card can hide the new icon. Do not carry the old
        // item's baseline forward when the equipment changed.
        Inventory.Confirm(position,previous!=null && replacement);
        if(read.Partial)Inventory.Inspected.Remove(position);
        else Inventory.Inspected.Add(position);
        item.ReadyToCompare=position!="rings" && position!="rings2" && read.CanIdentify;
        item.Changes=new string[0];item.Comparison=null;
        item.Focus="Equipped "+Inventory.Label(position)+(read.Partial?"  ·  Partial":"  ·  Tracked");
        item.Why=read.Partial?"Only clear values saved. Recheck before swapping.":"This item is the reference for your next comparison.";
        return true;
    }
    public bool Remember(Reference r){
        if(r==null || !r.Savable(true))return false;
        string key=Key(r.Slot);
        ConfirmedStats=null;
        Inventory.Reset(key);
        stale.Remove(key);
        tracked.Remove(key);
        references[key]=r;
        return true;
    }
#if TEST
    // Puts a reading in memory past the doors, to prove the save backstop.
    public void TestStore(string key,Reference r){references[key]=r;}
#endif
    public Reference StoredAt(string key){return Stored(key);}
    public void ReplaceGear(IEnumerable<Reference> pieces,Reference first,Reference second,IEnumerable<string> keep=null){
        var next=pieces.ToDictionary(r=>r.Slot);
        if(first!=null)next["rings"]=first;
        if(second!=null)next["rings2"]=second;
        // A piece the save file could not hold is treated like an unread
        // position: the saved item stays, pending the next Alt.
        var refused=next.Where(p=>!p.Value.Savable(true)).Select(p=>p.Key).ToArray();
        foreach(var key in refused)next.Remove(key);
        keep=(keep??Enumerable.Empty<string>()).Concat(refused).ToArray();
        // A position the import could not read keeps its saved item, but
        // only as a pending identity until the next Alt confirms it.
        var keptManual=new Dictionary<string,Reference>();
        var keptTracked=new Dictionary<string,Reference>();
        foreach(var key in (keep??Enumerable.Empty<string>()).Where(k=>!next.ContainsKey(k))){
            Reference value;
            if(tracked.TryGetValue(key,out value))keptTracked[key]=value;
            else if(references.TryGetValue(key,out value))keptManual[key]=value;
        }
        ClearTracked();
        stale.Clear();
        Inventory.AwaitingIcon.Clear();
        Inventory.Pending.Clear();
        references=next;
        foreach(var pair in keptManual){references[pair.Key]=pair.Value;Inventory.Pending.Add(pair.Key);}
        foreach(var pair in keptTracked){tracked[pair.Key]=pair.Value;Inventory.Pending.Add(pair.Key);}
        sourceKey=null;
        if(!next.ContainsKey("rings") && next.ContainsKey("rings2"))Ring=2;
        else if(!next.ContainsKey("rings2"))Ring=1;
    }
    public void Forget(string slot){
        string key=Key(slot);
        ConfirmedStats=null;
        Inventory.Reset(key);
        stale.Remove(key);
        tracked.Remove(key);
        references.Remove(key);
    }
    public Build(string name){Name=name;}
    public static List<Build> Defaults(){
        var presets=new List<Build>{
            new Build("Ice Shot · Early"),
            new Build("Ice Shot · Midgame"){Mid=true},
            new Build("Ice Shot · Hybrid"){Hybrid=true},
            new Build("Ice Shot · Critical"){Crit=true}
        };
        foreach(var build in presets)build.presets=presets;
        return presets;
    }
    static bool Includes(string text,string csv){
        string key=Regex.Replace(text.ToLowerInvariant(),"[^a-z]","");
        return csv.ToLowerInvariant().Split(',').Any(part=>{
            var word=Regex.Replace(part,"[^a-z]","");
            return word.Length>=2 && key.Contains(word);
        });
    }
    public bool Accepts(string slot){
        return Gear.Trim().Length==0||Gear.Split(',').Any(part=>{
            var word=part.Trim().ToLowerInvariant();
            return word.Length>=2 && (slot==word || slot==word+"s" || slot=="body armours" && new[]{"body armor","chest","chestpiece"}.Contains(word));
        });
    }
    public Kind ColorFor(string s,string slot,bool supported){
        if(Targets.Penalty(s))return Kind.Low;
        if(Custom){
            if(Includes(s,Avoid))return Kind.Low;
            if(Accepts(slot)&&Includes(s,Want))return Kind.Key;
            return Kind.Other;
        }
        if(!supported)return Kind.Other;
        var kind=Model.Grade(s,Crit);
        if(kind==Kind.Low)return kind;
        if(s.IndexOf("energy shield",StringComparison.OrdinalIgnoreCase)>=0 && Hybrid)return Kind.Defense;
        if(slot=="helmets" && Hybrid && s.IndexOf("intelligence",StringComparison.OrdinalIgnoreCase)>=0)return Kind.Key;
        if(Mid && slot=="quivers" && s.IndexOf("projectile speed",StringComparison.OrdinalIgnoreCase)>=0)return Kind.Key;
        if(slot=="amulets" && s.IndexOf("spirit",StringComparison.OrdinalIgnoreCase)>=0&&!Targets.EnoughSpirit(s))return Kind.Flex;
        if(slot=="belts" && s.IndexOf("strength",StringComparison.OrdinalIgnoreCase)>=0)return Kind.Key;
        return kind;
    }
    public string Description {get{
        if(Custom)return "Your own rules";
        if(Mid)return "Quiver damage and speed";
        if(Hybrid)return "Energy shield and evasion";
        if(Crit)return "Optional crit setup";
        return "Life, evasion and resists";
    }}
    public override string ToString(){return Name;}
}

partial class Profiles {
    public List<Build> All=Build.Defaults();
    public Build Selected;
    readonly string path;
    public bool LoadError;
    public Profiles(string file){
        path=file;
        LoadGear();
        Selected=All[0];
        if(!File.Exists(path)){RestoreLinks();return;}
        try{
            var lines=File.ReadAllLines(path);
            foreach(var line in lines.Skip(1)){
                var p=line.Split('\t');
                if(p.Length!=4 || p[0].Length==0 || p[1].Length==0 || All.Any(b=>b.Name==p[0]))throw new InvalidDataException();
                All.Add(new Build(p[0]){Want=p[1],Avoid=p[2],Gear=p[3],Custom=true});
            }
            Selected=All.FirstOrDefault(b=>b.Name==lines.First())??All[0];
        }catch(Exception){LoadError=true;}
        RestoreLinks();
    }
    public void Save(){
        SaveGear();
        if(LoadError)throw new IOException("Could not read existing profiles. Original kept.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tmp=path+"."+Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp,new[]{Selected.Name}.Concat(All.Where(b=>b.Custom).Select(b=>string.Join("\t",b.Name,b.Want,b.Avoid,b.Gear))));
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    // Paths only; Lens checks each file (revision, tree) before using it.
    void RestoreLinks(){
        if(path==null)return;
        try{
            var links=PobLink.Read(PobLink.FileFor(path));
            foreach(var b in All){
                string linked;
                if(links.TryGetValue(b.Name,out linked))b.PobPath=linked;
            }
        }catch(Exception){/* An unreadable link file only means not linked. */}
    }
    public void SaveLinks(){
        if(path==null)return;
        PobLink.Write(PobLink.FileFor(path),PobLink.Lines(All));
    }
}
