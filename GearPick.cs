using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

enum GearVerdict { CheckFirst, Keep, Replace }

// Compare the equipped card to its replacement. A target count alone can't
// tell whether another point of speed is worth giving up 100 life.
sealed class GearPick {
    public readonly string Action,Reason,Before,Drawback,Requirement;
    public string Eligibility {get;private set;}
    public readonly GearVerdict Verdict;
    public bool Upgrade {get{return Verdict==GearVerdict.Replace;}}
    GearPick(string action,string reason,GearVerdict verdict=GearVerdict.CheckFirst,string before=null,string drawback=null,string requirement=null){
        Action=action;Reason=reason;Verdict=verdict;Before=before;Drawback=drawback;Requirement=requirement;
    }

    static readonly string[] crit={"Crit increase","Attack crit increase","Added crit chance"};
    static readonly string[] bonus={"Crit bonus","Crit damage increase"};
    static readonly string[] resists={"Fire resist","Cold resist","Lightning resist","All elemental resists"};
    static readonly string[] resources=resists.Concat(new[]{"Chaos resist","Spirit","Strength","Dexterity","Intelligence","All attributes"}).ToArray();
    static string[] Metrics(string target){
        switch(target){
            case "Life":return new[]{"Life","Life increase"};
            case "Elemental resist":return resists;
            case "30+ Spirit":return new[]{"Spirit"};
            case "Strength":case "Intelligence":return new[]{target,"All attributes"};
            case "Cold or phys. to attacks":return new[]{"Cold to attacks","Physical to attacks"};
            case "Crit chance":return crit;
            case "Crit damage":return bonus;
            case "Bow damage":return new[]{"Bow damage","Projectile damage"};
            default:return new[]{target};
        }
    }

    static decimal Number(string value){
        return decimal.Parse(value.TrimEnd('%'),CultureInfo.InvariantCulture);
    }
    // Presence is useful for a new target. With two rolls compare like units
    // and require both endpoints of a damage range to agree on direction.
    static int? Change(string old,string next){
        if(old==next)return 0;
        if(old==null)return 1;
        if(next==null)return -1;
        var a=old.Split('–');var b=next.Split('–');
        if(a.Length!=b.Length)return null;
        int result=0;
        for(int i=0;i<a.Length;i++){
            int diff=Number(b[i]).CompareTo(Number(a[i]));
            if(diff!=0 && result==-diff)return null;
            if(diff!=0)result=diff;
        }
        return result;
    }
    static bool Resource(string key){
        return key=="Elemental resist" || key=="30+ Spirit" || resources.Contains(key);
    }
    sealed class Edges {
        public string Better,Worse,Unknown;
        public void Compare(string name,int? sign){
            if(!sign.HasValue)Unknown=name;
            else if(sign>0 && Better==null)Better=name;
            else if(sign<0 && (Worse==null || Resource(Worse)))Worse=name;
        }
        public bool Wins {get{return Better!=null && Worse==null && Unknown==null;}}
        public bool Loses {get{return Worse!=null && Better==null && Unknown==null;}}
    }

    static bool BadDamage(Item item,Reference read){
        return item.Properties.Any(p=>p.StartsWith("Physical Damage",StringComparison.OrdinalIgnoreCase) && read.Get("Physical damage/sec")==null ||
            p.StartsWith("Elemental Damage",StringComparison.OrdinalIgnoreCase) && read.Get("Elemental damage/sec")==null);
    }
    static int? Arrows(Item item){
        int total=0;
        foreach(var stat in item.Stats){
            if(!Regex.IsMatch(stat.Text,@"additional (arrow|projectile)",RegexOptions.IgnoreCase))continue;
            var match=Regex.Match(stat.Text,@"(?:^| )(an|[1-9]) additional (?:arrow|projectile)s?$",RegexOptions.IgnoreCase);
            if(!match.Success)return null;
            string count=match.Groups[1].Value;
            total+=count.Length==2?1:int.Parse(count,CultureInfo.InvariantCulture);
        }
        return total;
    }
    static Edges Compare(Item worn,Item next,Reference a,Reference b){
        var edges=new Edges();
        bool bow=a.Slot=="bows";
        if(bow){
            if(BadDamage(worn,a) || BadDamage(next,b))edges.Unknown="bow damage";
            var current=Arrows(worn);var candidate=Arrows(next);
            if(!current.HasValue || !candidate.HasValue)edges.Unknown="arrow count";
            else if(current>candidate)edges.Compare("Extra arrow",-1);
            // Local damage modifiers and attack speed already feed the totals.
            foreach(string key in new[]{"Physical damage/sec","Elemental damage/sec","Projectile levels"}){
                var x=a.Get(key);var y=b.Get(key);
                if(key!="Projectile levels" && (x==null)!=(y==null))edges.Unknown=key;
                else edges.Compare(key,Change(x,y));
            }
        }
        for(int i=0;i<worn.Targets.Length;i++){
            var t=worn.Targets[i];var other=next.Targets[i];
            if(!t.Hit && !other.Hit)continue;
            if(bow && (t.Name=="Physical scaling" || t.Name=="Added damage" || t.Name=="Attack speed"))continue;
            var keys=Metrics(t.Name);
            if(t.Hit && !keys.Any(k=>a.Get(k)!=null) || other.Hit && !keys.Any(k=>b.Get(k)!=null)){
                edges.Unknown=t.Name;continue;
            }
            if(t.Hit!=other.Hit){
                edges.Compare(t.Name,other.Hit?1:-1);continue;
            }
            foreach(var key in keys){
                string x=a.Get(key),y=b.Get(key);
                if((x==null)!=(y==null))edges.Unknown=t.Name;
                else edges.Compare(key,Change(x,y));
            }
        }
        return edges;
    }

    static string Cost(Reference a,Reference b,out bool missing){
        missing=false;
        var costs=new List<string>();
        var protectedStats=a.Slot=="quivers"?new[]{"Accuracy","Projectile levels"}.Concat(resources):resources;
        foreach(string key in protectedStats){
            string x=a.Get(key),y=b.Get(key);
            if(x==null || Change(x,y)>=0)continue;
            string name=key=="Dexterity"?"Dex":key=="Strength"?"Str":key=="Intelligence"?"Int":key;
            if(y==null)missing=true;
            string loss=y==null?x:(Number(x)-Number(y)).ToString("0.##",CultureInfo.InvariantCulture)+(x.EndsWith("%")?"%":"");
            costs.Add(y==null && a.Slot!="quivers"?loss+" "+name+" on equipped":"−"+loss+" "+name);
        }
        string text=string.Join("  ·  ",costs);
        if(a.Slot=="quivers" && text.Length>48 && costs.Count>2)
            return string.Join(" · ",costs.Take(2))+" +"+(costs.Count-2)+" more";
        return text;
    }

    // Only gear in other slots can support a transition. Saved gear is
    // evidence for a pairing, never proof of a passive or a resistance cap.
    static string Partner(Build build,Reference selected){
        if(build.Hybrid){
            var chest=build.ConfirmedPartner("body armours");
            var helm=selected.Slot=="helmets"?selected:build.ConfirmedPartner("helmets");
            if(chest==null || chest.Get("Evasion")==null || helm==null || helm.Get("Energy shield")==null)return null;
            return selected.Slot=="helmets"?"Saved chest has "+chest.Get("Evasion")+" evasion":"Saved ES helmet + evasion chest";
        }
        foreach(var slot in new[]{"bows","quivers","amulets"}){
            if(slot==selected.Slot)continue;
            var gear=build.ConfirmedPartner(slot);
            if(gear!=null && crit.Concat(bonus).Any(k=>gear.Get(k)!=null))
                return "Crit on saved "+Reference.Label(slot);
        }
        return null;
    }

    static string Advantage(string key){
        if(key=="Move speed")return "Higher movement speed";
        if(key=="30+ Spirit")return "Meets the 30 Spirit target";
        if(key=="Extra arrow")return "Fires an extra arrow";
        if(key=="Physical damage/sec")return "Higher physical DPS";
        if(key=="Elemental damage/sec")return "Higher elemental DPS";
        return "More "+key.ToLowerInvariant();
    }

    static decimal Roll(Reference item,string key){
        var value=item.Get(key);
        return value==null?0:Number(value);
    }
    static decimal BowDps(Reference item){
        return Roll(item,"Physical damage/sec")+Roll(item,"Elemental damage/sec");
    }
    static bool BowPenalty(Stat stat){
        return Targets.Penalty(stat.Text) ||
            Regex.IsMatch(stat.Text,@"\b(reduced|less|fewer)\b",RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(stat.Text,@"reduced attribute requirements$",RegexOptions.IgnoreCase);
    }
    static bool UnclearBow(Item item,Reference read){
        return item.Stats.Any(s=>
            Regex.IsMatch(s.Text,"projectile range",RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(s.Text,@"^[1-9][0-9]?% (reduced|increased) projectile range$",RegexOptions.IgnoreCase) ||
            Regex.IsMatch(s.Text,@"\baccuracy\b",RegexOptions.IgnoreCase) && read.Get("Accuracy")==null ||
            Regex.IsMatch(s.Text,@"level.*projectile",RegexOptions.IgnoreCase) && read.Get("Projectile levels")==null);
    }

    // Both directions evaluate the stronger bow against the same alternative.
    // A range cost is a playstyle trade. These cutoffs estimate neither hit
    // chance nor character DPS. No other penalty gets this exception.
    static GearPick BowCost(Item winner,Item alternative,Reference best,Reference other,bool swap){
        const int maxAccuracyLoss=50,maxRangeLoss=50;
        var penalties=winner.Stats.Where(BowPenalty).ToArray();
        var accuracy=other.Get("Accuracy");
        if(accuracy!=null && best.Get("Accuracy")==null)
            return new GearPick("Keep equipped for now","Cannot compare Accuracy on both bows");
        decimal loss=Roll(other,"Accuracy")-Roll(best,"Accuracy");
        if(penalties.Length==0 && loss<=0)return null;
        string warning="";
        if(penalties.Length>0){
            var range=Regex.Match(penalties[0].Text,@"^([1-9]\d?)% reduced projectile range$",RegexOptions.IgnoreCase);
            if(penalties.Length!=1 || !range.Success)
                return new GearPick("Keep equipped for now",penalties.Length==1 && penalties[0].Text.Length<=46?
                    penalties[0].Text:"Several penalties could offset the gain");
            bool shared=alternative.Stats.Any(s=>s.Text==penalties[0].Text);
            warning=range.Groups[1].Value+"% reduced "+(shared?"range on both":"projectile range");
            if(Number(range.Groups[1].Value)>maxRangeLoss)
                return new GearPick("Keep equipped for now",warning);
        }
        if(loss>0)warning+=(warning==""?"":"  ·  ")+"−"+loss+" Accuracy";
        decimal dps=BowDps(best),baseline=BowDps(other);
        decimal levels=Roll(best,"Projectile levels")-Roll(other,"Projectile levels");
        bool damage=dps>=baseline*1.10m;
        bool skill=levels>0 && dps>=baseline;
        if(loss>maxAccuracyLoss || !damage && !skill)
            return new GearPick("Keep equipped for now",loss>maxAccuracyLoss?"Too much accuracy lost":"Too little gain",drawback:warning);
        string gain=(swap?"+":"")+(damage?dps-baseline:levels)+(swap?" ":" more ");
        string why=gain+(damage?"bow DPS":"projectile skill level"+(levels==1?"":"s"));
        return new GearPick(swap?"Use candidate":"Keep equipped",why,swap?GearVerdict.Replace:GearVerdict.Keep,drawback:warning);
    }

    public static GearPick Choose(Item worn,Item next,Reference a,Reference b,Build build){
        if(build.Custom || Utility.Supports(a.Slot))return null;
        bool block;
        string eligibility=Requirements.Check(worn,a,b,build,out block);
        var pick=Score(worn,next,a,b,build,block);
        if(block && pick.Upgrade){
            pick=new GearPick("Check candidate requirements first",pick.Reason,before:pick.Before,
                drawback:pick.Drawback,requirement:pick.Requirement);
        }
        pick.Eligibility=eligibility;
        return pick;
    }
    static GearPick Score(Item worn,Item next,Reference a,Reference b,Build build,bool blocked){
        if(a.Slot=="belts" && Change(a.Get("Charm slots"),b.Get("Charm slots"))<0)
            return new GearPick("Check charm slots","Charm slots   "+a.Get("Charm slots")+" → "+(b.Get("Charm slots")??"check spare"));
        if(a.UnclearBonus!=null || b.UnclearBonus!=null)
            return new GearPick("Check both items","Recheck "+(a.UnclearBonus??b.UnclearBonus)+" on both quivers");
        if(a.Ambiguous || b.Ambiguous || worn.Stats.Concat(next.Stats).Any(s=>
            Regex.IsMatch(s.Text,@"\band (fire|lightning|cold) resistances?",RegexOptions.IgnoreCase)))
            return new GearPick("Check both items","Overlapping or combined rolls");
        bool missing;
        string cost=Cost(a,b,out missing);
        // These rolls aren't counted as targets. Keep their cost visible
        // even if another pair of targets already makes this a trade-off.
        if(a.Slot=="quivers" && (Change(a.Get("Accuracy"),b.Get("Accuracy"))<0 ||
            Change(a.Get("Projectile levels"),b.Get("Projectile levels"))<0))
            return new GearPick("Check quiver losses",cost);
        var active=Compare(worn,next,a,b);
        if(a.Slot=="bows" && active.Unknown=="Elemental damage/sec" &&
            !BadDamage(worn,a) && !BadDamage(next,b)){
            // A lower bound can justify keeping a bow, never recommending
            // a swap. Compare worn physical alone to BOTH spare damage lines.
            if(active.Better==null &&
                !UnclearBow(worn,a) && !UnclearBow(next,b) &&
                a.Get("Elemental damage/sec")==null && b.Get("Elemental damage/sec")!=null &&
                b.Get("Physical damage/sec")!=null && Roll(a,"Physical damage/sec")>=1.10m*BowDps(b) &&
                Arrows(worn)>Arrows(next) && Roll(a,"Projectile levels")>Roll(b,"Projectile levels")){
                var check=BowCost(worn,next,a,b,false);
                if(check==null || check.Verdict==GearVerdict.Keep)
                    return new GearPick("Keep equipped","Higher bow DPS and an extra arrow",GearVerdict.Keep,
                        drawback:check==null?null:check.Drawback);
                return check;
            }
            return new GearPick("No clear pick","Only one bow shows elemental damage");
        }
        if(active.Unknown!=null)return new GearPick("No clear pick","Compare "+active.Unknown+" on both items");
        var penalties=next.Stats.Where(s=>Targets.Penalty(s.Text)).ToArray();
        bool penalty=penalties.Length>0;
        if(a.Slot=="bows"){
            if(UnclearBow(worn,a) || UnclearBow(next,b))
                return new GearPick("Keep equipped for now","Check range, accuracy and skill levels");
            if(active.Wins && cost!=""){
                // Only a clear weapon AND skill upgrade can justify a conditional
                // swap. Neither tooltip proves that the character can spare Dex.
                var lost=resources.Where(key=>a.Get(key)!=null && Change(a.Get(key),b.Get(key))<0).ToArray();
                decimal gain=BowDps(b)-BowDps(a);
                if(lost.Length==1 && lost[0]=="Dexterity" && gain>=BowDps(a)*.10m &&
                    Roll(b,"Projectile levels")>Roll(a,"Projectile levels")){
                    var check=BowCost(next,worn,b,a,true);
                    if(check!=null && !check.Upgrade)return check;
                    decimal dex=Roll(a,"Dexterity")-Roll(b,"Dexterity");
                    return new GearPick("Use candidate if requirements allow","+"+gain+" bow DPS",GearVerdict.Replace,
                        drawback:check==null?null:check.Drawback,
                        requirement:"Only if gear and skills still work with "+dex+" less Dex");
                }
                return new GearPick("Keep equipped for now",cost.Length>48?"Check lost stats and requirements":cost);
            }
            if(active.Wins || active.Loses){
                var choice=active.Wins?BowCost(next,worn,b,a,true):BowCost(worn,next,a,b,false);
                if(choice!=null)return choice;
            }
        }
        bool staged=build.Hybrid && (a.Slot=="helmets" || a.Slot=="boots") ||
                    build.Crit && (a.Slot=="quivers" || a.Slot=="amulets");
        if(staged && (active.Wins || active.Loses)){
            var early=Build.Defaults()[0];
            var before=Compare(Examples.Regrade(worn,early),Examples.Regrade(next,early),a,b);
            // A shared improvement can hide a lost Early stat, for example
            // faster boots with no Life. Check the current setup separately.
            if(active.Wins && before.Better!=null && before.Worse!=null && !Resource(before.Worse)){
                string key=before.Worse;
                string value=a.Get(key);
                string loss=(value==null?"":value+" ")+key;
                string interim="Equipped  ·  "+loss;
                string partner=Partner(build,b);
                string need=build.Hybrid?"Ghost Dance":"optional crit swap";
                if(partner==null)need=build.Hybrid?"ES helmet + evasion chest":"crit on other gear";
                if(cost!="" || penalty)
                    return new GearPick("Keep equipped  ·  Check "+loss,
                        penalty || cost.Length>48?"Check penalties and requirements":cost,before:interim);
                if(!build.StageConfirmed || partner==null)
                    return new GearPick("Keep equipped  ·  Check "+need,
                        "Save candidate  ·  Equipped has "+loss,before:interim);
                return new GearPick("Check before swapping",
                    (build.Hybrid?"Hybrid":"Critical")+" active  ·  Equipped has "+loss,before:interim);
            }
            if(active.Wins && before.Loses || active.Loses && before.Wins){
                string stage=build.Hybrid?"Hybrid":"Critical";
                string partner=Partner(build,active.Wins?b:a);
                string key=before.Wins?before.Better:before.Worse;
                string value=(before.Wins?b:a).Get(key);
                string interim=(before.Wins?"Candidate":"Equipped")+"  ·  "+key+(value==null?"":"  "+value);
                bool ready=partner!=null && build.StageConfirmed;
                bool swap=ready?active.Wins:before.Wins;
                if(swap && blocked)
                    return new GearPick("Check candidate requirements first","Keep equipped until eligibility is clear",before:interim);
                if(swap && (penalty || cost!=""))
                    return new GearPick("Check before swapping",penalty || cost.Length>48?"Check losses and requirements on both items":cost,before:interim);
                if(ready)return new GearPick((active.Wins?"Use candidate":"Keep equipped")+" for "+stage,
                    partner+"  ·  Check "+(build.Hybrid?"Ghost Dance":"crit investment"),before:interim);
                return new GearPick((before.Wins?"Use candidate":"Keep equipped")+" before "+stage,
                    (active.Wins?"Save candidate":"Switch back")+" for "+(build.Hybrid?"Ghost Dance + evasion chest":"the crit swap"),before:interim);
            }
        }
        if(active.Loses)return new GearPick("Keep equipped",Advantage(active.Worse),GearVerdict.Keep);
        if(active.Better==null)return new GearPick("No clear pick","No advantage on readable build stats");
        if(active.Worse!=null && !Resource(active.Worse))
            return new GearPick("Trade-off","Gain "+active.Better+"  ·  Give up "+active.Worse);
        if(cost!=""){
            if(cost.Length>48 || penalty)return new GearPick("Check before swapping","Check losses and requirements on both items");
            return new GearPick(missing?"Keep equipped for now":"Use candidate if your gear allows",
                cost);
        }
        if(penalty){
            string detail=penalties.Length==1 && penalties[0].Text.Length<=46?penalties[0].Text:"Review penalties on the candidate";
            return new GearPick("Check before swapping",detail);
        }
        bool temporary=next.Matched<next.Targets.Length;
        string reason=Advantage(active.Better);
        if(temporary){
            string goal=next.Targets.First(t=>!t.Hit).Name;
            if(reason.Length+goal.Length<=32)reason+="  ·  Still need "+goal;
        }
        return new GearPick(temporary?"Use candidate for now":"Use candidate",reason,GearVerdict.Replace);
    }
}
