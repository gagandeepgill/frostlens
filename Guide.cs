using System;
using System.Linq;

static class Guide {
    public static string Stage(Build b){
        if(b.Custom)return "Enter the stats you want. Low priority wins ties.";
        if(b.Hybrid)return "Using Ghost Dance? Pair an energy shield helmet with an evasion chest.";
        if(b.Crit)return "Optional. Use this once you have invested in critical hits.";
        if(b.Mid)return "Once you survive maps comfortably, improve quiver damage and speed.";
        return "Start here for your first maps. Build up life, evasion and elemental resistances.";
    }
    public static void Explain(Item i,Build b){
        i.Comparison=null;i.Changes=new string[0];
        bool unclear=i.Stats.Any(s=>s.Detail=="value unclear");
        if(i.State=="Off build"){
            i.Focus=b.Custom?"Check your selected gear types":"Look for a bow and quiver";
            i.Why=b.Custom?"This gear is outside your custom rules.":"Ice Shot needs a bow. This item is outside this guide.";
            return;
        }
        if(unclear){
            i.Focus="Check the unclear number in game";
            i.Why="Check the original numbers or release Alt and try again.";
            return;
        }
        if(b.Custom){
            i.Focus="Look for "+b.Want;
            i.Why="Compare the matching numbers with the item you wear.";
            return;
        }
        Func<string,bool> hit=name=>i.Targets.Any(t=>t.Name==name && t.Hit);
        var read=Reference.Read(i);
        switch(i.Slot){
            case "boots":
                i.Focus=read==null||read.Get("Move speed")==null?"Look for movement speed on boots":
                    read.Summary+"   ·   Compare your boots";
                i.Why=b.Hybrid?"Keep both evasion and energy shield for Ghost Dance.":"Speed helps you dodge. Check life and resistances too.";
                break;
            case "bows":
                bool arrow=i.Stats.Any(s=>s.Kind==Kind.Key && s.Text.IndexOf("additional arrow",StringComparison.OrdinalIgnoreCase)>=0);
                i.Focus=b.Crit?"Compare bow damage and critical chance":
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
            case "life flasks":
            case "mana flasks":
                i.Focus="Compare "+(i.Slot=="life flasks"?"life":"mana")+" recovered and time per use";
                i.Why="Check how many charges each use costs and how fast they refill.";
                break;
            case "charms":
                i.Focus="Check the trigger before comparing duration";
                i.Why="Keep the effect you need. Compare charge costs on matching charms.";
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
        Reference.Apply(i,b,read);
    }
}
