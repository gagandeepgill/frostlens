using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Text.RegularExpressions;

// Only the selected character response. No inventory, credentials or game files.
sealed class Equipment {
#pragma warning disable 0649 // Deserialized fields.
    [DataContract] sealed class Response {
        [DataMember] public Character character;
    }
    [DataContract] sealed class Character {
        [DataMember] public string name,realm,league;
        [DataMember] public Gear[] equipment;
        [DataMember] public object[] skills;
        public bool Poe2 {
            get{return realm=="poe2" || (skills!=null && (realm=="pc" || realm=="xbox" || realm=="sony"));}
        }
    }
    [DataContract] sealed class Gear {
        [DataMember] public string inventoryId,name,baseType,typeLine;
        [DataMember] public bool? identified;
        [DataMember] public Property[] properties,requirements;
        [DataMember] public string[] implicitMods,explicitMods,craftedMods,runeMods,enchantMods,fracturedMods;
    }
    [DataContract] sealed class Property {
        [DataMember] public string name;
        [DataMember] public object[][] values;
        public string Row(){
            if(values==null || values.Length==0 || values.Any(v=>v==null || v.Length<1 || !(v[0] is string)))return "";
            return Plain(name)+": "+string.Join(", ",values.Select(v=>(string)v[0]));
        }
    }

#pragma warning restore 0649
    static readonly Dictionary<string,string> slots=new Dictionary<string,string>{
        {"Weapon","bows"},{"Offhand","quivers"},{"Helm","helmets"},{"BodyArmour","body armours"},
        {"Gloves","gloves"},{"Boots","boots"},{"Belt","belts"},{"Amulet","amulets"},{"Ring","rings"},{"Ring2","rings"}
    };
    const int Limit=4*1024*1024;
    readonly Dictionary<string,Reference> found=new Dictionary<string,Reference>();
    // Positions with an item the import could not use, and why.
    readonly Dictionary<string,string> unread=new Dictionary<string,string>();
    readonly string character,source;
    readonly int weaponSet;
    Equipment(Character c,int set){
        weaponSet=set;
        character=c.name+(string.IsNullOrWhiteSpace(c.league)?"":"   /   "+c.league);
        // Display rejects control characters, so a tab cannot occur inside a field.
        source=string.Join("\t","Set "+set,c.name,c.league,c.realm);
    }
    public int Count {get{return found.Count;}}
    public string Source {get{return source;}}
    // Linked keywords arrive as [Life] or [Evasion|Evasion Rating].
    static string Plain(string value){
        return Regex.Replace(value??"", @"\[(?:[^\[\]|]{1,80}\|)?([^\[\]|]{1,80})\]", "$1");
    }
    static string Display(string name){
        return new string((name??"").Where(c=>!char.IsControl(c) && char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(55).ToArray()).Trim();
    }
    public static Equipment Read(Stream file,Model model,int weaponSet=1){
        if(weaponSet!=1 && weaponSet!=2)throw new ArgumentOutOfRangeException("weaponSet");
        if(file.Length<2 || file.Length>Limit)throw new InvalidDataException();
        var quotas=new XmlDictionaryReaderQuotas{MaxDepth=40,MaxArrayLength=Limit,MaxStringContentLength=Limit};
        Response response;
        using(var reader=JsonReaderWriterFactory.CreateJsonReader(file,quotas)){
            response=(Response)new DataContractJsonSerializer(typeof(Response)).ReadObject(reader);
            if(reader.Read())throw new InvalidDataException();
        }
        var c=response==null?null:response.character;
        if(c==null || !c.Poe2 || c.equipment==null || c.equipment.Length>256 ||
            Display(c.name)=="" || c.name!=Display(c.name) || (c.league!=null && c.league!=Display(c.league)))
            throw new InvalidDataException();
        var result=new Equipment(c,weaponSet);
        var seen=new HashSet<string>();
        foreach(var g in c.equipment){
            string slot;
            if(g==null || string.IsNullOrEmpty(g.inventoryId))throw new InvalidDataException();
            string id=g.inventoryId;
            if(weaponSet==2){
                if(id=="Weapon" || id=="Offhand")continue;
                if(id=="Weapon2")id="Weapon";
                if(id=="Offhand2")id="Offhand";
            }
            if(!slots.TryGetValue(id,out slot))continue;
            if(!seen.Add(id))throw new InvalidDataException();
            var basis=Display(Plain(g.baseType??g.typeLine));
            if(g.identified==false){result.unread[id]="unidentified";continue;}
            if(!model.KnownBase(basis,slot)){result.unread[id]=basis==""?"no base type":"unknown base "+basis;continue;}
            var name=Display(g.name);
            var item=new Item{Slot=slot,Base=basis,Name=name==""?basis:name};
            if(g.requirements!=null && g.requirements.Length>0)
                item.Needs=Requirements.Parse(g.requirements.Select(p=>p==null?"":p.Row()));
            if(g.properties!=null)
                foreach(var p in g.properties)if(p!=null)item.Properties.Add(p.Row());
            foreach(var mods in new[]{g.implicitMods,g.explicitMods,g.craftedMods,g.runeMods,g.enchantMods,g.fracturedMods}){
                if(mods==null)continue;
                // One entry can hold two modifier lines separated by a newline.
                foreach(var entry in mods){
                    if(string.IsNullOrWhiteSpace(entry) || entry.Length>512)continue;
                    foreach(var mod in entry.Split('\n'))
                        if(!string.IsNullOrWhiteSpace(mod))item.Stats.Add(new Stat{Text=Plain(mod.Trim())});
                }
            }
            var r=Reference.Read(item);
            if(r!=null)result.found.Add(id,r);
            else result.unread[id]="rolls not readable";
        }
        // The swap set says nothing about the weapon held in set 1.
        if(weaponSet==2)
            foreach(var id in new[]{"Weapon","Offhand"})
                if(!seen.Contains(id))result.unread[id]="no swap weapon";
        if(result.Count==0)throw new InvalidDataException();
        return result;
    }
    static string Position(string id){return id=="Ring2"?"rings2":slots[id];}
    // PoB writes the file only when the player imports there.
    public static readonly TimeSpan OldAfter=TimeSpan.FromHours(1);
    public static bool Old(DateTime savedUtc,DateTime nowUtc){return nowUtc-savedUtc>OldAfter;}
    static string Age(TimeSpan age){
        if(age<TimeSpan.FromMinutes(1))return "just now";
        if(age<TimeSpan.FromHours(1))return (int)age.TotalMinutes+" min ago";
        if(age<TimeSpan.FromHours(48))return (int)age.TotalHours+" h ago";
        return (int)age.TotalDays+" days ago";
    }
    static string Saved(DateTime savedUtc,DateTime nowUtc){
        var local=savedUtc.ToLocalTime();
        var day=local.Date==nowUtc.ToLocalTime().Date?"today":local.ToString("d MMM",System.Globalization.CultureInfo.InvariantCulture);
        var text="File saved "+local.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture)+" "+day+" ("+Age(nowUtc-savedUtc)+")";
        return Old(savedUtc,nowUtc)?text+". If you changed gear since, import again in PoB first.":text;
    }
    public string Preview(Build build,DateTime? savedUtc=null,DateTime? nowUtc=null){
        var lines=new List<string>{character};
        if(savedUtc!=null)lines.Add(Saved(savedUtc.Value,nowUtc??DateTime.UtcNow));
        lines.AddRange(new[]{"",Count+" of 10 positions matched for "+build.Name+" (weapon set "+weaponSet+").",""});
        if(build.LastImportKey!=null && build.LastImportKey!=source)
            lines.Add("Previous import   /   "+Build.ImportLabel(build.LastImportKey));
        var cleared=build.OthersClearedBy(source).ToArray();
        if(cleared.Length==0)lines.Add("Other presets keep their saves.");
        else{
            lines.Add("Different character: other presets lose the previous character’s saves.");
            foreach(var other in cleared){
                int alt=other.AltOnlyCount,imported=other.ImportedNotPendingCount;
                var loss=new List<string>();
                if(alt>0)loss.Add(alt+" Alt save"+(alt==1?"":"s")+" removed");
                if(imported>0)loss.Add(imported+" imported slot"+(imported==1?"":"s")+" need"+(imported==1?"s":"")+" Alt again");
                lines.Add("   "+other.Name+": "+(loss.Count==0?"nothing saved":string.Join(", ",loss)));
            }
        }
        if(build.ImportDropsLink(source))
            lines.Add("Different character: this preset’s PoB link to "+Path.GetFileName(build.PobPath)+" will be removed. Link the new character’s PoB save from the tray.");
        else if(build.PobPath!=null)lines.Add("This preset stays linked to "+Path.GetFileName(build.PobPath)+" in PoB.");
        lines.Add("");
        foreach(var pair in slots){
            var label=pair.Key=="Ring"?"Ring 1":pair.Key=="Ring2"?"Ring 2":Reference.Label(pair.Value);
            var saved=build.StoredAt(Position(pair.Key));
            Reference r;
            string reason;
            string text;
            if(found.TryGetValue(pair.Key,out r))
                text=r.Name+"   ·   "+r.Summary+(r.Needs==null?"":"   ·   Needs "+r.Needs.Summary);
            else if(unread.TryGetValue(pair.Key,out reason))
                text="Not read ("+reason+"). "+(saved==null?"Nothing saved":"Keeps saved "+saved.Name+", Hold Alt again");
            else text="Empty in this file"+(saved==null?"":". Clears saved "+saved.Name);
            lines.Add(label+"    "+text);
        }
        return string.Join("\r\n",lines)+"\r\n\r\nReplace this build’s saved gear on this PC?\r\n"+
            "Positions that couldn’t be read keep their saved item until you Alt it. Import again after changing gear.";
    }
    // An old file is not proof of what is worn now: wait for the next I,
    // as after a restart.
    public void Apply(Build build,bool old=false){
        if(build.Custom)throw new InvalidOperationException();
        build.ReplaceGear(found.Values.Where(r=>r.Slot!="rings"),
            found.ContainsKey("Ring")?found["Ring"]:null,found.ContainsKey("Ring2")?found["Ring2"]:null,
            unread.Keys.Select(Position));
        if(old)build.Inventory.AwaitingIcon.UnionWith(found.Keys.Select(Position));
        build.SetImport(source);
    }
}
