using System;
using System.Drawing;
using System.Linq;

static class LossChecks {
    static bool Has(string text,string part){return text!=null && text.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0;}
    public static void Run(Model model,Action<bool,string> expect){
        var cards=new Rectangle(0,0,800,515);
        foreach(var build in Build.Defaults())
        foreach(bool flip in new[]{false,true})
        foreach(bool detail in new[]{false,true}){
            Func<string[],string[],Comparison> pair=(x,y)=>Comparison.Match(model.Read(flip?y:x,build),
                model.Read(flip?x:y,build),!flip,flip,build,cards,true,detail);
            Func<string,string,string[]> quiver=(speed,stat)=>new[]{"Broadhead Quiver",speed+"% increased Attack Speed",stat};
            foreach(var stat in new[]{"+240 to Accuracy Rating","+2 to Level of all Projectile Skills"}){
                bool accuracy=stat.Contains("Accuracy");
                string key=accuracy?"Accuracy":"Projectile levels";
                var equipped=quiver("10",stat);
                var lost=pair(equipped,quiver("11",""));
                expect(lost.Verdict.Kind==GearVerdict.CheckFirst && lost.Verdict.Title==VerdictBanner.Keep && Has(lost.Verdict.Detail,key) &&
                    lost.Verdict.Detail.Contains(accuracy?"240":"2"),"quiver loss "+stat+" "+build.Name);
                expect(lost.Checklist.Left==1 && lost.Checklist.Right==1 && !lost.Keys.Contains(key),"no extra target or fake zero");
                using(var frame=new Bitmap(800,600)){
                    var area=lost.Place(frame,Point.Empty);
                    expect(!area.IsEmpty && area.Height<80,"compact loss warning");
                    using(var painted=lost.Render(area.Size))expect(painted.GetPixel(15,12).A>0,"paint caution");
                }
                var same=pair(equipped,quiver("11",stat));
                expect(same.Verdict.Kind==GearVerdict.Replace,"equal quiver bonus keeps speed upgrade");
                foreach(string missing in new[]{"","+?9"}){
                    var malformed=quiver("11",missing+stat.Substring(stat.IndexOf(' ')));
                    var unclear=pair(equipped,malformed);
                    expect(unclear!=null && unclear.Verdict.Kind==GearVerdict.CheckFirst &&
                        Has(unclear.Verdict.Detail,"unclear") && Has(unclear.Verdict.Detail,key),"name unreadable "+stat);
                    expect(!build.Snapshot().Inspect("quivers",model.Read(malformed,build)),"never save broken bonus");
                }
            }
            var trade=pair(new[]{"Broadhead Quiver","10% increased Attack Speed","20% increased Bow Damage","+240 to Accuracy Rating"},
                quiver("11","15% increased Bow Damage"));
            expect(Has(trade.Verdict.Detail,"240 Accuracy"),"mixed quiver rolls keep lost accuracy visible");
            var doubleLoss=pair(new[]{"Broadhead Quiver","10% increased Attack Speed","+240 to Accuracy Rating","+2 to Level of all Projectile Skills"},quiver("11",""));
            expect(doubleLoss.Verdict.Kind==GearVerdict.CheckFirst && Has(doubleLoss.Verdict.Detail,"240 Accuracy") &&
                Has(doubleLoss.Verdict.Detail,"2 Projectile levels"),"both lost rolls remain visible");
            var mixed=pair(new[]{"Broadhead Quiver","10% increased Attack Speed","+240 to Accuracy Rating","+2 to Level of all Projectile Skills","+40% to Fire Resistance"},quiver("11",""));
            expect(Has(mixed.Verdict.Detail,"240 Accuracy") && Has(mixed.Verdict.Detail,"2 Projectile levels") && mixed.Verdict.Detail.Contains("more"),"compact costs keep both quiver losses");
            foreach(var key in new[]{"+40% to Fire Resistance","+20% to Chaos Resistance","+30 to Spirit"}){
                var cost=pair(quiver("10",key),quiver("11",""));
                expect(cost.Verdict.Kind==GearVerdict.CheckFirst && Has(cost.Verdict.Detail,key.Split(' ')[2]),"retain warning for "+key);
            }
            if(!build.Hybrid && !build.Crit)continue;
            var old=build.Hybrid?new[]{"Bound Boots","20% increased Movement Speed","+100 to maximum Life"}:
                quiver("10","35% increased Projectile Speed");
            var next=build.Hybrid?new[]{"Bound Boots","25% increased Movement Speed"}:
                quiver("11","15% increased Critical Hit Chance for Attacks");
            string loss=build.Hybrid?"100":"35%";
            var future=pair(old,next);
            expect(future.Verdict.Kind==GearVerdict.CheckFirst && future.Verdict.Title==VerdictBanner.Keep &&
                future.Verdict.Detail.Contains(loss) && future.Verdict.Detail.Contains("current setup"),"protect current setup "+build.Name);
            expect(future.Checklist.Pick.Before.Contains(loss),"show interim roll");
            var gated=pair(old,next.Concat(new[]{"Requires: Level 70, 100 Dex"}).ToArray());
            expect(gated.Verdict.Title==VerdictBanner.Keep && gated.Verdict.Eligibility.Contains("100") &&
                gated.Verdict.Detail.Contains(loss),"requirements preserve interim advice");
            var ready=build.Snapshot();
            if(build.Hybrid){
                ready.Remember(Reference.Read(model.Read(Examples.Items[4],ready)));
                ready.Remember(Reference.Read(model.Read(Examples.Items[1],ready)));
            }else ready.Remember(Reference.Read(model.Read(Examples.Items[3],ready)));
            Func<Comparison> consider=()=>Comparison.Match(model.Read(old,ready),model.Read(next,ready),true,false,ready,cards,true,detail);
            var paired=consider();
            expect(paired.Verdict.Kind==GearVerdict.CheckFirst && paired.Verdict.Title==VerdictBanner.Keep &&
                paired.Verdict.Detail.Contains(loss),"gear cannot prove passives");
            ready.StageConfirmed=true;
            expect(consider().Verdict.Title==VerdictBanner.Keep && consider().Verdict.Detail.Contains(loss),
                "confirmed setup still shows cost");
            ready.Inventory.Pending.Add(build.Hybrid?"body armours":"amulets");
            expect(consider().Verdict.Condition==future.Verdict.Condition && consider().Verdict.Detail==future.Verdict.Detail,
                "stale gear cannot confirm transition");
            ready.ClearTracked();
            expect(!ready.StageConfirmed,"clear confirmation with old loadout");
        }
    }
}
