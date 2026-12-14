using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

// Only compare a stat the player has explicitly chosen from a real hover.
// A reference lives on its profile for this process and never enters profiles.tsv.
sealed class Reference {
    public readonly string Name,Slot;
    public readonly int Value;
    Reference(Item item,int value){Name=item.Name;Slot=item.Slot;Value=value;}
    public static Reference Read(Item item){
        if(item==null || item.Stats.Any(s=>s.Detail=="value unclear"))return null;
        if(item.Slot=="boots"){
            var rows=item.Stats.Where(s=>s.Text.IndexOf("movement speed",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            if(rows.Length!=1)return null;
            var m=Regex.Match(rows[0].Text,@"^(\d{1,2})% increased movement speed$",RegexOptions.IgnoreCase);
            if(!m.Success)return null;
            int value=int.Parse(m.Groups[1].Value);
            return value>0?new Reference(item,value):null;
        }
        if(item.Slot!="bows")return null;
        var dps=Market.PhysicalDps(item);
        return dps>=1 && dps<10000?new Reference(item,(int)Math.Round(dps,MidpointRounding.AwayFromZero)):null;
    }
    public string Number {get{return Value.ToString(CultureInfo.InvariantCulture)+(Slot=="boots"?"%":"");}}
    public string Metric {get{return Slot=="boots"?"Move speed":"Physical damage/sec";}}
    public string Summary {get{return Metric+"  "+Number;}}
    public string Compare(Reference other){
        if(other==null || Slot!=other.Slot)return Summary;
        return Metric+"   "+other.Number+" → "+Number;
    }
}

static class Guide {
    public static string Stage(Build b){
        if(b.Custom)return "Enter the stats you want. Low priority wins ties.";
        if(b.Hybrid)return "Using Ghost Dance? Pair an energy shield helmet with an evasion chest.";
        if(b.Crit)return "Optional. Use this once you have invested in critical hits.";
        if(b.Mid)return "Once you survive maps comfortably, improve quiver damage and speed.";
        return "Start here for your first maps. Build up life, evasion and elemental resistances.";
    }
    public static void Explain(Item i,Build b){
        i.Comparison=null;
        bool unclear=i.Stats.Any(s=>s.Detail=="value unclear");
        if(i.State=="Off build"){
            i.Focus=b.Custom?"Check your selected gear types":"Look for a bow and quiver";
            i.Why=b.Custom?"This gear is outside your custom rules.":"Ice Shot needs a bow. This item is outside this guide.";
            return;
        }
        if(unclear){
            i.Focus="Check the unclear number in game";
            i.Why="I couldn't read every value. Hold Alt to check the item.";
            return;
        }
        if(b.Custom){
            i.Focus="Look for "+b.Want;
            i.Why="Compare the matching numbers with the item you wear.";
            return;
        }
        Func<string,bool> hit=name=>i.Targets.Any(t=>t.Name==name && t.Hit);
        var read=Reference.Read(i);
        var saved=b.Saved(i.Slot);
        if(read!=null && saved!=null)i.Comparison=read.Compare(saved);
        switch(i.Slot){
            case "boots":
                i.Focus=read==null?"Look for movement speed on boots":
                    saved==null?read.Summary+"   ·   Compare your boots":i.Comparison+"   ·   Check resistances";
                i.Why=b.Hybrid?"Keep both evasion and energy shield for Ghost Dance.":"Speed helps you dodge. Check life and resistances too.";
                break;
            case "bows":
                bool arrow=i.Stats.Any(s=>s.Kind==Kind.Key && s.Text.IndexOf("additional arrow",StringComparison.OrdinalIgnoreCase)>=0);
                i.Focus=read!=null && saved!=null?i.Comparison+"   ·   Check "+(b.Crit?"crit":"elemental damage"):
                    b.Crit?"Compare bow damage and critical chance":
                    read!=null?read.Summary+"   ·   Compare your bow":
                    arrow?"Extra arrow   ·   Compare bow damage":"Compare bow damage and attack speed";
                i.Why=arrow?"Extra arrows help against groups. Check damage too.":"Ice Shot also benefits from elemental damage on bows.";
                break;
            case "quivers":
                i.Focus=b.Crit?"Compare critical chance and critical damage":
                    b.Mid?"Compare bow damage and projectile speed":
                    hit("Attack speed")?"Compare added damage on your quiver":"Look for attack speed on a quiver";
                i.Why=b.Mid?"Faster projectiles reach distant enemies sooner.":"Added attack damage and faster attacks help Ice Shot.";
                break;
            case "amulets":
                i.Focus=hit("30+ Spirit")?"30+ Spirit   ·   Check your skill reservations":"Check how much Spirit your skills need";
                i.Why="Losing Spirit can turn off a skill you rely on.";
                break;
            case "helmets":
                i.Focus=b.Hybrid?"Compare energy shield on your helmet":"Compare life and elemental resistances";
                i.Why=b.Hybrid?"Ghost Dance restores energy shield when you take a hit.":"Life and resistances help you survive hits.";
                break;
            case "body armours":
                i.Focus=b.Hybrid?"Compare total evasion for Ghost Dance":hit("Life")?"Compare evasion and elemental resistances":"Look for life on your chest armour";
                i.Why=b.Hybrid?"More evasion helps Ghost Dance restore energy shield.":"Evasion helps you avoid hits. Life helps when one lands.";
                break;
            case "belts":
                i.Focus="Check Strength before changing belts";
                i.Why="Losing Strength can leave you unable to use gear.";
                break;
            case "rings":
            case "gloves":
                i.Focus=hit("Cold or phys. to attacks")?"Check life and resistances before swapping":"Look for added cold or physical attack damage";
                i.Why="Ice Shot uses attack damage. Spell damage won't help.";
                break;
            default:
                i.Focus="Compare the stats with what you wear";
                i.Why="Check requirements before changing gear.";
                break;
        }
        if(read!=null && saved!=null){
            if(read.Name==saved.Name && read.Value==saved.Value){
                i.Comparison=null;
                i.Focus=read.Summary+"   ·   Same as saved";
                i.Why="Hover another "+(i.Slot=="boots"?"pair of boots":"bow")+" to compare with "+saved.Name+".";
            }else i.Why="Compared with "+saved.Name+". "+(i.Slot=="boots"?"Check life too.":"Physical damage only.");
        }
    }
}
