using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static void SimulationChecks(Model model){
        var build=Build.Defaults()[0];
        build.PobPath="linked.xml";
        var old=model.Read(new[]{"Winter Step","Bound Boots","20% increased Movement Speed","+63 to maximum Life","+38% to Fire Resistance"},build);
        var next=model.Read(new[]{"Light Step","Bound Boots","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance"},build);
        foreach(int h in new[]{720,1088,1369,1700})
        using(var frame=new Bitmap(h*16/9,h)){
            var cards=new Rectangle(0,0,frame.Width,h*84/100);
            var pair=Comparison.Match(old,next,true,false,build,cards,true,true);
            var box=pair.Place(frame,Point.Empty);
            Expect(pair.Checklist.Simulation!=null && !box.IsEmpty && box.Top>cards.Bottom,"pending PoB fits below cards");
            // The worker accepts up to 24 letters. Even the last digit of a loss must survive.
            string prefix="PoB map · "+new string('W',24)+" DPS +100.0% · EHP -10.";
            using(var pending=pair.Render(box.Size)){
                pair.Checklist.Simulation=prefix+"1%";
                using(var first=pair.Render(box.Size)){
                    pair.Checklist.Simulation=prefix+"9%";
                    Expect(pair.Place(frame,Point.Empty)==box,"PoB result keeps pending bounds");
                    using(var second=pair.Render(box.Size)){
                        int changed=0,above=0;
                        for(int y=0;y<box.Height;y++)for(int x=0;x<box.Width;x++){
                            if(first.GetPixel(x,y)!=second.GetPixel(x,y))changed++;
                            if(y<box.Width*pair.Verdict.Height/500 && pending.GetPixel(x,y)!=second.GetPixel(x,y))above++;
                        }
                        Expect(changed>0 && above==0,"visible EHP digit with unchanged verdict at "+box.Width);
                    }
                }
            }
        }
    }
    static void GreatbowChecks(Model model){
        const string quality="+20% to Maximum Quality",range="50% reduced Projectile Range";
        foreach(var build in Build.Defaults()){
            build.PobPath="fixture.xml";
            Func<string,string[],Item> read=(basis,mods)=>model.Read(new[]{"Winter Branch",basis,"Bow",
                "Physical Damage: 170-250","Attacks per Second: 1.40"}.Concat(mods).Concat(new[]{
                "150% increased Physical Damage","Adds 20 to 40 Physical Damage","15% increased Attack Speed"}),build);
            var other=model.Read(new[]{"Ash Flight","Adherent Bow","Physical Damage: 70-110",
                "Attacks per Second: 1.55","40% increased Physical Damage","15% increased Attack Speed"},build);
            var supported=read("Snakewood Shortbow",new string[0]);
            Expect(GearScore.Rate(supported,build)!=null && Comparison.Match(other,supported,true,false,
                build,Rectangle.Empty,true,true).Checklist.SwapRequest!=null,"ordinary bow stays eligible for a linked check");
            var complete=read("Greatbow",new[]{"Quality: +40%",quality,range});
            Expect(GearScore.Rate(complete,build)!=null,"fit on verified Greatbow with actual quality");
            foreach(bool detail in new[]{true,false})foreach(bool worn in new[]{true,false}){
                var result=Comparison.Match(other,complete,!worn,worn,build,Rectangle.Empty,true,detail);
                Expect(result.Checklist.Fit!=null && result.Verdict.Condition.Contains("50%"),
                    "Greatbow fit retains the range cost");
                var request=result.Checklist.SwapRequest;
                Expect(detail?request!=null && request.Contains("Quality: 40") && request.Contains("Physical Damage") &&
                    request.Contains("Reduced Projectile Range") && request.Contains("Maximum Quality"):
                    request!=null && result.Checklist.Plain && request.Contains("card-plain"),
                    "detailed comparison sends quality, weapon values and both implicits; plain Shift asks the character");
            }
            foreach(var mods in new[]{new[]{quality,range},new[]{quality},new[]{range},new string[0],
                new[]{"Quality: +40%",quality},new[]{"Quality: +40%",range},new[]{"Quality: +41%",quality,range},
                new[]{"Quality: +40%",quality,range,range},new[]{"Quality: +40%",quality,range,"10% reduced Attack Speed"}}){
                var item=read("Greatbow",mods);
                Expect(item.Base=="Greatbow" && GearScore.Rate(item,build)==null,"no fit with either Greatbow implicit missing or unsupported");
                foreach(string mod in mods.Where(x=>!x.StartsWith("Quality:")))Expect(item.Stats.Any(s=>string.Equals(s.Text,mod,StringComparison.OrdinalIgnoreCase)),
                    "keep the visible Greatbow implicit "+mod);
                foreach(bool detail in new[]{false,true})foreach(bool worn in new[]{false,true}){
                    var pair=Comparison.Match(other,item,!worn,worn,build,Rectangle.Empty,true,detail);
                    Expect(pair!=null && pair.Checklist.Fit==null && pair.Checklist.LeftFit==null &&
                        pair.Checklist.RightFit==null && pair.Checklist.SwapRequest==null &&
                        pair.Checklist.Simulation==null,"no Greatbow comparison score or simulation");
                    Expect(pair.Keys.Contains("Physical damage/sec"),"Greatbow damage stays visible");
                    if(mods.Contains(range) && mods.Length<=3)Expect(pair.Verdict.Condition.Contains("50%"),"preserve the visible range penalty");
                }
            }
            foreach(var mods in new[]{new[]{quality},new string[0]}){
                var unknown=read("",mods);
                Expect(unknown!=null && unknown.Base=="Bows" && GearScore.Rate(unknown,build)==null,
                    "a class-only bow read cannot rule out the missing Greatbow penalty");
                var pair=Comparison.Match(unknown,other,true,false,build,Rectangle.Empty,true,true);
                Expect(pair!=null && pair.Checklist.Fit==null && pair.Checklist.SwapRequest==null,
                    "no comparison score or swap when the bow base is missing");
            }
        }
    }
}
