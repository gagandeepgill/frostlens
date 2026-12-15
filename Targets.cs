using System;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;

class Target {
    public string Name, Pattern, Why;
    public bool Hit;
    public Target(string label,string pattern,string why){Name=label;Pattern=pattern;Why=why;}
}
static class Targets {
    static string Key(string s){return Regex.Replace(s.ToLowerInvariant(),"[^a-z]","");}
    static Target T(string name,string regex,string why){return new Target(name,regex,why);}
    static readonly string[] slots={"bows","quivers","rings","gloves","amulets","helmets","body armours","boots","belts"};
    public static bool Supports(string slot){return slots.Contains(slot);}
    public static Target[] For(Build b,string slot){
        if(b.Custom)return b.Want.Split(',').Select(s=>s.Trim()).Where(s=>Key(s).Length>=2)
            .GroupBy(Key).Select(g=>T(g.First(),Key(g.First()),"Your custom rule")).ToArray();
        var life=T("Life","tomaximumlife$|increasedmaximumlife$","Survive larger hits");
        var resist=T("Elemental resist","to(fire|lightning|cold|allelemental|fireandcold|coldandlightning|fireandlightning|lightningandcold|coldandfire|lightningandfire)resistance","Take less elemental damage");
        var evade=T("Evasion","^evasionrating$|toevasionrating|increased(armourand)?evasion","Avoid more hits");
        var shield=T("Energy shield","^energyshield$|tomaximumenergyshield|increased(armourand|evasionand)?energyshield$","Absorb damage before life");
        var atk=T("Attack speed","increasedattackspeed|increasedattackandcastspeed","Fire more often");
        var flat=T("Cold or phys. to attacks","(adds|added)(to)?(cold|physical)damagetoattacks","Add damage to each shot");
        var crit=T("Crit chance","increasedcriticalhitchance|tocriticalhitchance","Land more critical hits");
        var bonus=T("Crit damage","criticaldamagebonus|criticalhitdamage|criticalstrike[m]ultiplier","Stronger critical hits");
        var proj=T("Projectile levels","levelof(all)?projectile","Raise Ice Shot's level");
        var damage=T("Bow damage","damagewithbow|increasedbowdamage|increasedprojectiledamage","Boost arrow damage");
        var speed=T("Projectile speed","increasedprojectilespeed","Reach enemies sooner");
        var move=T("Move speed","increasedmovementspeed$","Dodge attacks more easily");
        var spirit=T("30+ Spirit","^tospirit$|^spirit$","Fit more Spirit gems");
        switch(slot){
            case "body armours": return new[]{evade,life,resist};
            case "boots":return b.Hybrid?new[]{move,evade,shield,resist}:new[]{move,life,resist};
            case "helmets":return b.Hybrid?new[]{shield,T("Intelligence","tointelligence|toallattributes","Meet gear and gem needs"),resist}:new[]{life,evade,resist};
            case "belts":return new[]{life,T("Strength","tostrength|toallattributes","Meet gear and gem needs"),resist};
            case "gloves":return new[]{flat,atk,life,resist};
            case "rings":return new[]{flat,life,resist};
            case "amulets":return b.Crit?new[]{spirit,proj,crit,bonus}:new[]{spirit,proj,resist};
            case "quivers":return b.Crit?new[]{flat,atk,damage,crit,bonus}:new[]{flat,atk,damage,speed};
            case "bows":
                var phys=T("Physical scaling","increasedphysicaldamage$","Boost physical bow damage");
                var added=T("Added damage","adds(to)?(physical|cold|fire|lightning)damage","Add damage to each hit");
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
    public static bool Eligible(Target t,string s,Build b){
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
        i.State=!allowed?"Off build":partial?"Check reading":n==0?"No matches":"Stats found";
        Guide.Explain(i,b);
    }
}
