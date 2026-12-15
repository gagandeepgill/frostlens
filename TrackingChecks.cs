using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    static void EquipmentChecks(Model model){
        const string boot=@"{ 'inventoryId':'Boots','name':'Fleet','baseType':'Bound Boots',
            'explicitMods':['20% increased Movement Speed','+63 to maximum [Life]'] }";
        const string more=@",{ 'inventoryId':'Ring','baseType':'Iron Ring','explicitMods':['+30 to maximum Life'] },
            { 'inventoryId':'Ring2','baseType':'Iron Ring','implicitMods':['+50 to maximum Life'] },
            { 'inventoryId':'Weapon','baseType':'Greatbow','properties':[
                {'name':'[Physical Damage]','values':[['150-250',1]]},
                {'name':'Elemental Damage','values':[['10-20',4],['30-40',5]]},
                {'name':'Attacks per Second','values':[['1.50',0]]}] },
            { 'inventoryId':'Offhand','baseType':'Broadhead Quiver','explicitMods':['18% increased Projectile Speed'] },
            { 'inventoryId':'Weapon2','baseType':'Greatbow','properties':[] },
            { 'inventoryId':'Helm','baseType':'Ancestral Tiara','properties':[{'name':'Energy Shield','values':[['245',1]]}] },
            { 'inventoryId':'BodyArmour','baseType':'Monastic Garb','properties':[{'name':'[Evasion|Evasion Rating]','values':[['279',1]]}] },
            { 'inventoryId':'Belt','baseType':'Double Belt','explicitMods':['+25 to Strength'] },
            { 'inventoryId':'Amulet','baseType':'Amber Amulet','explicitMods':['+32 to Spirit'] },
            { 'inventoryId':'Gloves','baseType':'Bound Cuffs','runeMods':['+25% to Fire Resistance'],'explicitMods':['+72 to maximum Life'] }";
        const string payload="{'character':{'name':'Sample','league':'Test','realm':'poe2','equipment':["+boot+more+"]}}";
        Func<string,Equipment> read=json=>Equipment.Read(new System.IO.MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(json.Replace('\'','"'))),model);
        var all=read(payload);
        Expect(all.Count==10,"all equipment slots including both rings");
        foreach(var b in Build.Defaults()){
            Expect(all.Preview(b).Contains("10 of 10") && b.Saved("boots")==null,"preview never commits");
            all.Apply(b);
            Expect(b.Saved("rings").Get("Life")=="30" && b.ForRing(2).Saved("rings").Get("Life")=="50","ring IDs");
            Expect(b.Saved("bows").Get("Physical damage/sec")=="300" && b.Saved("bows").Get("Elemental damage/sec")=="75","first weapon set");
            Expect(b.Saved("body armours").Get("Evasion")=="279" && b.Saved("helmets").Get("Energy shield")=="245","displayed defense");
            Expect(b.Saved("boots").Get("Life")=="63" && b.Saved("gloves").Get("Fire resist")=="25%","linked text and runes");
            foreach(var row in Examples.Items.Take(9)){
                var i=model.Read(row,b);
                Expect(b.Saved(i.Slot)!=null && i.Changes.Length>0,"compared "+i.Slot+" for "+b.Name);
            }
            Expect(model.Read(Examples.Items[2],b).Comparison.Contains("20% → 30%"),"import to comparison");
            var partial=read(payload.Replace(more,""));
            Expect(partial.Preview(b).Contains("1 of 10") && b.Saved("rings")!=null,"cancel preserves previous set");
            partial.Apply(b);
            Expect(b.Saved("boots")!=null && b.Saved("bows")==null && b.Saved("rings")==null && b.ForRing(2).Saved("rings")==null,"confirmed replacement clears stale gear");
        }
        var second=read(payload.Replace(boot+more,"{'inventoryId':'Ring2','baseType':'Iron Ring','explicitMods':['+33 to maximum Life']}"));
        var only=Build.Defaults()[0];
        second.Apply(only);
        Expect(only.Ring==2 && only.Saved("rings").Get("Life")=="33" && only.ForRing(1).Saved("rings")==null,"only second ring present");
        var minimal=payload.Replace(more,"");
        foreach(var bad in new[]{"{}",new string('x',4194305),payload.Substring(0,payload.Length-5),payload.Replace("poe2","pc"),
            minimal.Replace("Bound Boots","Iron Ring"),minimal.Replace(boot,boot+","+boot),
            minimal.Replace("Boots','name","Weapon2','name"),minimal.Replace("'name':'Fleet'","'identified':false"),
            minimal.Replace("equipment","inventory"),minimal.Replace("Sample","") }){
            bool rejected=false;
            try{read(bad);}catch(System.IO.InvalidDataException){rejected=true;}
            catch(System.Runtime.Serialization.SerializationException){rejected=true;}
            catch(System.Xml.XmlException){rejected=true;}
            Expect(rejected,"reject wrong or incomplete response");
        }
        Expect(read(payload.Replace("'realm':'poe2'","'realm':'pc','skills':[]")).Count==10,"platform realm with PoE 2 skills");
    }
    static void TrackingChecks(Model model){
        var presets=Build.Defaults();
        var build=presets[2];
        Func<string[],Item> read=lines=>model.Read(lines,build);
        Func<Item,Item,Comparison> pair=(worn,candidate)=>Comparison.Match(worn,candidate,true,false,build,Rectangle.Empty);
        var chest=read(Examples.Items[4]);
        var plain=read(new[]{"Heavy Coat","Monastic Garb","Armour: 220","+54 to maximum Life"});
        var manual=Reference.Read(plain);
        var life=read(new[]{"Stone Guard","Ancestral Tiara","Evasion Rating: 121","+90 to maximum Life","+22 to Intelligence"});
        var shield=read(new[]{"Frost Ward","Ancestral Tiara","Energy Shield: 212","+22 to Intelligence"});
        build.Remember(manual);
        Expect(pair(life,shield).Checklist.Pick.Action=="Keep equipped before Hybrid","no evasion on the original chest");
        build.StageConfirmed=true;
        var swap=pair(chest,plain);
        Expect(!build.IsTracked("body armours") && swap.TrackEquipped(build) && build.IsTracked("body armours"),"commit marked evasion chest");
        Expect(pair(life,shield).Checklist.Pick.Action=="Use candidate for Hybrid","tracking one slot changes the next recommendation in another");
        Expect(read(new[]{"Monastic Garb","Evasion Rating: 325","+71 to maximum Life"}).Changes.Any(t=>t.Contains("279 → 325")),"next Alt inspection uses the tracked reference");
        var snapshot=build.Snapshot();
        Expect(pair(plain,chest).TrackEquipped(build) && pair(life,shield).Checklist.Pick.Action=="Keep equipped before Hybrid","replacing tracked chest removes old evasion");
        Expect(snapshot.Saved("body armours").Get("Evasion")=="279" && presets[0].Saved("body armours")==null,"isolated in-flight snapshot and independent builds");
        swap.TrackEquipped(build);
        build.ClearTracked();
        Expect(build.Saved("body armours")==null && build.NeedsCheck("body armours"),"a different tracked chest leaves the old manual chest stale");
        Expect(pair(plain,chest).TrackEquipped(build),"reconfirm the original chest");
        build.ClearTracked();
        Expect(build.Saved("body armours")==manual,"disable restores a confirmed unchanged reference");
        swap.TrackEquipped(build);build.Remember(manual);
        Expect(build.Saved("body armours")==manual && !build.IsTracked("body armours"),"explicit save overrides tracked gear");
        swap.TrackEquipped(build);build.Forget("body armours");
        Expect(build.Saved("body armours")==null,"clear removes both layers");
        foreach(var lines in Examples.Items.Take(9)){
            var item=read(lines);
            if(item.Slot=="rings")continue;
            Expect(pair(item,item).TrackEquipped(build) && build.Saved(item.Slot).Same(Reference.Read(item)),"track "+item.Slot);
        }
        var ring=read(Examples.Items[7]);
        var first=Reference.Read(ring);
        var second=Reference.Read(read(new[]{"Iron Ring","+75 to maximum Life"}));
        build.ReplaceGear(new[]{manual},first,second);
        Expect(build.Saved("body armours")==manual && build.Saved("boots")==null,"import replaces all automatic observations");
        build.Ring=2;
        Expect(!pair(ring,ring).TrackEquipped(build) && build.Saved("rings")==second && build.ForRing(1).Saved("rings")==first,"no guessed ring assignment");
        var custom=new Build("Movement"){Custom=true,Want="movement speed"};
        Expect(!swap.TrackEquipped(custom) && custom.Saved("body armours")==null,"custom profiles stay independent");
        var old=read(new[]{"Old Pair","Bound Boots","+17 to maximum Life","25% increased Movement Speed"});
        var other=read(new[]{"New Pair","Bound Boots","+85 to maximum Life"});
        var prior=Reference.Read(old);
        build.Remember(prior);
        foreach(var bad in new[]{
            new[]{"Old Pair","Bound Boots","+17 to maximum Life"},
            new[]{"Bound Boots","+17 to maximum Life","+58 to maximum Life","25% increased Movement Speed"},
            new[]{"Bound Boots","+25% to Cold and Fire Resistances"}}){
            var comparison=pair(read(bad),other);
            Expect(comparison!=null && !comparison.TrackEquipped(build) && build.Saved("boots")==prior,"skip partial, duplicate or numberless readings");
        }
        Expect(pair(other,old).TrackEquipped(build) && build.Saved("boots").Get("Move speed")==null,"a different pair replaces the whole reference");
    }
    static void SlotChecks(Model model){
        var changed=new[]{
            "Adds 7 to 15 Cold Damage to Attacks","Energy Shield: 288","35% increased Movement Speed",
            "+38 to Spirit","Evasion Rating: 406","Physical Damage: 80-150","9% increased Attack Speed",
            "+52 to maximum Life","+30 to Strength"
        };
        var rowIndex=new[]{3,3,3,3,3,3,7,4,3};
        var wanted=new[]{"5–10 → 7–15","212 → 288","30% → 35%","32 → 38","279 → 406","131 → 161",
            "8% → 9%","49 → 52","24 → 30"};
        foreach(var b in Build.Defaults()){
            for(int n=0;n<9;n++){
                var original=model.Read(Examples.Items[n],b);
                var reference=Reference.Read(original);
                b.Remember(reference);
                var next=Examples.Items[n].ToArray();
                next[rowIndex[n]]=changed[n];
                var other=model.Read(next,b);
                Expect(other.Comparison!=null && other.Comparison.Contains(wanted[n]),b.Name+" "+original.Slot+" "+other.Focus);
                Expect(Examples.Regrade(other,b).Focus==other.Focus,"guide and overlay agree on "+other.Slot);
                Expect(!Reference.Read(other).Same(reference),"same name different stats "+other.Slot);
            }
            var ring1=b.Saved("rings");
            var ring2=model.Read(new[]{"Winter Sign","Iron Ring","Ring","+40% to Fire Resistance","+49 to maximum Life"},b);
            Expect(!ring1.Same(Reference.Read(ring2)),"same name and life but different resistances");
            Expect(ring2.Changes.Length==1 && ring2.Changes[0].StartsWith("Life"),"never mix fire with cold");
            b.Ring=2;
            Expect(b.Saved("rings")==null,"ring 2 starts empty");
            b.Remember(Reference.Read(ring2));
            var third=model.Read(new[]{"Iron Ring","+20% to Fire Resistance","+28% to Cold Resistance"},b);
            Expect(third.Comparison.Contains("Ring 2") && third.Comparison.Contains("40% → 20%"),"ring 2 comparison");
            var trial=b.ForRing(1);
            Expect(Examples.Regrade(third,trial).Comparison.Contains("Ring 1") && b.Ring==2,"preview doesn't switch active ring");
            b.Forget("rings");
            Expect(b.Saved("rings")==null && b.ForRing(1).Saved("rings")==ring1,"independent ring removal");
            var mixed=model.Read(new[]{"Iron Ring","12% increased maximum Life","Adds 4 to 8 Physical Damage to Attacks"},trial);
            Expect(mixed.Comparison==null && mixed.Focus.Contains("No matching"),"no comparing different damage types or life units");
            var repeated=model.Read(new[]{"Iron Ring","+5 to maximum Life","+12 to maximum Life"},trial);
            Expect(Reference.Read(repeated)==null,"skip duplicate ambiguous life values");
            var conditional=model.Read(new[]{"Iron Ring","+50 to maximum Life while moving"},trial);
            Expect(Reference.Read(conditional)==null,"ignore conditional bonuses");
            var armor=Reference.Read(model.Read(Examples.Items[4],b));
            Expect(armor.Get("Evasion")=="279" && armor.Get("Energy shield")=="87","use displayed defenses without adding modifiers again");
            var bow=model.Read(new[]{"Greatbow","Bow","Physical Damage: 150-250","Elemental Damage: 10-20, 30-40","Attacks Per Second: 1.50","11% increased Attack Speed"},b);
            Expect(Reference.Read(bow).Get("Elemental damage/sec")=="75" && Reference.Read(bow).Get("Physical damage/sec")=="300","elemental and physical rates stay separate");
            bow.Properties[1]="Elemental Damage: 10-20, ???";
            Expect(Reference.Read(bow).Get("Elemental damage/sec")==null,"incomplete damage ranges");
            Expect(Reference.Read(model.Read(Examples.Items[9],b))==null,"outside Ice Shot equipment");
        }
    }
}
