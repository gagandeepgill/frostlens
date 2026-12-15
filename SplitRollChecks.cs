using System;
using System.Drawing;
using System.IO;
using System.Linq;

static class SplitRollChecks {
    static Item Card(Model model, Build build, string name, string basis, params string[] rows){
        return model.Read(new[]{name,basis}.Concat(rows).Select((line,i)=>
            new Fragment{Text=line,Box=new Rectangle(100,15+30*i,340,22)}),build);
    }
    public static void Run(Model model,Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        try{
            var profiles=new Profiles(path);
            var build=profiles.Selected;
            const string first="+113(100-119) to maximum Life",second="+22(20-25) to maximum Life";
            Func<string[],Item> hood=rows=>Card(model,build,"Stone Crown","Leatherbound Hood",
                new[]{"Evasion Rating: 456"}.Concat(rows).ToArray());
            // Older saves could keep just one of two advanced life lines.
            foreach(var row in new[]{first,second}){
                var previous=new Profiles(path);
                expect(previous.Selected.Inspect("helmets",hood(new[]{row})),"seed old helmet component");
                previous.Selected.Inventory.Pending.Add("helmets");
                previous.SaveGear();
                var recheck=new Profiles(path).Selected;
                expect(recheck.NeedsCheck("helmets") && recheck.Inspect("helmets",hood(new[]{first,second})) &&
                    recheck.Saved("helmets").Get("Life")=="135" && !recheck.NeedsCheck("helmets"),
                    "verified helmet split repairs either old component after restart");
                expect(!recheck.Inspect("helmets",hood(new[]{row})) && recheck.NeedsCheck("helmets") &&
                    !recheck.Inspect("helmets",hood(new[]{row})),"a repeated fragment cannot undo the repair");
                previous.Selected.ClearGear();previous.SaveGear();
            }
            profiles=new Profiles(path);build=profiles.Selected;
            var one=Reference.ReadWorn(hood(new[]{first}));
            expect(!Reference.ReadWorn(hood(new[]{"+135 to maximum Life"})).CanTrackOver(one),
                "a plain larger life roll does not prove a split");
            expect(!Reference.ReadWorn(hood(new[]{first,second})).CanTrackOver(Reference.ReadWorn(hood(new[]{"+112 to maximum Life"}))),
                "an unrelated previous life roll stays protected");
            expect(!Reference.ReadWorn(Card(model,build,"Stone Crown","Leatherbound Hood","Evasion Rating: 457",first,second)).CanTrackOver(one),
                "a different defence total blocks the split repair");
            expect(!Reference.Read(hood(new[]{first,second}),true).CanTrackOver(one),"Shift cannot perform the Alt repair");
            var old=hood(new[]{"+113 to maximum Life","+22 to maximum Life"});
            expect(build.Inspect("helmets",old) && build.Saved("helmets").Partial,"old ambiguous save remains partial");
            profiles.SaveGear();
            profiles=new Profiles(path);build=profiles.Selected;
            var total=hood(new[]{"+135 to maximum Life"});
            foreach(var order in new[]{new[]{first,second},new[]{second,first}}){
                var split=hood(order);
                expect(build.Inspect("helmets",split) && split.ReadyToCompare && build.Saved("helmets").Get("Life")=="135",
                    "two distinct ranged life lines upgrade a partial helmet");
                expect(build.Saved("helmets").MatchesAlt(Reference.Read(total)),"merged Shift life matches split Alt");
            }
            expect(Reference.Read(Examples.Regrade(hood(new[]{first,second}),build)).MatchesAlt(Reference.Read(total)),
                "the guide keeps advanced roll evidence");
            var damaged=hood(new[]{first,"+22(2M5) to maximum Life"});
            var prior=build.Saved("helmets");
            expect(prior.MissingFrom(damaged) && !prior.RecoveredBy(damaged) && prior.RecoveredBy(hood(new[]{first,second})),
                "a damaged range allows a retry but only the full split can confirm the saved values");
            expect(!prior.MissingFrom(hood(new[]{first,"+22(2M5) to maximum Life","+30 to Strength"})),
                "an unfamiliar roll prevents retry against a saved split");
            var partial=Reference.ReadWorn(hood(new[]{first,second,"to Lightning Resistance"}));
            expect(partial.Partial && partial.Get("Life")=="135","unrelated unreadable stat preserves verified sum only");
            var fragment=Reference.ReadWorn(hood(new[]{first,"to Lightning Resistance"}));
            expect(!fragment.CanTrackOver(partial),"partial fragment cannot replace the earlier split");
            expect(build.Track(Reference.Read(total)),"Shift total refreshes the helmet");
            profiles.SaveGear();
            foreach(var row in new[]{first,second,"+113 to maximum Life"}){
                var reloaded=new Profiles(path).Selected;
                expect(!reloaded.Inspect("helmets",hood(new[]{row})) && reloaded.NeedsCheck("helmets"),
                    "a fragment cannot replace the combined total after restart");
            }
            var overlap=hood(new[]{first,second});
            overlap.Stats.Last().Box=overlap.Stats.First().Box;
            var beside=hood(new[]{first,second});
            beside.Stats.Last().Box=new Rectangle(370,190,342,22);
            foreach(var invalid in new[]{overlap,beside,hood(new[]{first,first}),hood(new[]{first,second,second}),
                hood(new[]{first,"+22(17-22) to maximum Life"}),hood(new[]{first,"+126(110-130) to maximum Life"}),hood(new[]{first,"+22(30-39) to maximum Life"}),
                hood(new[]{first,"+22 to maximum Life"}),hood(new[]{first,"+22(20-25)% to maximum Life"}),
                model.Read(new[]{"Stone Crown","Leatherbound Hood",first,second},build),
                Card(model,build,"Helmet","Leatherbound Hood",first,second)}){
                var r=Reference.ReadWorn(invalid);
                expect(r==null || r.Get("Life")==null,"no unverified life sum");
            }
            var ring=Card(model,build,"Fire Sign","Ruby Ring","+25(20-30)% to Fire Resistance","+34(31-35)% to Fire Resistance","+40 to maximum Life");
            expect(build.Inspect("rings2",ring) && build.AtPosition("rings2").Get("Fire resist")=="59%",
                "ruby ring adds proven implicit and explicit fire resistance");
            var incomplete=Card(model,build,"Fire Sign","Ruby Ring","+25(20-30)% to Fire Resistance","+40 to maximum Life");
            expect(!build.Inspect("rings2",incomplete),"an implicit alone cannot replace the earlier ring total");
            var wrong=Card(model,build,"Fire Sign","Topaz Ring","+25(20-30)% to Fire Resistance","+34(31-35)% to Fire Resistance","+40 to maximum Life");
            expect(Reference.ReadWorn(wrong).Get("Fire resist")==null,"unrelated ring implicit cannot prove a split");
            const string iron="Adds 1 to 4 Physical Damage to Attacks",extra="Adds 8(6-10) to 16(12-17) Physical Damage to Attacks";
            const string kinetic="Adds 6(6-9) to 13(11-15) Physical Damage to Attacks";
            Func<string,string,string,Item> phys=(basis,implicitLine,prefix)=>Card(model,build,"Iron Sign",basis,implicitLine,prefix,"+40 to maximum Life");
            var physical=phys("Iron Ring",iron,extra);
            expect(build.Inspect("rings2",physical) && build.AtPosition("rings2").Get("Physical to attacks")=="9–20",
                "Iron Ring adds each endpoint to the matching prefix endpoint");
            var kineticItem=phys("Kinetic Ring",kinetic,extra);
            expect(build.Inspect("rings",kineticItem) && build.AtPosition("rings").Get("Physical to attacks")=="14–29",
                "Kinetic Ring validates its own ranged implicit");
            profiles.SaveGear();
            var ringBuild=new Profiles(path).Selected;
            expect(!ringBuild.Inspect("rings2",Card(model,ringBuild,"Iron Sign","Iron Ring",iron,"+40 to maximum Life")) &&
                ringBuild.NeedsCheck("rings2"),"dropped physical prefix cannot downgrade a stored ring");
            expect(Reference.Read(physical).MatchesAlt(Reference.Read(Card(model,build,"Iron Sign","Iron Ring",
                "Adds 9 to 20 Physical Damage to Attacks","+40 to maximum Life"))),"combined ring total agrees with Shift");
            var crossed=phys("Iron Ring",iron,extra);
            crossed.Stats[1].Box=crossed.Stats[0].Box;
            foreach(var invalid in new[]{crossed,phys("Iron Ring",extra,iron),phys("Ruby Ring",iron,extra),
                phys("Iron Ring",iron,iron),phys("Iron Ring",kinetic,extra),phys("Kinetic Ring",iron,extra),
                phys("Iron Ring",iron,"Adds 8 to 16 Physical Damage to Attacks"),
                phys("Iron Ring",iron,"Adds 8(6-10) to 16(12-18) Physical Damage to Attacks"),
                phys("Iron Ring",iron,"Adds 12(6-10) to 16(12-17) Physical Damage to Attacks"),
                Card(model,build,"Iron Sign","Iron Ring",iron,extra,extra,"+40 to maximum Life")}){
                var r=Reference.ReadWorn(invalid);
                expect(r!=null && r.Partial && r.Get("Physical to attacks")==null,"reject unverified physical split");
            }
            var quiver=Card(model,build,"Quick Wing","Volant Quiver","22(20-30)% increased Arrow Speed","18% increased Projectile Speed");
            var speed=Reference.ReadWorn(quiver);
            expect(speed.Get("Arrow speed")=="22%" && speed.Get("Projectile speed")=="18%","arrow speed and projectile speed stay separate");
            quiver=Card(model,build,"Quick Wing","Volant Quiver","increased Arrow Speed","18% increased Projectile Speed");
            expect(Reference.ReadWorn(quiver).Partial,"unreadable arrow speed triggers a retry");
        }finally{
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
        }
    }
}
