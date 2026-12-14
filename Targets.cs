using System;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;

class Target {
    public string Name, Pattern;
    public bool Hit;
    public Target(string label,string pattern){Name=label;Pattern=pattern;}
}
static class Targets {
    static string Key(string s){return Regex.Replace(s.ToLowerInvariant(),"[^a-z]","");}
    static Target T(string name,string regex){return new Target(name,regex);}
    static readonly string[] slots={"bows","quivers","rings","gloves","amulets","helmets","body armours","boots","belts"};
    public static bool Supports(string slot){return slots.Contains(slot);}
    public static Target[] For(Build b,string slot){
        if(b.Custom)return b.Want.Split(',').Select(s=>s.Trim()).Where(s=>Key(s).Length>=2)
            .GroupBy(Key).Select(g=>T(g.First(),Key(g.First()))).ToArray();
        var life=T("Life","tomaximumlife$|increasedmaximumlife$");
        var resist=T("Elemental resist","to(fire|lightning|cold|allelemental|fireandcold|coldandlightning|fireandlightning|lightningandcold|coldandfire|lightningandfire)resistance");
        var evade=T("Evasion","^evasionrating$|toevasionrating|increased(armourand)?evasion");
        var shield=T("Energy shield","^energyshield$|tomaximumenergyshield|increased(armourand|evasionand)?energyshield$");
        var atk=T("Attack speed","increasedattackspeed|increasedattackandcastspeed");
        var flat=T("Cold or phys. to attacks","(adds|added)(to)?(cold|physical)damagetoattacks");
        var crit=T("Crit chance","increasedcriticalhitchance|tocriticalhitchance");
        var bonus=T("Crit damage","criticaldamagebonus|criticalhitdamage|criticalstrike[m]ultiplier");
        var proj=T("Projectile levels","levelof(all)?projectile");
        var damage=T("Bow damage","damagewithbow|increasedbowdamage|increasedprojectiledamage");
        var speed=T("Projectile speed","increasedprojectilespeed");
        var move=T("Move speed","increasedmovementspeed$");
        var spirit=T("30+ Spirit","^tospirit$|^spirit$");
        switch(slot){
            case "body armours": return new[]{evade,life,resist};
            case "boots":return b.Hybrid?new[]{move,evade,shield,resist}:new[]{move,life,resist};
            case "helmets":return b.Hybrid?new[]{shield,T("Intelligence","tointelligence|toallattributes"),resist}:new[]{life,evade,resist};
            case "belts":return new[]{life,T("Strength","tostrength|toallattributes"),resist};
            case "gloves":return new[]{flat,atk,life,resist};
            case "rings":return new[]{flat,life,resist};
            case "amulets":return b.Crit?new[]{spirit,proj,crit,bonus}:new[]{spirit,proj,resist};
            case "quivers":return b.Crit?new[]{flat,atk,damage,crit,bonus}:new[]{flat,atk,damage,speed};
            case "bows":
                var phys=T("Physical scaling","increasedphysicaldamage$");
                var added=T("Added damage","adds(to)?(physical|cold|fire|lightning)damage");
                return b.Crit?new[]{phys,added,atk,crit,bonus}:new[]{phys,added,atk};
            default:return new Target[0];
        }
    }
    public static bool Penalty(string s){
        return Regex.IsMatch(s,@"^\s*[-−–]\s*\d") || Regex.IsMatch(Key(s),
            "(reduced|less)(maximum|attack|castspeed|movement|critical|projectile|evasion|energyshield|.*resistance|physicaldamage|colddamage|damagewith)|loselife|increaseddamagetaken|increasedphysicaldamagetaken");
    }
    public static bool Amount(string s){
        return Regex.IsMatch(s,@"[1-9]") && !Regex.IsMatch(s,@"\d{5,}|\d{4,}%");
    }
    public static bool EnoughSpirit(string s){
        var match=Regex.Match(s,@"\d+");
        int v;
        return int.TryParse(match.Value,out v)&&v>=30&&v<200;
    }
    static bool Eligible(Target t,string s,Build b){
        if(!Amount(s)||Penalty(s))return false;
        if(!b.Custom && (Model.Grade(s,b.Crit)==Kind.Low || Regex.IsMatch(Key(s),"while|recently|against|percharge|ifyou|when|grantslevel")))return false;
        if(!b.Custom && t.Name=="30+ Spirit" && !EnoughSpirit(s))return false;
        return Regex.IsMatch(Key(s),t.Pattern);
    }
    public static void Rate(Item i,Build b){
        bool allowed=b.Custom?b.Accepts(i.Slot):Supports(i.Slot);
        var needs=For(b,i.Slot);
        foreach(var s in i.Stats){
            s.Kind=b.ColorFor(s.Text,i.Slot,Supports(i.Slot));
            s.Matches=false;
            if(!allowed){s.Kind=Kind.Other;continue;}
            if(s.Kind==Kind.Low||s.Detail=="value unclear")continue;
            foreach(var goal in needs)if(Eligible(goal,s.Text,b)){goal.Hit=true;s.Matches=true;}
        }
        if(!b.Custom&&allowed){
            foreach(var s in i.Properties)foreach(var goal in needs)
                if(Eligible(goal,s,b))goal.Hit=true;
        }
        i.Targets=needs;
        int n=needs.Count(t=>t.Hit);
        bool partial=i.Stats.Any(s=>s.Detail=="value unclear");
        i.Matched=n;
        i.State=!allowed?"Off build":needs.Length==0?"Check stats":n==0?"Low fit":
            n>=Math.Min(3,needs.Length) && needs[0].Hit?"Strong fit":"Partial fit";
        if(partial&&allowed&&n==0)i.State="Check stats";
        if(!allowed)i.Focus=b.Custom?"Preferred gear: "+b.Gear:"Ice Shot uses a bow and quiver with life or hybrid defenses.";
        else if(b.Custom)i.Focus="Look for   "+b.Want;
        else if(i.Slot=="amulets"&&!needs[0].Hit)i.Focus="Check for 30+ Spirit to run the full gem setup.";
        else if(i.Slot=="boots"&&!needs[0].Hit)i.Focus="Check movement speed before swapping boots.";
        else if(i.Slot=="helmets"&&b.Hybrid)i.Focus="Compare total energy shield. Intelligence can help with gear.";
        else if(i.Slot=="body armours")i.Focus=b.Hybrid?"Compare total evasion for Ghost Dance.":"Compare total evasion, then life and resistances.";
        else if(i.Slot=="quivers")i.Focus=b.Crit?"Compare damage with crit chance and crit bonus.":b.Mid?"Aim for 3–4 damage and speed rolls.":"Start with added damage and attack speed.";
        else if(i.Slot=="bows")i.Focus=b.Crit?"Compare bow DPS and crit before swapping.":"Compare total physical and elemental DPS.";
        else if(i.Slot=="rings"||i.Slot=="gloves")i.Focus="Prefer flat cold or physical damage to attacks.";
        else if(i.Slot=="belts")i.Focus="Check strength needs and elemental caps before swapping.";
        else if(i.Slot=="amulets")i.Focus=b.Crit?"Spirit met. Compare projectile levels and crit.":"Spirit met. Look for extra projectile levels.";
        else i.Focus="Check that fire, cold and lightning stay at 75%.";
    }
}
