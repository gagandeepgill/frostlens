using System;
using System.IO;
using System.Linq;
using System.Text;

// PoB import cases from the import and saving audit (reliability plan E).
// Synthetic responses only: never the owner's poe_api_response.json.
static class ImportChecks {
    const string Ring=@"{'inventoryId':'Ring','baseType':'Iron Ring','explicitMods':['+30 to maximum Life']}";
    const string Chest=@"{'inventoryId':'BodyArmour','baseType':'Monastic Garb','properties':[{'name':'Evasion Rating','values':[['279',1]]}]}";
    static Equipment Load(Model model,string name,int set,params string[] gear){
        string json=("{'character':{'name':'"+name+"','league':'Test','realm':'poe2','equipment':["+string.Join(",",gear)+"]}}").Replace('\'','"');
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))return Equipment.Read(stream,model,set);
    }
    static Item Boots(Model model,Build b){
        return model.Read(Examples.Items[2],b);
    }

    public static void Run(Model model,Action<bool,string> expect){
        OtherPresets(model,expect);
        UnreadSlots(model,expect);
        Disclosure(model,expect);
        Mods(model,expect);
        SaveGuards(model,expect);
    }

    // Cases 1 and 2: a same-character import, either weapon set, leaves other
    // presets alone; a different character clears them and the preview says what.
    static void OtherPresets(Model model,Action<bool,string> expect){
        var presets=Build.Defaults();
        var early=presets[0];
        var mid=presets[1];
        var hybrid=presets[2];
        expect(mid.Inspect("boots",Boots(model,mid)),"Alt save boots on Midgame");
        Load(model,"Aster",1,Ring,Chest).Apply(early);
        expect(mid.Saved("boots")!=null && mid.LastImportKey!=null && mid.LastImportKey.Contains("Aster"),
            "a never-imported preset keeps its Alt save and takes the character");
        Load(model,"Aster",1,Ring,Chest).Apply(hybrid);
        expect(hybrid.Inspect("boots",Boots(model,hybrid)),"Alt save boots on Hybrid");
        var setTwo=Load(model,"Aster",2,Ring,Chest);
        expect(setTwo.Preview(early).Contains("Other presets keep their saves."),"same character preview promises no loss");
        setTwo.Apply(early);
        expect(mid.Saved("boots")!=null && hybrid.Saved("boots")!=null && hybrid.Saved("body armours")!=null &&
            !hybrid.NeedsCheck("body armours") && !hybrid.DifferentImport,"a weapon set switch keeps other presets' saves");
        Load(model,"Aster",1,Ring,Chest).Apply(early);
        expect(mid.Saved("boots")!=null && hybrid.Saved("boots")!=null,"a re-import of the same character keeps other presets");
        var other=Load(model,"Brannoc",1,Ring,Chest);
        var preview=other.Preview(early);
        expect(preview.Contains("Different character") && preview.Contains(mid.Name+": 1 Alt save removed") &&
            preview.Contains(hybrid.Name+": 1 Alt save removed, 2 imported slots need Alt again") &&
            preview.Contains(presets[3].Name+": nothing saved"),"a different character's preview names each preset's loss");
        expect(mid.Saved("boots")!=null,"the preview changes nothing");
        other.Apply(early);
        expect(mid.Saved("boots")==null && hybrid.Saved("boots")==null && hybrid.NeedsCheck("body armours") &&
            hybrid.DifferentImport,"a different character clears other presets");
        expect(Build.Character("Set 1\tAster\tTest\tpoe2")==Build.Character("Set 2\tAster\tTest\tpoe2") &&
            Build.Character("Set 1\tAster\tTest\tpoe2")!=Build.Character("Set 1\tAster\tOther\tpoe2") &&
            Build.Character("another set")=="another set","character identity ignores only the weapon set");
    }

    // Case 3: a slot the import cannot read keeps its saved item as pending.
    static void UnreadSlots(Model model,Action<bool,string> expect){
        var early=Build.Defaults()[0];
        expect(early.Inspect("boots",Boots(model,early)),"Alt save boots before import");
        var gloves=model.Read(Examples.Items[6],early);
        expect(early.Inspect("gloves",gloves),"Alt save gloves before import");
        foreach(var bad in new[]{
            @"{'inventoryId':'Boots','baseType':'Strange Boots','explicitMods':['+57 to maximum Life']}",
            @"{'inventoryId':'Boots','baseType':'Bound Boots','identified':false}"}){
            var b=early.Snapshot();
            var import=Load(model,"Aster",1,Ring,bad);
            var preview=import.Preview(b);
            expect(preview.Contains("boots    Not read (") && preview.Contains("Keeps saved North Stride, Hold Alt again") &&
                (preview.Contains("unknown base Strange Boots") || preview.Contains("unidentified")),"preview gives the reason for an unread slot");
            expect(preview.Contains("gloves    Empty in this file. Clears saved Frost Grip"),"preview names a save an empty slot clears");
            import.Apply(b);
            expect(b.Saved("boots")==null && b.NeedsCheck("boots") && b.StoredAt("boots").Name=="North Stride",
                "an unread slot keeps its save as Hold Alt again");
            expect(b.StoredAt("gloves")==null,"an empty slot in the file clears");
            expect(b.Inspect("boots",Boots(model,b)) && b.Saved("boots")!=null,"Alt confirms the kept boots");
        }
        var set2=Load(model,"Aster",2,Ring);
        var bow=early.Snapshot();
        var preview2=set2.Preview(bow);
        expect(preview2.Contains("bow    Not read (no swap weapon)") && preview2.Contains("quiver    Not read (no swap weapon)"),
            "an empty swap is not read as an empty bow");
        var swap=Load(model,"Aster",2,Ring,@"{'inventoryId':'Offhand2','baseType':'Strange Quiver','explicitMods':['24% increased Projectile Speed']}");
        expect(swap.Preview(bow).Contains("quiver    Not read (unknown base Strange Quiver)"),"a real swap item keeps its own reason");
    }

    // Case 4: file age, PoB link and an old file waiting for the next I.
    static void Disclosure(Model model,Action<bool,string> expect){
        var early=Build.Defaults()[0];
        var import=Load(model,"Aster",1,Ring,Chest);
        var now=new DateTime(2026,12,15,15,0,0,DateTimeKind.Utc);
        var fresh=import.Preview(early,now.AddMinutes(-12),now);
        expect(fresh.Contains("(12 min ago)") && !fresh.Contains("import again in PoB first") && !fresh.Contains("PoB build link"),
            "a fresh file shows its age without a warning");
        early.PobPath="linked.xml";
        var old=import.Preview(early,now.AddHours(-3),now);
        expect(old.Contains("(3 h ago). If you changed gear since, import again in PoB first.") &&
            old.Contains("This preset stays linked to linked.xml in PoB.") && !old.Contains("will be removed"),"an old file warns and the kept PoB link is named");
        expect(!Equipment.Old(now.AddMinutes(-59),now) && Equipment.Old(now.AddMinutes(-61),now),"one hour threshold");
        early.PobRevision="r1";
        expect(!early.ImportDropsLink(import.Source),"a preset never imported keeps its link");
        import.Apply(early,true);
        expect(early.PobPath=="linked.xml" && early.PobRevision=="r1" && early.Restored("body armours") && early.ConfirmedPartner("body armours")==null &&
            early.Saved("body armours")!=null,"an old import waits for the next I");
        import.Apply(early,false);
        expect(!early.Restored("body armours") && early.ConfirmedPartner("body armours")!=null,"a fresh import is trusted at once");
        // Owner, 16 Dec 2026: an import keeps the PoB link unless the character changes.
        var setTwo=Load(model,"Aster",2,Ring,Chest);
        expect(!early.ImportDropsLink(setTwo.Source) && !setTwo.Preview(early,now,now).Contains("will be removed"),
            "a weapon set switch of the same character keeps the link");
        setTwo.Apply(early);
        expect(early.PobPath=="linked.xml" && early.PobRevision=="r1","a same-character re-import keeps the link and its checked save");
        var other=Load(model,"Bryn",1,Ring,Chest);
        expect(early.ImportDropsLink(other.Source) && other.Preview(early,now,now).Contains(
            "Different character: this preset’s PoB link to linked.xml will be removed. Link the new character’s PoB save from the tray."),
            "a different character discloses that the link goes");
        other.Apply(early);
        expect(early.PobPath==null && early.PobRevision==null && !early.ImportDropsLink(other.Source),"a different character drops the link");
        var custom=new Build("custom"){Custom=true,PobPath="linked.xml"};
        expect(!custom.ImportDropsLink(other.Source),"a custom build is never imported into");
    }

    // Cases 5 and 6: never keep only one of two numbers for the same stat.
    static void Mods(Model model,Action<bool,string> expect){
        var b=Build.Defaults()[0];
        Load(model,"Aster",1,@"{'inventoryId':'Gloves','baseType':'Bound Cuffs','runeMods':['+25% to Fire Resistance'],'explicitMods':['+10% to Fire Resistance','+72 to maximum Life']}").Apply(b);
        var g=b.StoredAt("gloves");
        expect(g==null || g.Get("Fire resist")=="35%" || (g.Get("Fire resist")==null && g.Ambiguous),
            "a rune and an explicit fire line never keep only one number");
        Load(model,"Aster",1,"{'inventoryId':'Ring','baseType':'Iron Ring','explicitMods':['+30 to maximum Life\\n+12% to Cold Resistance']}").Apply(b);
        var r=b.StoredAt("rings");
        expect(r!=null && r.Get("Life")=="30" && r.Get("Cold resist")=="12%","a two-line modifier entry keeps both numbers");
    }

    // Case 7: SaveGear never writes what the reader rejects, and the door refuses it first.
    static void SaveGuards(Model model,Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        string file=Path.ChangeExtension(path,"gear");
        try{
            var store=new Profiles(path);
            var b=store.Selected;
            expect(b.Inspect("boots",Boots(model,b)),"save guard: boots");
            store.SaveGear();
            var good=File.ReadAllBytes(file);
            foreach(var name in new[]{"",null}){
                var bad=Reference.Read(new Item{Slot="rings",Base="Iron Ring",Name=name,Stats={new Stat{Text="+30 to maximum Life"}}});
                expect(!b.Remember(bad) && b.StoredAt("rings")==null,"the picker door turns a "+(name==null?"null":"empty")+" name away");
                // Past the door (GearLoadChecks covers each door): the read-back is the second net.
                b.TestStore("rings",bad);
                store.SaveGear();
                expect(store.GearError && File.ReadAllBytes(file).SequenceEqual(good) && new Profiles(path).Selected.SavedCount==1,
                    "a "+(name==null?"null":"empty")+" name is refused and the old file kept");
                b.Forget("rings");
                store.SaveGear();
                expect(!store.GearError,"saving works again once the bad slot is gone");
            }
            var mid=store.All[1];
            string real=mid.Name;
            mid.Name="Renamed";
            b.Forget("boots");
            store.SaveGear();
            expect(store.GearError && new Profiles(path).Selected.SavedCount==1,"a renamed preset is refused and the old file kept");
            mid.Name=real;
            store.SaveGear();
            expect(!store.GearError && new Profiles(path).Selected.SavedCount==0,"the save goes through with the real name");
            var kept=new Profiles(path);
            expect(kept.Selected.Inspect("boots",Boots(model,kept.Selected)),"save guard: boots again");
            Load(model,"Aster",1,Ring,@"{'inventoryId':'Boots','baseType':'Strange Boots','explicitMods':['+57 to maximum Life']}").Apply(kept.Selected);
            kept.SaveGear();
            var back=new Profiles(path).Selected;
            expect(!kept.GearError && back.NeedsCheck("boots") && back.StoredAt("boots").Name=="North Stride",
                "a kept unread slot survives a restart as Hold Alt again");
        }finally{
            foreach(var f in new[]{path,file,file+".lock"})if(File.Exists(f))File.Delete(f);
        }
    }
}
