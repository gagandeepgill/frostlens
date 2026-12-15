using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;

static class RequirementChecks {
    public static void Run(Model model,Action<bool,string> expect){
        var build=Build.Defaults()[0];
        Func<string,int,Item> boot=(req,speed)=>model.Read(new[]{"Bound Boots","Item Level: 90",req,speed+"% increased Movement Speed"},build);
        var old=boot("Requires: Level 10, 15 Dex",20);
        var next=boot("Requires: Level 70, 100 Dex",30);
        expect(next.Stats.Count==1 && next.Needs.Summary=="Level 70, Dex 100","item level and required attributes are separate from rolls");
        foreach(bool left in new[]{true,false})foreach(bool detail in new[]{true,false}){
            var pair=Comparison.Match(left?old:next,left?next:old,left,!left,build,Rectangle.Empty,true,detail);
            expect(pair.Verdict.Title==VerdictBanner.Keep && pair.Verdict.Detail=="You may not be able to wear the spare yet (Level 70, Dex 100)." &&
                !pair.Checklist.Pick.Upgrade,"higher requirements block premature equip, said as a fact");
            expect(pair.Verdict.Eligibility=="Level 70, Dex 100  ·  Eligibility unknown","show unresolved requirements on either side");
            using(var layer=pair.Render(new Size(500,pair.Verdict.Height))){
                expect(Enumerable.Range(0,500).Any(x=>Enumerable.Range(44,18).Any(y=>layer.GetPixel(x,y).B>180)),"visible even in compact verdict");
            }
        }
        Func<Item,Item,VerdictBanner> compare=(a,b)=>Comparison.Match(a,b,true,false,build,Rectangle.Empty).Verdict;
        var totals=Requirements.Parse(new[]{"Level 70, 30 Str, 110 Dex, 50 Int"});
        build.ConfirmedStats=totals;
        var met=compare(old,next);
        expect(met.Kind==GearVerdict.Replace && met.Eligibility.Contains("Meets entered totals"),"higher requirements verified");
        var worn=model.Read(new[]{"Bound Boots","Requires Level 10, 15 Dexterity","20% increased Movement Speed",
            "+10 to Dexterity","+5 to all Attributes"},build);
        var blocked=compare(worn,next);
        expect(blocked.Kind==GearVerdict.CheckFirst && blocked.Eligibility.Contains("Dex 95 after removal"),"subtract direct and all attributes");
        expect(compare(old,boot("Requires Level 71, 110 Dex",30)).Eligibility.Contains("Level 70 after removal"),"unmet level");
        expect(compare(old,boot("Requires 30 Str, 110 Dex, 51 Int",30)).Eligibility.Contains("Int 50 after removal"),"unmet Int");
        expect(compare(old,boot("Requires 31 Strength",30)).Eligibility.Contains("Str 30 after removal"),"unmet Strength");
        foreach(string bad in new[]{"Requires: Level ?", "Requires 10O Dex","Requires Level 70, 99 Dex, 99 Dex","Requires 10000 Int","Requirements:"}){
            var uncertain=compare(old,boot(bad,30));
            expect(uncertain.Kind==GearVerdict.CheckFirst && uncertain.Eligibility.Contains("unknown"),"unreadable "+bad);
        }
        build.Inventory.Pending.Add("belts");
        expect(compare(old,next).Kind==GearVerdict.CheckFirst,"changed gear invalidates totals");
        build.Inventory.Pending.Clear();
        var candidate=boot("Requires Level 70, 111 Dex",30);
        candidate.Stats.Add(new Stat{Text="+40 to Dexterity"});
        expect(compare(old,candidate).Kind==GearVerdict.CheckFirst,"do not credit candidate toward its own requirement");
        var scaled=model.Read(new[]{"Bound Boots","20% increased Movement Speed","10% increased Dexterity"},build);
        expect(compare(scaled,next).Kind==GearVerdict.CheckFirst,"unverified scaling cannot establish eligibility");
        const string payload="{'character':{'name':'Sample','realm':'poe2','equipment':[{'inventoryId':'Boots','baseType':'Bound Boots','explicitMods':['30% increased Movement Speed']}]}}";
        Func<string,Equipment> read=json=>Equipment.Read(new MemoryStream(Encoding.UTF8.GetBytes(json.Replace('\'','"'))),model);
        read(payload).Apply(build);
        expect(build.Saved("boots").Needs==null && build.ConfirmedStats==null,"absent import requirements and no reused totals");
        read(payload.Replace("'explicitMods'","'requirements':[{'name':'Level','values':[['70',0]]},{'name':'Dex','values':[['100',0]]}],'explicitMods'")).Apply(build);
        expect(build.Saved("boots").Needs.Summary=="Level 70, Dex 100" && build.Saved("boots").Get("Dexterity")==null,
            "imported requirements are not attribute bonuses");
    }
}
