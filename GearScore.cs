using System;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// Adapted from Path of Upgrading's gearscore.cpp. See Path-of-Upgrading-LICENSE.txt.
// FrostLens anchors quality to Ice Shot targets, not character DPS.
sealed class GearScore {
    public int Points;
    public string Grade {get{return Points>=85?"S":Points>=70?"A":Points>=55?"B":Points>=40?"C":"D";}}
    public readonly List<string> Breakdown=new List<string>();

    // Benchmarks are goals, not assertions about maximum legal rolls.
    static readonly Dictionary<string,double> goals=new Dictionary<string,double>{
        {"Life",120},{"Move speed",30},{"Elemental resist",75},{"Attack speed",15},
        {"Physical scaling",150},{"Added damage",50},{"Cold or phys. to attacks",20},
        {"Crit chance",40},{"Crit damage",30},{"Projectile levels",3},{"Bow damage",40},
        {"Projectile speed",30},{"30+ Spirit",30},{"Intelligence",35},{"Strength",35},
        {"Evasion",500},{"Energy shield",200}
    };
    static double Quality(string line,string name){
        var nums=Regex.Matches(line,@"\d+(?:[.,]\d+)?").Cast<Match>()
            .Select(m=>double.Parse(m.Value.Replace(',','.'),CultureInfo.InvariantCulture)).ToArray();
        if(nums.Length==0 || nums.Length>2 || line.Contains("("))return 0;
        double cap=goals[name], value=nums.Average();
        string lower=line.ToLowerInvariant();
        if(name=="Elemental resist")value*=lower.Contains("all elemental")?3:lower.Contains(" and ")?2:1;
        if(line.Contains("%") && (name=="Life" || name=="Evasion" || name=="Energy shield"))
            cap=name=="Life"?10:100;
        if(name=="Crit chance" && lower.Contains("to critical"))cap=5;
        return Math.Min(1,value/cap);
    }
    public static GearScore Rate(Item item,Build build){
        // The class-only fallback "Bows" can hide a Greatbow and its range penalty (#32).
        if(item==null)return null;
        bool greatbow=string.Equals(item.Base,"Greatbow",StringComparison.OrdinalIgnoreCase);
        const string range="50% reduced Projectile Range";
        if(greatbow && (item.Slot!="bows" || !item.ExactBase || item.GreatbowQuality==null ||
            Market.PhysicalDps(item)<=0 || item.Stats.Count(s=>s.Text.Equals(range,StringComparison.OrdinalIgnoreCase))!=1 ||
            item.Stats.Count(s=>s.Text.Equals("+20% to Maximum Quality",StringComparison.OrdinalIgnoreCase))!=1 ||
            item.Stats.Count(s=>Regex.IsMatch(s.Text,"maximum quality|projectile range",RegexOptions.IgnoreCase))!=2))return null;
        if((item.Slot=="bows" && (string.IsNullOrWhiteSpace(item.Base) ||
                string.Equals(item.Base,"Bows",StringComparison.OrdinalIgnoreCase))) ||
            build.Custom || item.State=="Check reading" || item.State=="Off build" ||
            item.Stats.Any(s=>s.Detail=="value unclear" ||
                Targets.Penalty(s.Text) && !(greatbow && s.Text.Equals(range,StringComparison.OrdinalIgnoreCase))))return null;
        var targets=Targets.For(build,item.Slot);
        if(targets.Length==0 || targets.Any(t=>!goals.ContainsKey(t.Name)))return null;
        var score=new GearScore();
        double ideal=0,total=0;
        for(int i=0;i<targets.Length;i++){
            var goal=targets[i];
            int weight=i==0?3:i==1?2:1;
            var lines=item.Stats.Where(s=>s.Kind!=Kind.Low).Select(s=>s.Text)
                .Concat(item.Properties).Where(s=>Targets.Eligible(goal,s,build))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            // A displayed defence already includes its local modifiers.
            bool defence=goal.Name=="Evasion" || goal.Name=="Energy shield";
            double quality=0;
            foreach(string line in lines){
                double q=Quality(line,goal.Name);
                quality=defence?Math.Max(quality,q):Math.Min(1,quality+q);
            }
            ideal+=weight;
            total+=weight*quality;
            score.Breakdown.Add(goal.Name+"   "+Math.Round(quality*100)+"%   ×"+weight);
        }
        score.Points=(int)Math.Round(100*total/ideal,MidpointRounding.AwayFromZero);
        return score;
    }
}
