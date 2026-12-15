using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

// A reference keeps the item identity, requirements and comparable values.
sealed partial class Reference {
    public readonly string Name,Slot;
    public readonly Requirements Needs;
    readonly string baseName;
    readonly Dictionary<string,string> numbers=new Dictionary<string,string>();
    readonly HashSet<string> ambiguous=new HashSet<string>();
    public string UnclearBonus {get;private set;}
    public bool MultiplePhysical {get{return Slot=="quivers" && ambiguous.SetEquals(new[]{"Physical to attacks"});}}
    public bool Partial {get;private set;}
    public bool Ambiguous {get{return ambiguous.Count!=0;}}
    const string Physical="Physical damage/sec", Elemental="Elemental damage/sec";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Dictionary<string,string> labels=new Dictionary<string,string>{
        {"bows","bow"},{"boots","boots"},{"rings","ring"},{"quivers","quiver"},
        {"body armours","body armour"},{"helmets","helmet"},{"amulets","amulet"},
        {"belts","belt"},{"gloves","gloves"},{"charms","charm"},
        {"life flasks","life flask"},{"mana flasks","mana flask"}
    };
    public static string Label(string slot){string label;return labels.TryGetValue(slot,out label)?label:"item";}
    Reference(Item item){Needs=item.Needs;Name=item.Name;Slot=item.Slot;baseName=item.Base;}
    public string Get(string key){string v;return numbers.TryGetValue(key,out v)?v:null;}
    void Set(string key,string value){
        if(ambiguous.Contains(key))return;
        if(numbers.Remove(key)){ambiguous.Add(key);return;}
        numbers.Add(key,value);
    }
    static readonly Dictionary<string,string> metrics=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"to maximum life","Life"},{"to strength","Strength"},{"to dexterity","Dexterity"},
        {"to intelligence","Intelligence"},{"to all attributes","All attributes"},{"to spirit","Spirit"},
        {"to level of all projectile skills","Projectile levels"},{"to level of projectile skills","Projectile levels"},
        {"to accuracy rating","Accuracy"},{"to maximum mana","Mana"}
    };
    static readonly Dictionary<string,string> percentages=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"increased movement speed","Move speed"},{"increased attack speed","Attack speed"},
        {"increased attack and cast speed","Attack speed"},
        {"increased arrow speed","Arrow speed"},{"increased projectile speed","Projectile speed"},{"increased critical hit chance","Crit increase"},
        {"increased critical hit chance for attacks","Attack crit increase"},
        {"to critical hit chance","Added crit chance"},{"to critical damage bonus","Crit bonus"},
        {"increased critical damage bonus","Crit damage increase"},
        {"increased damage with bow skills","Bow damage"},{"increased damage with bows","Bow damage"},{"increased bow damage","Bow damage"},
        {"increased projectile damage","Projectile damage"},{"increased maximum life","Life increase"},
        {"increased elemental damage with attacks","Elemental attacks"},
        {"to fire resistance","Fire resist"},{"to cold resistance","Cold resist"},
        {"to lightning resistance","Lightning resist"},{"to chaos resistance","Chaos resist"},
        {"to all elemental resistances","All elemental resists"}
    };
    void ReadLine(string text){
        if(Slot=="belts"){
            var slots=Regex.Match(text,@"^Has ([1-3]) Charm Slots?$",Options);
            if(slots.Success){Set("Charm slots",slots.Groups[1].Value);return;}
        }
        var single=Regex.Match(text,@"^\+?([0-9]{1,4}(?:[.,][0-9]{1,2})?)(%?) (.+)$",Options);
        if(single.Success){
            bool pct=single.Groups[2].Value=="%";
            string key;
            if(!(pct?percentages:metrics).TryGetValue(single.Groups[3].Value,out key))return;
            decimal value;
            if(!decimal.TryParse(single.Groups[1].Value.Replace(',','.'),NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out value) || value<=0 || value>=(pct?1000:10000) ||
                (!pct && decimal.Truncate(value)!=value) || (key=="Move speed" && value>=100))return;
            Set(key,value.ToString("0.##",CultureInfo.InvariantCulture)+(pct?"%":""));
            return;
        }
        var added=Regex.Match(text,@"^Adds ([0-9]{1,4}) to ([0-9]{1,4}) (Cold|Physical|Fire|Lightning|Chaos) Damage to Attacks$",Options);
        if(added.Success){
            int low=int.Parse(added.Groups[1].Value),high=int.Parse(added.Groups[2].Value);
            if(low>0 && high>=low)Set(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(added.Groups[3].Value.ToLowerInvariant())+" to attacks",low+"–"+high);
        }
    }
    // Advanced tooltips can split a flat roll that normal Shift shows as
    // one total. Never add two OCR copies of a line or mix units.
    int accuracyPart;
    void BowAccuracy(Item item){
        var rows=item.Stats.Where(s=>Regex.IsMatch(s.Text,@"\baccuracy\b",Options)).ToArray();
        if(rows.Length<2)return;
        numbers.Remove("Accuracy");
        ambiguous.Add("Accuracy");
        if(rows.Length!=2 || !item.ExactBase || Name==baseName)return;
        var a=rows[0].Box;
        var b=rows[1].Box;
        if(a.Height<=0 || b.Height<=0 || a.Width<=0 || b.Width<=0 || a.Bottom>b.Top ||
            a.Left>=b.Right || b.Left>=a.Right)return;
        const string flat=@"^\+([1-9][0-9]{0,3}) to Accuracy Rating$";
        var x=Regex.Match(rows[0].Text,flat,Options);
        var y=Regex.Match(rows[1].Text,flat,Options);
        if(!x.Success || !y.Success)return;
        int first=int.Parse(x.Groups[1].Value,CultureInfo.InvariantCulture);
        int second=int.Parse(y.Groups[1].Value,CultureInfo.InvariantCulture);
        if(first==second || first+second>=10000)return;
        accuracyPart=Math.Min(first,second);
        ambiguous.Remove("Accuracy");
        Set("Accuracy",(first+second).ToString(CultureInfo.InvariantCulture));
    }
    static string RingElement(string basis){
        switch(basis){
            case "Ruby Ring":return "Fire";
            case "Sapphire Ring":return "Cold";
            case "Topaz Ring":return "Lightning";
            case "Amethyst Ring":return "Chaos";
        }
        return null;
    }
    static bool ArmourLife(string slot){
        return slot=="helmets" || slot=="body armours" || slot=="boots" || slot=="gloves";
    }
    bool SeparateRows(Item item,Stat[] rows){
        if(rows.Length!=2 || !item.ExactBase || Name==baseName || item.BaseBox.IsEmpty)return false;
        var a=rows[0].Box;var b=rows[1].Box;
        if(a.Bottom>b.Top || a.Top<item.BaseBox.Bottom || a.Left>=b.Right || b.Left>=a.Right)return false;
        return rows.All(row=>row.Box.Height>0 && row.Box.Width>0 &&
            Math.Abs(row.Box.Left+row.Box.Right-item.BaseBox.Left-item.BaseBox.Right)<=row.Box.Height*2);
    }
    // PoB 2 0.26.0, Data/Bases/ring.lua and Data/ModItem.lua AddedPhysicalDamage1..9.
    // Validate each endpoint rather than matching just the sum of both rolls.
    static readonly string[] physicalRanges={"1-2/3","2-3/4-6","2-4/5-8","4-6/8-11","5-7/9-13",
        "6-10/12-17","7-11/14-20","10-15/18-26","12-19/22-32"};
    static bool PhysicalRange(Stat row,out int low,out int high,out string range){
        low=high=0;range="";
        var m=Regex.Match((row.PhysicalRoll??"").Replace('–','-'),
            @"^Adds ([1-9]\d?)(?:\s*\((\d{1,2}-\d{1,2})\))? to ([1-9]\d?)(?:\s*\((\d{1,2}-\d{1,2})\))? Physical Damage to Attacks$",Options);
        if(!m.Success)return false;
        low=int.Parse(m.Groups[1].Value);high=int.Parse(m.Groups[3].Value);
        // StatText removes only ranges containing the displayed value.
        if(!row.Text.Equals("Adds "+low+" to "+high+" Physical Damage to Attacks",StringComparison.OrdinalIgnoreCase))return false;
        range=(m.Groups[2].Success?m.Groups[2].Value:low.ToString())+"/"+(m.Groups[4].Success?m.Groups[4].Value:high.ToString());
        return true;
    }
    void PhysicalRing(Item item){
        var rows=item.Stats.Where(s=>s.Text.EndsWith("Physical Damage to Attacks",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(rows.Length<2)return;
        const string key="Physical to attacks";
        numbers.Remove(key);
        ambiguous.Add(key);
        if(!SeparateRows(item,rows))return;
        int low,high,min,max;
        string implicitRange,prefix;
        if(!PhysicalRange(rows[0],out low,out high,out implicitRange) ||
            !PhysicalRange(rows[1],out min,out max,out prefix) ||
            implicitRange!=(baseName=="Iron Ring"?"1/4":"6-9/11-15") || !physicalRanges.Contains(prefix))return;
        ambiguous.Remove(key);
        Set(key,(low+min)+"–"+(high+max));
    }
    // PoB 2 0.26.0 LocalIncreased*AndLife1..6 use these hybrid rolls.
    static readonly string[] hybridLife={"7-10","11-19","20-25","26-32","33-41","42-49"};
    string[] helmetLifeParts;
    bool wornSplit;
    // The advanced view can show a flat life prefix and a hybrid prefix
    // separately. A resistance ring can also show its implicit and suffix.
    // Require two physically distinct rows, their units and both ranges.
    void SplitRoll(Item item,string key,string label,string element=null){
        var rows=item.Stats.Where(s=>s.Text.EndsWith(label,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(rows.Length<2)return;
        numbers.Remove(key);
        ambiguous.Add(key);
        if(!SeparateRows(item,rows))return;
        var a=rows[0];var b=rows[1];
        var unit=element==null?"":"%";
        int total=0,first=0;
        foreach(var row in rows){
            if(row.RollMin==0)return;
            var m=Regex.Match(row.Text,@"^\+([1-9][0-9]{0,2})"+unit+" "+label+"$",Options);
            if(!m.Success)return;
            int value=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);
            if(value<row.RollMin || value>row.RollMax)return;
            if(row==a)first=value;
            total+=value;
        }
        if(element==null){
            var high=a.RollMin>b.RollMin?a:b;
            var low=high==a?b:a;
            if(!high.ExactRange || high.RollMin<=low.RollMax || !hybridLife.Contains(low.RollMin+"-"+low.RollMax))return;
            if(Slot=="helmets")helmetLifeParts=new[]{first.ToString(CultureInfo.InvariantCulture),
                (total-first).ToString(CultureInfo.InvariantCulture)};
        }else{
            bool chaos=element=="Chaos";
            if(a.RollMin!=(chaos?7:20) || a.RollMax!=(chaos?13:30) || !b.ExactRange)return;
        }
        ambiguous.Remove(key);
        Set(key,total.ToString(CultureInfo.InvariantCulture)+unit);
    }
    static string QuiverBonus(Stat stat){
        if(Regex.IsMatch(stat.Text,@"\baccuracy\b",Options))return "Accuracy";
        return Regex.IsMatch(stat.Text,"level.*projectile",Options)?"Projectile levels":null;
    }
    public static Reference Read(Item item,bool forChecklist=false){
        if(item==null || !Targets.Supports(item.Slot))return null;
        bool quiver=item.Slot=="quivers";
        if(item.Stats.Any(s=>s.Detail=="value unclear" && !(forChecklist && quiver && QuiverBonus(s)!=null)))return null;
        // A missing percent sign can turn 15% into 1596 and a false target gain.
        if(forChecklist && item.Stats.Any(s=>s.Matches && Regex.IsMatch(s.Text,
            @"^\+?\d+ (?:increased (?:attack|projectile) speed|to (?:fire|cold|lightning) resistance)$",Options)))return null;
        var r=new Reference(item);
        if(Utility.Supports(item.Slot)){
            if(!forChecklist)return null;
            foreach(var line in item.Stats)Utility.Read(item.Slot,line.Text,r.Set);
            return r.Ambiguous || r.numbers.Count==0?null:r;
        }
        foreach(var row in item.Properties){
            var prop=Regex.Match(row,@"^(Evasion Rating|Energy Shield|Armour|Spirit)\s*:?\s*([1-9][0-9]{0,4})$",Options);
            if(!prop.Success){
                // OCR can turn a single defense total into a range ("279" into "2 - 9").
                if(forChecklist && Regex.IsMatch(row,@"^(Evasion Rating|Energy Shield|Armour|Spirit)\b",Options))return null;
                continue;
            }
            string key=prop.Groups[1].Value.ToLowerInvariant();
            r.Set(key=="evasion rating"?"Evasion":key=="energy shield"?"Energy shield":key=="armour"?"Armour":"Spirit",prop.Groups[2].Value);
        }
        foreach(var stat in item.Stats){
            string key=quiver?QuiverBonus(stat):null;
            bool duplicate=key!=null && r.Get(key)!=null;
            r.ReadLine(stat.Text);
            // Allow a warning in the pair, never a saved or inferred identity.
            if(key!=null && (duplicate || r.Get(key)==null)){
                if(!forChecklist)return null;
                r.UnclearBonus=key;
                r.numbers.Remove(key);
                r.ambiguous.Add(key);
            }
        }
        if(item.Slot=="rings" && (item.Base=="Iron Ring" || item.Base=="Kinetic Ring"))r.PhysicalRing(item);
        if(ArmourLife(item.Slot))r.SplitRoll(item,"Life","to maximum Life");
        string element=item.Slot=="rings"?RingElement(item.Base):null;
        if(element!=null)r.SplitRoll(item,element+" resist","to "+element+" Resistance",element);
        if(item.Slot=="boots" && item.Stats.Any(s=>Regex.IsMatch(s.Text,"movement speed",Options)) &&
            (r.Get("Move speed")==null || item.Stats.Count(s=>Regex.IsMatch(s.Text,"movement speed",Options))!=1))return null;
        if(item.Slot=="bows"){
            r.BowAccuracy(item);
            double dps=Market.PhysicalDps(item);
            if(dps>=1 && dps<10000)r.Set(Physical,Math.Round(dps,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture));
            double elemental=Market.ElementalDps(item);
            if(elemental>=1 && elemental<10000)r.Set(Elemental,Math.Round(elemental,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture));
            if(r.Get(Physical)==null && r.Get(Elemental)==null)return null;
        }
        // A recognized target may lack a numerical metric (for example
        // combined resists). Keep it local to this Shift pair.
        if(forChecklist && item.Matched>0 && r.ambiguous.Count==0)return r;
        return r.numbers.Count==0?null:r;
    }
    // This fallback is exclusive to already verified worn slots. A dropped
    // number or repeated label must never become a zero, a sum or an identity.
    public static Reference ReadWorn(Item item){
        var full=Read(item,true);
        if(full!=null && !full.Ambiguous){
            full.wornSplit=full.helmetLifeParts!=null;
            return full;
        }
        if(item==null || (!item.ExactBase && (!item.RecognizedBase || item.Slot=="bows")) || Utility.Supports(item.Slot))return null;
        var missing=item.Stats.Where(s=>s.Detail=="value unclear").ToArray();
        if(item.Slot=="bows" && missing.Length==0)return null;
        if(item.Slot=="quivers" && missing.Any(s=>QuiverBonus(s)!=null))return null;
        var clean=new Item{Name=item.Name,Base=item.Base,Slot=item.Slot,ExactBase=item.ExactBase,
            BaseBox=item.BaseBox,Needs=item.Needs,Properties=item.Properties};
        // If a second copy of the same label lost its value, omit both.
        foreach(var row in item.Stats){
            if(row.Detail=="value unclear" || missing.Any(s=>row.Text.EndsWith(" "+s.Text,StringComparison.OrdinalIgnoreCase)))continue;
            clean.Stats.Add(row);
        }
        var result=Read(clean,true);
        if(result==null || result.numbers.Count==0 || result.UnclearBonus!=null ||
            item.Slot=="bows" && result.Ambiguous)return null;
        result.Partial=true;
        return result;
    }
    IEnumerable<string> Priority(Build build){
        bool hybrid=build!=null && build.Hybrid, crit=build!=null && build.Crit;
        switch(Slot){
            case "boots":yield return "Move speed";break;
            case "bows":yield return Physical;yield return Elemental;yield return "Projectile levels";break;
            case "body armours":yield return "Evasion";break;
            case "helmets":yield return hybrid?"Energy shield":"Life";break;
            case "amulets":yield return "Projectile levels";yield return "Spirit";break;
            case "belts":yield return "Strength";yield return "Charm slots";break;
            case "life flasks":case "mana flasks":case "charms":
                yield return "Life recovered";yield return "Mana recovered";yield return "Recovery (s)";
                yield return "Duration (s)";yield return "Charges per use";yield return "Max charges";break;
            case "quivers":
                if(build!=null && build.Mid)yield return "Projectile speed";
                yield return "Bow damage";break;
        }
        if(crit){yield return "Attack crit increase";yield return "Crit increase";yield return "Crit bonus";}
        yield return "Cold to attacks";yield return "Physical to attacks";yield return "Attack speed";
        if(hybrid){yield return "Energy shield";yield return "Evasion";}
        yield return "Life";
        foreach(var key in numbers.Keys.OrderBy(k=>k,StringComparer.Ordinal))yield return key;
    }
    IEnumerable<string> Keys(Build b){return Priority(b).Where(numbers.ContainsKey).Distinct();}
    public string Summary {get{var key=Keys(null).First();return key+"  "+numbers[key];}}
    // A narrower read can omit a whole line. It must never contradict a
    // known number or substitute a different named item.
    public bool MissingFrom(Item item){
        if(item==null || Partial || item.Slot!=Slot || item.State=="Off build")return false;
        if(item.RecognizedBase && (item.Base!=baseName || item.Name!=Name))return false;
        var current=ReadWorn(item);
        if(current==null || current.numbers.Count==0 ||
            !current.numbers.All(pair=>Get(pair.Key)==pair.Value))return false;
        // A damaged split range can trigger a new read, never a guessed sum.
        if(current.Ambiguous && (!item.ExactBase || item.Name==item.Base ||
            !current.ambiguous.All(numbers.ContainsKey)))return false;
        return !item.RecognizedBase || current.numbers.Count<numbers.Count;
    }
    public bool RecoveredBy(Item item){
        if(item==null || !item.RecognizedBase || item.Base!=baseName || item.Slot!=Slot)return false;
        var read=ReadWorn(item);
        return read!=null && !read.Partial && !read.Ambiguous && Same(read);
    }
    public string RecheckReason(Item item){
        string key=ambiguous.OrderBy(k=>k,StringComparer.Ordinal).FirstOrDefault();
        if(key!=null)return key+" rolls overlap. Retry Alt.";
        foreach(var row in item.Stats.Where(s=>s.Detail=="value unclear")){
            if(metrics.TryGetValue(row.Text,out key) || percentages.TryGetValue(row.Text,out key))
                return key+" unclear. Retry Alt.";
        }
        return "Missing number. Retry Alt.";
    }
    public bool CanTrackOver(Reference previous){
        // After restart only the total survives. A later one-line fragment
        // cannot replace that total for the same named item.
        if(previous!=null && Name!=baseName && Name==previous.Name && baseName==previous.baseName){
            string element=Slot=="rings"?RingElement(baseName):null;
            string key=ArmourLife(Slot)?"Life":element!=null?element+" resist":
                baseName=="Iron Ring" || baseName=="Kinetic Ring"?"Physical to attacks":null;
            if(key!=null && previous.Get(key)!=null && previous.Get(key)!=Get(key)){
                // A pre-fix helmet can contain just one of the two life rolls.
                // Recover only from verified worn rows with unchanged other stats.
                if(!wornSplit || previous.helmetLifeParts!=null || !helmetLifeParts.Contains(previous.Get(key)) ||
                    previous.numbers.Count<2 || !previous.numbers.All(p=>p.Key==key || Get(p.Key)==p.Value))return false;
            }
        }
        // A checklist can match without a usable number. Also reject an
        // incomplete reread of an item we already know in more detail.
        if(Partial){
            // Never downgrade a richer reference, including one awaiting a recheck.
            return numbers.Count>0 && (previous==null || previous.Partial &&
                previous.numbers.Keys.All(numbers.ContainsKey) && (Name!=previous.Name || baseName!=previous.baseName ||
                previous.ambiguous.All(key=>ambiguous.Contains(key) || numbers.ContainsKey(key))));
        }
        if(Ambiguous || numbers.Count==0)return false;
        if(previous==null || previous.Name!=Name || previous.baseName!=baseName)return true;
        // Dropping the duplicated lines entirely is not a clearer reading.
        if(previous.Partial && (!previous.ambiguous.All(numbers.ContainsKey) ||
            !previous.numbers.Keys.All(numbers.ContainsKey) || numbers.Count<=previous.numbers.Count))return false;
        if(previous.accuracyPart!=0 && (Get("Accuracy")!=previous.Get("Accuracy") ||
            accuracyPart!=0 && accuracyPart!=previous.accuracyPart))return false;
        if(Name!=baseName)return previous.numbers.Keys.All(numbers.ContainsKey);
        return numbers.Count>=previous.numbers.Count || numbers.Any(p=>previous.Get(p.Key)!=p.Value);
    }
    // Keep the latest requirements and other metadata when Shift shows
    // the same total. Snapshots share references, so never edit one in place.
    public Reference KeepSplit(Reference previous){
        if(previous==null || previous.accuracyPart==0 || accuracyPart!=0 || !previous.MatchesAlt(this))return this;
        var copy=(Reference)MemberwiseClone();
        copy.accuracyPart=previous.accuracyPart;
        return copy;
    }
    public bool CanIdentify {get{
        return !Partial && !Ambiguous && numbers.Count>=2 && !string.IsNullOrWhiteSpace(Name) && Name!=baseName;
    }}
    public bool MatchesAlt(Reference other){
        return CanIdentify && other!=null && !other.Partial && !other.Ambiguous && baseName==other.baseName && Same(other);
    }
    // A Broadhead Quiver's implicit plus a physical prefix leave the
    // physical total unclear, so Alt saves that quiver partial without it.
    // The same named quiver still marks the worn side when every other
    // number is the same and the card's only unclear line is that total.
    public bool MatchesPartialQuiver(Reference card){
        return Slot=="quivers" && Partial && ambiguous.All(k=>k==PhysicalAttacks) && Get(PhysicalAttacks)==null &&
            numbers.Count>=2 && !string.IsNullOrWhiteSpace(Name) && Name!=baseName &&
            card!=null && !card.Partial && card.MultiplePhysical && card.Slot==Slot && card.baseName==baseName &&
            card.Name==Name && card.numbers.Count==numbers.Count && numbers.All(p=>card.Get(p.Key)==p.Value);
    }
    const string PhysicalAttacks="Physical to attacks";
    public bool Same(Reference other){
        return other!=null && other.Partial==Partial && other.Slot==Slot && Name==other.Name && numbers.Count==other.numbers.Count &&
            (accuracyPart==0 || other.accuracyPart==0 || accuracyPart==other.accuracyPart) &&
            numbers.All(p=>other.Get(p.Key)==p.Value);
    }
    public IEnumerable<string> Shared(Reference other,Build build){
        if(other==null || other.Slot!=Slot)return Enumerable.Empty<string>();
        return Keys(build).Where(k=>other.Get(k)!=null).OrderBy(k=>other.Get(k)==Get(k));
    }
    public string[] Compare(Reference saved,Build build){
        return Shared(saved,build)
            .Select(k=>k+"   "+saved.Get(k)+" → "+Get(k)).ToArray();
    }
    public static void Apply(Item item,Build build,Reference current){
        if(build.NeedsCheck(item.Slot)){
            item.Focus="Gear changed  ·  Alt over equipped "+(item.Slot=="rings"?"ring "+build.Ring:Label(item.Slot));
            item.Why="The icon changed. Check the equipped item to refresh its stats.";
            return;
        }
        var saved=build.Saved(item.Slot);
        if(saved==null)return;
        string ring=item.Slot=="rings"?"Ring "+build.Ring+"   ·   ":"";
        var rows=current==null?new string[0]:current.Compare(saved,build);
        item.Changes=rows;
        if(rows.Length==0){
            item.Focus=ring+"No matching values   ·   Check both items";
            item.Why="No shared stat read clearly on this item and "+saved.Name+".";
            return;
        }
        item.Comparison=ring+rows[0];
        item.Focus=item.Comparison;
        if(rows.Length>1)item.Focus+="   ·   "+rows[1];
        else if(item.Slot=="boots")item.Focus+="   ·   Check resistances";
        else if(item.Slot=="bows")item.Focus+="   ·   Check other damage";
        item.Why=(saved.Partial?"Partial save for ":"Saved ")+saved.Name+" → this item. Check other stats too.";
    }
}
