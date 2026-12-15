using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static void BowIdentityChecks(Model model){
        var build=Build.Defaults()[0];
        Func<string[],Item> bow=accuracy=>model.Read(new[]{"Winter Branch","Greatbow","Physical Damage: 177-350",
            "Attacks per Second: 1.27","50% reduced Projectile Range","+3 to Level of all Projectile Skills"}
            .Concat(accuracy).Select((s,i)=>new Fragment{Text=s,Box=new Rectangle(80,20+30*i,300,22)}),build);
        const string first="+74 to Accuracy Rating",second="+57 to Accuracy Rating",total="+131 to Accuracy Rating";
        var split=bow(new[]{first,second});
        var combined=bow(new[]{total});
        var spare=model.Read(new[]{"Ash Branch","Greatbow","Physical Damage: 150-250","Attacks per Second: 1.00",
            "+165 to Accuracy Rating","+2 to Level of all Projectile Skills"},build);
        Expect(build.Inspect("bows",split) && split.ReadyToCompare && build.Saved("bows").Get("Accuracy")=="131",
            "Alt identifies the two distinct flat bow Accuracy rows");
        foreach(bool reverse in new[]{false,true})
        foreach(bool detail in new[]{false,true}){
            Func<Item,Item,Comparison> match=(a,b)=>Comparison.Match(reverse?b:a,reverse?a:b,false,false,
                build.Snapshot(),Rectangle.Empty,true,detail);
            foreach(var shown in new[]{combined,split,bow(new[]{second,first})}){
                var result=match(shown,spare);
                Expect(result.Verdict.Title=="KEEP" && result.Verdict.Detail.Contains(reverse?"right":"left")
                    && result.Verdict.Condition.Contains("−34 Accuracy"),"same equipped bow across normal and detailed cards");
            }
            foreach(var partial in new[]{bow(new[]{first}),bow(new[]{second}),bow(new[]{"+130 to Accuracy Rating"}),
                bow(new[]{"+73 to Accuracy Rating","+58 to Accuracy Rating"})}){
                var miss=match(partial,spare);
                Expect(miss.Checklist.Pick==null && !miss.Verdict.Detail.Contains("Hold Alt") && !miss.Verdict.Next.Contains("Hold Alt"),
                    "a mismatched Shift read explains the failed match instead of repeating the first step");
            }
            var weak=Build.Defaults()[0];
            Expect(weak.Inspect("bows",spare),"save weaker bow");
            var upgrade=Comparison.Match(reverse?spare:split,reverse?split:spare,false,false,weak,Rectangle.Empty,true,detail);
            Expect(upgrade.Verdict.Title=="REPLACE" && upgrade.Verdict.Detail.Contains(reverse?"right":"left"),
                "the better bow also wins as a detailed spare");
        }
        var stashRows=new[]{"Ash Barrage","Tribal Bow","Physical Damage: 53-79","Elemental Damage: 23-36, 4-80",
            "Attacks per Second: 1.15","Targets can be affected by +1 of your poisons at the same time",
            "PRICE CHECK","43% increased Physical Damage","Adds 23 to 36 Cold Damage","Adds 4 to 80 Lightning Damage"}
            .Select((s,i)=>new Fragment{Text=s,Box=s=="PRICE CHECK"?new Rectangle(4,261,86,12):new Rectangle(180,30*i,320,22)}).ToArray();
        var stash=model.Read(stashRows,build);
        Expect(stash.Matched==2,"small Price Check label at the side cannot hide bow damage rows");
        stashRows[6].Box=new Rectangle(290,180,100,22);
        Expect(model.Read(stashRows,build).Matched==0,"a centered Price Check footer still ends the item");
        var worn=bow(new[]{total,"Bow Attacks fire an additional Arrow"});
        var stashBuild=Build.Defaults()[0];
        Expect(stashBuild.Inspect("bows",bow(new[]{first,second,"Bow Attacks fire an additional Arrow"})),"inspect the worn stash comparison bow");
        foreach(bool reverse in new[]{true,false}){
            var pair=Comparison.Match(reverse?stash:worn,reverse?worn:stash,false,false,stashBuild.Snapshot(),Rectangle.Empty);
            Expect(pair.Verdict.Title=="KEEP" && pair.Verdict.Detail.Contains(reverse?"right":"left") &&
                pair.Verdict.Condition.Contains("range"),"worn physical bow beats the mixed spare even counting its elemental damage");
        }
        Expect(Comparison.Match(combined,stash,true,false,build,Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
            "no mixed-damage decision without a confirmed extra arrow");
        Expect(Comparison.Match(stash,worn,true,false,Build.Defaults()[0],Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
            "never infer that a missing elemental damage row is zero to approve a swap");
        foreach(string element in new[]{"23-","300-400"}){
            var uncertain=Examples.Regrade(stash,build);
            uncertain.Properties[1]="Elemental Damage: "+element;
            Expect(Comparison.Match(worn,uncertain,true,false,stashBuild,Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
                "malformed or stronger elemental damage blocks a mixed bow decision");
        }
        var overlap=bow(new[]{first,second});
        overlap.Stats.Last().Box=overlap.Stats[overlap.Stats.Count-2].Box;
        var noPosition=bow(new[]{first,second});
        noPosition.Stats.Last().Box=Rectangle.Empty;
        foreach(var bad in new[]{overlap,noPosition,bow(new[]{first,first}),bow(new[]{first,second,first}),
            bow(new[]{first,"+57% to Accuracy Rating"}),bow(new[]{first,"57% increased Accuracy Rating"}),
            bow(new[]{first,second,"10% increased Accuracy Rating"})}){
            var fresh=Build.Defaults()[0];
            Expect(!fresh.Inspect("bows",bad) && !fresh.SeenOnAlt("bows"),"duplicate or mixed Accuracy stays unconfirmed");
            var failed=Comparison.Match(bad,spare,false,false,fresh.Snapshot(),Rectangle.Empty);
            Expect(failed.Checklist.Pick==null && !failed.Verdict.Detail.Contains("Hold Alt"),"failed Alt avoids a repeated prompt");
        }
        Expect(build.Track(Reference.Read(combined)) && build.SeenOnAlt("bows"),"same caption keeps an existing Alt match");
        Expect(build.Inspect("bows",combined),"a reread of the total keeps the split evidence");
        Expect(!build.Inspect("bows",bow(new[]{first})) && !build.SeenOnAlt("bows"),"one fragment cannot overwrite the confirmed total");
        Expect(build.Inspect("bows",combined) && build.Track(Reference.Read(spare)) && !build.SeenOnAlt("bows"),
            "a different caption clears Alt evidence");
    }
    static void CheckBanner(Bitmap layer,GearVerdict verdict){
        int colored=0;
        int bottom=(int)(layer.Width*31/500.0);
        for(int y=5;y<bottom;y++)for(int x=layer.Width/4;x<layer.Width*3/4;x++){
            var c=layer.GetPixel(x,y);
            if(verdict==GearVerdict.Replace?c.G>150 && c.G>c.R+30 && c.G>c.B+20:
                verdict==GearVerdict.Keep?c.R>155 && c.R>c.G+50 && c.G<c.B+30:
                c.R>200 && c.G>150 && c.G>c.B+45)colored++;
        }
        Expect(colored>40,"visible verdict accent "+verdict);
        var bg=layer.GetPixel(layer.Width/12,bottom-2);
        Expect(Math.Max(bg.R,Math.Max(bg.G,bg.B))<65 && bg.A>230,"dark tooltip background "+verdict);
    }
    static void FlippedQuivers(Model model){
        var build=Build.Defaults()[0];
        Func<string,string,Item> equipped=(damage,crit)=>model.Read(new[]{"Storm Thread","Volant Quiver",
            "Adds 10 to 16 Cold Damage to Attacks",damage+"% increased Damage with Bow Skills",
            crit+"increased Critical Hit Chance for Attacks"},build);
        var worn=equipped("33","10% ");
        var missed=equipped("33","");
        var other=model.Read(new[]{"Tide String","Broadhead Quiver","Adds 1 to 3 Physical Damage to Attacks",
            "Adds 2 to 3 Physical Damage to Attacks","Adds 8 to 11 Fire Damage to Attacks",
            "10% increased Critical Hit Chance for Attacks"},build);
        Expect(!WornReader.CompleteRetry(missed,equipped("34","10% ")) && WornReader.CompleteRetry(missed,worn),
            "a complete quiver retry cannot replace an existing roll");
        var footer=new Fragment{Text="CAN ONLY BE EQUIPPED IF YOU ARE WIELDING A",Box=new Rectangle(15,330,240,20)};
        Expect(Comparison.Restriction(footer,worn),"quiver usage text is not an equipped caption");
        footer.Text="EQUIPPED";
        Expect(!Comparison.Restriction(footer,worn),"caption still counts");
        footer.Text="EQUIPPED IF YOU ARE WIELDING A";
        Expect(!Comparison.Restriction(footer,worn),"don't discard a partial marker");
        var frame=new Rectangle(0,0,2560,1369);
        foreach(int x in new[]{243,2317}){
            var mouse=new Point(x,380);
            var far=new Point(x==243?1991:568,380);
            Expect(!Detect.Crop(frame,mouse).Contains(far) && Detect.Crop(frame,mouse,true).Contains(far),
                "comparison includes far tooltip at either edge");
        }
        var before=Comparison.Match(worn,other,false,false,build,frame);
        Expect(before.Verdict.LeftFact=="33% bow damage" && before.Verdict.RightFact=="8–11 fire damage" &&
            before.Verdict.Next.Contains("spare quiver") && before.Checklist.Pick==null,"name both quivers before choosing");
        Expect(build.Inspect("quivers",worn) && worn.ReadyToCompare,"saved quiver has two readable values");
        foreach(bool flip in new[]{true,false})foreach(bool detailed in new[]{true,false}){
            var result=Comparison.Match(flip?other:worn,flip?worn:other,false,false,build,frame,true,detailed);
            Expect(result.Verdict.Kind==GearVerdict.CheckFirst && result.Verdict.Title=="KEEP FOR NOW" &&
                result.Verdict.Detail.Contains("physical damage") && result.Checklist.SwapRequest==null &&
                (flip?result.Verdict.RightFact:result.Verdict.LeftFact)=="33% bow damage" &&
                !result.TrackEquipped(build),"ambiguous spare never wins or overwrites the Alt match");
        }
        var explicitSide=Comparison.Match(other,worn,true,false,build,frame);
        Expect(explicitSide.Verdict.Kind==GearVerdict.CheckFirst && !explicitSide.TrackEquipped(build),
            "duplicated physical bonuses cannot save a captioned quiver");
        Expect(build.Inspect("quivers",worn),"refresh quiver after rejected caption");
        var changed=Comparison.Match(equipped("34","10% "),other,false,false,build,frame);
        Expect(changed.Checklist.Pick==null && changed.Verdict.Title=="WORN ITEM UNKNOWN","different numbers never use the saved side");
        var single=model.Read(new[]{"Swift Branch","Volant Quiver","10% increased attack speed"},build);
        Expect(build.Inspect("quivers",single) && !single.ReadyToCompare,"one number cannot promise an Alt match");
    }
    static void VerdictChecks(Model model,string output=null){
        var build=Build.Defaults()[0];
        Func<int,int,int,int,Item> boots=(speed,life,fire,dex)=>model.Read(new[]{"Bound Boots",
            speed+"% increased Movement Speed","+"+life+" to maximum Life","+"+fire+"% to Fire Resistance",
            "+"+dex+" to Dexterity"},build);
        var worn=boots(20,63,38,24);
        var faster=boots(30,105,38,24);
        var slower=boots(15,45,38,24);
        var risky=boots(30,105,26,21);
        var items=new[]{faster,slower,risky};
        var expected=new[]{GearVerdict.Replace,GearVerdict.Keep,GearVerdict.CheckFirst};
        var names=new[]{"REPLACE","KEEP","CHECK FIRST"};
        var area=new Rectangle(20,130,720,310);
        using(var frame=new Bitmap(1920,1080)){
            for(int i=0;i<items.Length;i++){
                var pair=Comparison.Match(worn,items[i],true,false,build,area);
                var flip=Comparison.Match(items[i],worn,false,true,build,area);
                Expect(pair.Verdict.Kind==expected[i] && pair.Verdict.Title==names[i] &&
                    flip.Verdict.Title==names[i],"verdict follows caption "+names[i]);
                if(i<2)Expect(pair.Verdict.Detail.Contains(i==0?"right":"left") &&
                    flip.Verdict.Detail.Contains(i==0?"left":"right"),"name the correct side "+names[i]);
                else Expect(pair.Verdict.Detail.Contains("−12%") && pair.Verdict.Detail.Contains("−3 Dex"),"both swap costs");
                var box=pair.Place(frame,Point.Empty);
                using(var layer=pair.Render(box.Size)){
                    if(i<2)Expect(pair.Verdict.Height<=56,"compact single-line verdict");
                    else Expect(pair.Verdict.Benefit.Contains("+10%") && pair.Verdict.Benefit.Contains("+42") &&
                        pair.Verdict.Benefit==flip.Verdict.Benefit,"both boot gains accompany the losses in either order");
                    CheckBanner(layer,expected[i]);
                    if(output!=null)layer.Save(output+"-"+names[i].ToLowerInvariant().Replace(' ','-')+".png",ImageFormat.Png);
                }
            }
        }
        var unknown=Comparison.Match(worn,faster,false,false,build,area);
        var penalty=model.Read(new[]{"Bound Boots","30% increased Movement Speed","+105 to maximum Life",
            "+38% to Fire Resistance","+24 to Dexterity","20% reduced Attack Speed"},build);
        Expect(Comparison.Match(worn,penalty,true,false,build,area).Verdict.Title=="CHECK FIRST",
            "a penalty prevents a green banner even with better rolls");
        Expect(Comparison.Match(worn,boots(30,45,38,24),true,false,build,area).Verdict.Title=="CHECK FIRST",
            "a life loss and speed gain need a check");
        Expect(unknown.Verdict.Title=="WORN ITEM UNKNOWN" && unknown.Checklist.Pick==null &&
            unknown.Verdict.Detail.Contains("Hold Alt") && unknown.Verdict.Detail.Contains("release") && unknown.Verdict.Detail.Contains("Saved") &&
            unknown.Verdict.Next.Contains("spare") && unknown.Verdict.Next.Contains("Shift"),"name both items and release between keys");
        Expect(Comparison.Match(worn,worn,true,false,build,area).Verdict.Title=="CHECK FIRST","tie cannot imply a downgrade");
        var custom=new Build("Test"){Custom=true,Want="movement speed"};
        Expect(Comparison.Match(Examples.Regrade(worn,custom),Examples.Regrade(faster,custom),true,false,custom,area).Verdict==null,
            "no automatic verdict from custom keywords");
        using(var frame=new Bitmap(800,600)){
            foreach(int available in new[]{60,130,220}){
                var pair=Comparison.Match(worn,faster,true,false,build,new Rectangle(0,0,800,600-available));
                var box=pair.Place(frame,Point.Empty);
                Expect(box.Width==360 && box.Height<available && !box.IntersectsWith(pair.Cards),"compact verdict fits "+available);
                Expect(available==60?box.Height<60:available==130?box.Height>110:box.Height>160,
                    "retain as much detail as fits "+available);
                using(var layer=pair.Render(box.Size)){
                    CheckBanner(layer,GearVerdict.Replace);
                    if(output!=null)layer.Save(output+"-"+available+".png",ImageFormat.Png);
                }
            }
        }
    }
    static void BowVerdicts(Model model,string output=null){
        var early=Build.Defaults()[0];
        const string range="50% reduced Projectile Range";
        Func<int,int,string[],Item> bow=(dps,accuracy,extras)=>model.Read(new[]{"Greatbow","Bow",
            "Physical Damage: "+(dps-10)+"-"+(dps+10),"Attacks per Second: 1.00","30% increased Physical Damage"}
            .Concat(accuracy>0?new[]{"+"+accuracy+" to Accuracy Rating"}:new string[0]).Concat(extras),early);
        var weak=bow(200,165,new string[0]);
        var strong=bow(335,131,new[]{range});
        var levels=bow(200,131,new[]{"+3 to Level of all Projectile Skills",range});
        var area=new Rectangle(120,100,1440,490);
        Func<Item,Item,Comparison> pair=(x,y)=>Comparison.Match(x,y,true,false,early,area);
        const string level="+3 to Level of all Projectile Skills";
        var dexBow=bow(290,165,new[]{"+24 to Dexterity"});
        var big=bow(335,131,new[]{level,range,"Bow Attacks fire an additional Arrow"});
        var guarded=pair(dexBow,big);
        Expect(guarded.Verdict.Title=="REPLACE" && guarded.Verdict.Detail.Contains("right bow") &&
            pair(big,dexBow).Verdict.Title=="KEEP","bow DPS and levels upgrade with a Dexterity cost");
        Expect(guarded.Verdict.Requirement.Contains("24 less Dex") && guarded.Verdict.Condition.Contains("50%")
            && guarded.Verdict.Condition.Contains("−34 Accuracy"),"state every cost alongside the weapon gain");
        var moreDex=bow(335,165,new[]{level,"+15 to Dexterity"});
        var noRange=pair(dexBow,moreDex);
        Expect(noRange.Verdict.Requirement.Contains("9 less Dex") && noRange.Verdict.Condition==null,
            "warn about the difference rather than the whole Dexterity roll");
        foreach(var other in new[]{bow(318,131,new[]{level,range}),bow(335,100,new[]{level,range}),
            bow(335,131,new[]{level,"60% reduced Projectile Range"}),bow(335,131,new[]{level,"30% reduced Attack Speed"})})
            Expect(pair(dexBow,other).Verdict.Kind!=GearVerdict.Replace,"Dexterity warning cannot override another drawback");
        foreach(var extra in new[]{"+20% to Fire Resistance","+10 to Intelligence","+20 to Strength","+30 to Spirit"})
            Expect(pair(bow(290,165,new[]{"+24 to Dexterity",extra}),big).Verdict.Kind!=GearVerdict.Replace,
                "second resource cost blocks conditional upgrade "+extra);
        foreach(bool details in new[]{false,true}){
            var manual=Comparison.Match(dexBow,big,false,false,early,area,true,details,true);
            Expect(manual.LeftConfirmed && manual.Verdict.Kind==GearVerdict.Replace && !manual.TrackEquipped(early)
                && early.Saved("bows")==null,"session layout never saves a bow");
            var explicitRight=Comparison.Match(dexBow,big,false,true,early,area,true,details,true);
            Expect(!explicitRight.LeftConfirmed && explicitRight.Verdict.Kind==GearVerdict.Keep
                && explicitRight.Verdict.Detail.Contains("right bow"),"caption overrides manual left");
            using(var scene=new Bitmap(1920,1080)){
                var box=manual.Place(scene,Point.Empty);
                Expect(box.Top==596 && box.Right+box.Left==area.Right+area.Left,"lower edge and midpoint");
                using(var layer=manual.Render(box.Size)){
                    var stripe=layer.GetPixel(15,(int)(box.Width*62/500.0));
                    Expect(stripe.R>stripe.G && stripe.G>stripe.B,"visible amber requirement");
                    if(output!=null)layer.Save(output+(details?"-detail":"-dex")+".png",ImageFormat.Png);
                }
            }
        }
        var upgrade=pair(weak,strong);
        var keep=pair(strong,weak);
        var skill=pair(weak,levels);
        Expect(upgrade.Verdict.Title=="REPLACE" && upgrade.Verdict.Detail.Contains("right bow"),
            "equip the higher damage bow even with a known range cost");
        Expect(keep.Verdict.Title=="KEEP" && keep.Verdict.Detail.Contains("left bow"),
            "reversing the same bows recommends the same weapon");
        Expect(skill.Verdict.Kind==GearVerdict.Replace && skill.Verdict.Detail.Contains("+3 projectile") &&
            pair(levels,weak).Verdict.Kind==GearVerdict.Keep,"projectile levels can win at equal damage");
        foreach(var item in new[]{strong,levels}){
            var right=Comparison.Match(item,weak,false,true,early,area);
            var left=Comparison.Match(weak,item,false,true,early,area);
            Expect(right.Verdict.Kind==GearVerdict.Replace && right.Verdict.Detail.Contains("left bow") &&
                left.Verdict.Kind==GearVerdict.Keep && left.Verdict.Detail.Contains("right bow"),"bow choice follows the equipped marker");
            var unknown=Comparison.Match(weak,item,false,false,early,area);
            Expect(unknown.Verdict.Kind==GearVerdict.CheckFirst && unknown.Checklist.Pick==null &&
                unknown.Verdict.Condition==null,"unmarked bows without Alt evidence have no direction");
        }
        var baseBow=bow(1000,165,new string[0]);
        Func<Item,VerdictBanner> verdict=x=>pair(baseBow,x).Verdict;
        var modest=verdict(bow(1100,115,new[]{range}));
        Expect(modest.Kind==GearVerdict.Replace && modest.Condition.Contains("−50 Accuracy"),"10% weapon DPS and 50 Accuracy");
        var close=pair(baseBow,bow(1099,115,new[]{range}));
        Expect(close.Verdict.Kind==GearVerdict.CheckFirst && close.Verdict.Detail.Contains("Keep") &&
            close.Verdict.Condition.Contains("50%"),"9.9% is too close to trade range");
        foreach(var risky in new[]{
            bow(1200,114,new[]{range}),bow(1200,0,new[]{range}),bow(1200,130,new[]{"51% reduced Projectile Range"}),
            bow(1200,130,new[]{"500 reduced Projectile Range"}),bow(1200,130,new[]{range,range}),
            bow(1200,130,new[]{"20% reduced Attack Speed"}),bow(1200,130,new[]{range,"10% reduced Attack Speed"}),
            bow(1200,130,new[]{range,"20% reduced Accuracy Rating"}),bow(1200,130,new[]{range,"+25 to Accuracy Rating"}),
            bow(1200,130,new[]{range,"Elemental Damage: 20-30"}),bow(900,130,new[]{range,"+3 to Level of all Projectile Skills"})
        }){
            var result=verdict(risky);
            Expect(result.Kind==GearVerdict.CheckFirst && result.Detail.Contains("Keep") && result.Condition!=null,
                "an unsafe bow swap offers conservative guidance");
        }
        foreach(string unclear in new[]{"Reduced Projectile Range","to Accuracy Rating","50% Projectile Range"}){
            var result=pair(weak,bow(335,131,new[]{unclear}));
            Expect(result==null || result.Verdict.Kind==GearVerdict.CheckFirst,"do not skip an unclear cost: "+unclear);
        }
        var multi=bow(200,165,new[]{"Bow Attacks fire 2 additional Arrows"});
        var single=bow(335,131,new[]{"Bow Attacks fire an additional Arrow",range});
        Expect(pair(multi,single).Verdict.Kind==GearVerdict.CheckFirst,"a lower arrow count blocks a swap");
        var losingElement=pair(bow(200,165,new[]{"Elemental Damage: 20-40"}),
            bow(335,131,new[]{"Elemental Damage: 15-35",range}));
        Expect(losingElement.Verdict.Kind==GearVerdict.CheckFirst,"physical gains cannot erase elemental losses");
        var livingCost=pair(weak,bow(335,131,new[]{range,"10% reduced Mana Recovery"}));
        Expect(livingCost.Verdict.Kind==GearVerdict.CheckFirst,"an unpriced second penalty blocks a swap");
        Expect(pair(bow(200,165,new[]{range}),strong).Verdict.Condition.Contains("on both"),
            "the same range modifier on both bows is not a new loss");
        Expect(keep.Verdict.Detail.Contains("135 more bow DPS"),"KEEP explains the worn advantage instead of a swap delta");
        var lowerSkill=bow(200,165,new[]{"+2 to Level of all Projectile Skills"});
        Expect(pair(lowerSkill,levels).Verdict.Detail.Contains("+1 projectile skill level"),"one skill level at equal DPS");
        var moreDamage=bow(200,131,new[]{range,"Elemental Damage: 100-140"});
        var smallGain=bow(200,165,new[]{"Elemental Damage: 90-130"});
        Expect(pair(smallGain,moreDamage).Verdict.Kind==GearVerdict.CheckFirst,"use combined weapon DPS for the 10% threshold");
        foreach(var extra in new[]{"Bow Attacks fire an additional Arrow","+2 to Level of all Projectile Skills",
            "+20 to Dexterity","+20% to Fire Resistance"}){
            var risk=pair(bow(200,165,new[]{extra}),strong);
            Expect(risk.Verdict.Kind==GearVerdict.CheckFirst && risk.Verdict.Condition!=null,"range exception respects "+extra);
        }
        using(var frame=new Bitmap(1920,1080)){
            foreach(var sample in new[]{upgrade,keep,skill,close}){
                var v=sample.Verdict;
                Expect(v.Condition!=null && v.Condition.Contains("50%") &&
                    (sample==close || v.Condition.Contains("−34 Accuracy")),"show the range and accuracy cost together");
                var box=sample.Place(frame,Point.Empty);
                Expect(!box.IsEmpty && !box.IntersectsWith(area),"bow advice fits beside the items");
                using(var layer=sample.Render(box.Size)){
                    string name=sample==upgrade?"replace":sample==keep?"keep":sample==skill?"levels":"caution";
                    if(output!=null)layer.Save(output+"-"+name+".png",ImageFormat.Png);
                }
            }
        }
        using(var small=new Bitmap(800,600)){
            var sample=Comparison.Match(weak,strong,true,false,early,new Rectangle(0,0,800,515));
            var box=sample.Place(small,Point.Empty);
            Expect(box.Width==360 && box.Height>=52 && box.Height<=56,"compact bow verdict retains both lines");
            using(var layer=sample.Render(box.Size)){
                if(output!=null)layer.Save(output+"-compact.png",ImageFormat.Png);
            }
        }
    }
    static void PickChecks(Model model,string output=null){
        var presets=Build.Defaults();
        var early=presets[0];var hybrid=presets[2];var crit=presets[3];
        var area=new Rectangle(20,130,720,310);
        Func<Build,string[],string[],GearPick> pick=(build,x,y)=>
            Comparison.Match(model.Read(x,build),model.Read(y,build),true,false,build,area).Checklist.Pick;
        var slow=new[]{"Bound Boots","+70 to maximum Life","15% increased Movement Speed"};
        var fast=new[]{"Bound Boots","+70 to maximum Life","30% increased Movement Speed"};
        var full=fast.Concat(new[]{"+28% to Fire Resistance"}).ToArray();
        var upgrade=pick(early,slow,fast);
        Expect(upgrade.Upgrade && upgrade.Action=="Use candidate for now" && upgrade.Reason.Contains("movement speed"),"temporary upgrade on equal target counts");
        Expect(pick(early,slow,full).Action=="Use candidate","candidate fills all priorities");
        Expect(pick(early,fast,slow).Action=="Keep equipped","do not downgrade a shared roll");
        Expect(pick(early,fast,fast).Action=="No clear pick","ties have no winner");
        var a=model.Read(slow,early);var b=model.Read(fast,early);
        Expect(Comparison.Match(b,a,false,true,early,area).Checklist.Pick.Action==upgrade.Action,"equipped on right");
        Expect(Comparison.Match(b,a,false,false,early,area).Checklist.Pick==null,"no recommendation without equipped marker");
        Expect(pick(early,slow,new[]{"Bound Boots","+10 to maximum Life","30% increased Movement Speed"}).Action=="Trade-off","life versus speed");
        Expect(pick(early,full,new[]{"Bound Boots","+80 to maximum Life","+35% to Cold Resistance","30% increased Movement Speed"}).Action=="No clear pick","different elements");
        Expect(pick(early,slow,new[]{"Bound Boots","30% increased Movement Speed","+20 to maximum Life","+60 to maximum Life"}).Action=="Check both items","mixed duplicate and readable");
        Expect(pick(early,slow,new[]{"Bound Boots","+70 to maximum Life","+18% to Cold and Fire Resistances"}).Action=="Check both items","combined resistances");
        Expect(pick(early,slow,fast.Concat(new[]{"20% reduced Attack Speed"}).ToArray()).Action=="Check before swapping","unpriced penalty");
        Expect(!pick(early,new[]{"Iron Ring","Adds 2 to 14 Cold Damage to Attacks"},new[]{"Iron Ring","Adds 5 to 10 Cold Damage to Attacks"}).Upgrade,"crossing damage ranges");
        Expect(pick(early,new[]{"Iron Ring","Adds 2 to 9 Cold Damage to Attacks"},new[]{"Iron Ring","Adds 5 to 10 Cold Damage to Attacks"}).Upgrade,"both endpoints improve");
        Expect(pick(early,new[]{"Amber Amulet","+29 to Spirit"},new[]{"Amber Amulet","+30 to Spirit"}).Upgrade,"cross the Spirit target");
        var life=new[]{"Stone Guard","Ancestral Tiara","Evasion Rating: 121","+90 to maximum Life","+22 to Intelligence"};
        var shield=new[]{"Frost Ward","Ancestral Tiara","Energy Shield: 212","+22 to Intelligence"};
        Expect(pick(early,shield,life).Upgrade,"life and evasion for Early");
        var later=pick(hybrid,life,shield);
        Expect(later.Action=="Keep equipped before Hybrid" && later.Reason.Contains("Save candidate"),"save for transition with unknown chest");
        var withDex=life.Concat(new[]{"+27 to Dexterity"}).ToArray();
        var lessDex=shield.Concat(new[]{"+19 to Dexterity"}).ToArray();
        Expect(pick(hybrid,withDex,lessDex).Action==later.Action,"losing Dex cannot turn a future pick into an immediate swap");
        Expect(pick(hybrid,shield,life).Action=="Use candidate before Hybrid","temporary life piece");
        hybrid.Remember(Reference.Read(model.Read(new[]{"Monastic Garb","Armour: 220","+54 to maximum Life"},hybrid)));
        Expect(pick(hybrid,life,shield).Action==later.Action,"saved chest without evasion cannot confirm pairing");
        hybrid.Remember(Reference.Read(model.Read(Examples.Items[4],hybrid)));
        var frozen=hybrid.Snapshot();
        hybrid.Forget("body armours");
        Expect(pick(frozen,life,shield).Action==later.Action && pick(frozen,life,shield).Reason.Contains("Ghost Dance"),
            "an evasion chest cannot confirm Ghost Dance");
        frozen.StageConfirmed=true;
        var risk=pick(frozen,withDex,lessDex);
        Expect(!risk.Upgrade && risk.Reason=="−8 Dex" && risk.Before.Contains("Life"),"a saved chest cannot clear a Dexterity requirement");
        var now=pick(frozen,life,shield);
        Expect(now.Action=="Use candidate for Hybrid" && now.Reason.Contains("279") && now.Reason.Contains("Ghost Dance"),"check saved pairing and passive");
        Expect(pick(hybrid,life,shield).Action==later.Action && pick(frozen,shield,life).Action=="Keep equipped for Hybrid","snapshot and reverse direction");
        foreach(var build in new[]{hybrid,frozen}){
            var pair=Comparison.Match(model.Read(life,build),model.Read(shield,build),true,false,build,area);
            Expect(pair.Verdict.Title=="CHECK FIRST" && pair.Verdict.Condition==pair.Checklist.Pick.Action,"stage advice stays conditional");
            Expect(pair.Checklist.Rows.First().Value=="Equipped  ·  Life  90","show the interim advantage even when not a Hybrid target");
            using(var frame=new Bitmap(1920,1080)){
                var box=pair.Place(frame,Point.Empty);
                using(var layer=pair.Render(box.Size)){
                    if(output!=null)layer.Save(output+(build==hybrid?"-before.png":"-ready.png"),ImageFormat.Png);
                }
            }
        }
        var speed=new[]{"Broadhead Quiver","18% increased Projectile Speed"};
        var chance=new[]{"Broadhead Quiver","21% increased Critical Hit Chance for Attacks"};
        Expect(pick(presets[1],chance,speed).Upgrade,"Midgame projectile speed");
        crit.Remember(Reference.Read(model.Read(chance,crit)));
        Expect(pick(crit,speed,chance).Action=="Keep equipped before Critical","saved same slot cannot bootstrap crit");
        crit.Remember(Reference.Read(model.Read(Examples.Items[3],crit)));
        Expect(pick(crit,speed,chance).Action=="Keep equipped before Critical","saved amulet alone cannot confirm the crit swap");
        crit.StageConfirmed=true;
        Expect(pick(crit,speed,chance).Reason.Contains("saved amulet"),"saved crit complement");
        var custom=new Build("Speed"){Custom=true,Want="movement speed",Gear="boots"};
        Expect(pick(custom.ForRing(2),slow,fast)==null && custom.ForRing(2).Want==custom.Want,"custom rules snapshot and no guessed weights");
        var bow=new[]{"Greatbow","Physical Damage: 170-250","Attacks Per Second: 1.40","50% increased Physical Damage"};
        var weak=new[]{"Greatbow","Physical Damage: 70-110","Attacks Per Second: 1.55","40% increased Physical Damage","15% increased Attack Speed"};
        Expect(pick(early,weak,bow.Concat(new[]{"50% reduced Projectile Range"}).ToArray()).Drawback.Contains("50%"),"spell out the projectile penalty");
        Expect(pick(crit,new[]{"Broadhead Quiver","+15% to Critical Damage Bonus"},new[]{"Broadhead Quiver","+21% to Critical Damage Bonus"}).Upgrade,"compare crit damage");
        Expect(pick(early,new[]{"Broadhead Quiver","15% increased Bow Damage"},new[]{"Broadhead Quiver","25% increased Projectile Damage"}).Action=="No clear pick","distinct damage stats");
        Expect(pick(hybrid,new[]{"Bound Boots","+20 to maximum Energy Shield"},new[]{"Bound Boots","Energy Shield: 75","+20 to maximum Energy Shield"}).Action=="No clear pick","missing defense total");
        var ranged=pick(crit,weak.Concat(new[]{"+165 to Accuracy Rating"}).ToArray(),
            bow.Concat(new[]{"+131 to Accuracy Rating","50% reduced Projectile Range"}).ToArray());
        Expect(ranged.Upgrade && ranged.Drawback.Contains("−34 Accuracy") && ranged.Drawback.Contains("50%"),"surface both costs of higher bow damage");
        Expect(!pick(early,weak.Concat(new[]{"Bow Attacks fire an additional Arrow"}).ToArray(),bow).Upgrade,"no automatic recommendation when losing an arrow");
        Expect(!pick(early,weak.Concat(new[]{"Elemental Damage: 2-"}).ToArray(),bow).Upgrade,"malformed secondary damage cannot support a pick");
        Expect(pick(early,bow,weak).Action=="Keep equipped","more affixes cannot outvote physical damage per second");
        Expect(pick(early,bow,weak.Concat(new[]{"Elemental Damage: 45-60"}).ToArray()).Action=="No clear pick","one-sided damage channel");
    }
}
