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
    readonly string character,source;
    readonly int weaponSet;
    Equipment(Character c,int set){
        weaponSet=set;
        character=c.name+(string.IsNullOrWhiteSpace(c.league)?"":"   /   "+c.league);
        // Display rejects control characters, so a tab cannot occur inside a field.
        source=string.Join("\t","Set "+set,c.name,c.league,c.realm);
    }
    public int Count {get{return found.Count;}}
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
            if(g.identified==false || !model.KnownBase(basis,slot))continue;
            var name=Display(g.name);
            var item=new Item{Slot=slot,Base=basis,Name=name==""?basis:name};
            if(g.requirements!=null && g.requirements.Length>0)
                item.Needs=Requirements.Parse(g.requirements.Select(p=>p==null?"":p.Row()));
            if(g.properties!=null)
                foreach(var p in g.properties)if(p!=null)item.Properties.Add(p.Row());
            foreach(var mods in new[]{g.implicitMods,g.explicitMods,g.craftedMods,g.runeMods,g.enchantMods,g.fracturedMods}){
                if(mods==null)continue;
                foreach(var mod in mods){
                    if(string.IsNullOrWhiteSpace(mod) || mod.Length>512)continue;
                    item.Stats.Add(new Stat{Text=Plain(mod.Trim())});
                }
            }
            var r=Reference.Read(item);
            if(r!=null)result.found.Add(id,r);
        }
        if(result.Count==0)throw new InvalidDataException();
        return result;
    }
    public string Preview(Build build){
        var lines=new List<string>{character,"",Count+" of 10 positions matched for "+build.Name+" (weapon set "+weaponSet+").",""};
        if(build.LastImportKey!=source){
            if(build.LastImportKey!=null)lines.Add("Previous import   /   "+Build.ImportLabel(build.LastImportKey));
            lines.Add("Other presets keep their own imports for review. Automatic readings will clear and saved slots will need confirmation.");
            lines.Add("");
        }
        foreach(var pair in slots){
            var label=pair.Key=="Ring"?"Ring 1":pair.Key=="Ring2"?"Ring 2":Reference.Label(pair.Value);
            Reference r;
            lines.Add(label+"    "+(found.TryGetValue(pair.Key,out r)?r.Name+"   ·   "+r.Summary+(r.Needs==null?"":"   ·   Needs "+r.Needs.Summary):"No comparison"));
        }
        return string.Join("\r\n",lines)+"\r\n\r\nReplace this build’s saved gear for this session?\r\nUnmatched positions will be cleared. Import again after changing gear.";
    }
    public void Apply(Build build){
        if(build.Custom)throw new InvalidOperationException();
        build.ReplaceGear(found.Values.Where(r=>r.Slot!="rings"),
            found.ContainsKey("Ring")?found["Ring"]:null,found.ContainsKey("Ring2")?found["Ring2"]:null);
        build.SetImport(source);
    }
}
