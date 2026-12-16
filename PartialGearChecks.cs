using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Security.Cryptography;

static class PartialGearChecks {
    static string Version(string path){
        byte[] bytes=File.ReadAllBytes(Path.ChangeExtension(path,"gear"));
        using(var stream=new MemoryStream(ProtectedData.Unprotect(bytes,Encoding.UTF8.GetBytes("FrostLens.Equipment"),DataProtectionScope.CurrentUser)))
        using(var reader=new BinaryReader(stream))return reader.ReadString();
    }
    public static void Run(Model model,Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        var storage=new Profiles(path);
        var build=storage.Selected;
        Func<string[],Item> item=rows=>model.Read(rows,build);
        var boots=item(Examples.Items[2]);
        expect(build.Inspect("boots",boots),"seed complete boots");
        storage.SaveGear();
        expect(Version(path)=="FrostLens gear 1","full gear stays backwards compatible");
        storage=new Profiles(path);build=storage.Selected;
        var chest=item(new[]{"Stone Guard","Gladiator Armour","Armour: 363","Evasion Rating: 330","to Lightning Resistance"});
        var helm=item(new[]{"Storm Crown","Leatherbound Hood","Evasion Rating: 456","+113 to maximum Life","+22 to maximum Life"});
        var quiver=item(new[]{"Thunder Mark","Volant Quiver","Adds 10 to 16 Cold Damage to Attacks","33% increased Damage with Bow Skills","increased Critical Hit Chance for Attacks"});
        var bow=item(new[]{"Winter Branch","Greatbow","Physical Damage: 177-350","Attacks per Second: 1.27","to Accuracy Rating"});
        foreach(var worn in new[]{helm,chest,quiver,bow}){
            string slot=worn.Slot;
            expect(build.Inspect(slot,worn),"accept only readable "+slot+" facts");
            var saved=build.Saved(slot);
            expect(saved.Partial && !saved.CanIdentify && !worn.ReadyToCompare && build.ConfirmedPartner(slot)==null &&
                !build.SeenOnAlt(slot) && !build.Track(saved),"no identity, automatic caption or partner from partial "+slot);
        }
        expect(build.Saved("helmets").Get("Life")==null && build.Saved("helmets").Get("Evasion")=="456","do not add duplicate life");
        expect(build.Saved("body armours").Get("Lightning resist")==null && build.Saved("body armours").Get("Armour")=="363","unknown resistance omitted");
        expect(build.Saved("quivers").Get("Bow damage")=="33%" && build.Saved("quivers").Get("Attack crit increase")==null,"quiver has only clear rolls");
        expect(build.Saved("bows").Get("Physical damage/sec")=="335" && build.Saved("bows").Get("Accuracy")==null,"bow requires a displayed damage rate");
        storage.SaveGear();
        expect(Version(path)=="FrostLens gear 2","partial metadata is versioned");
        storage=new Profiles(path);build=storage.Selected;
        expect(!storage.GearError && build.SavedCount==5 && !build.Saved("boots").Partial &&
            build.Saved("helmets").Partial && !build.Saved("helmets").CanIdentify,"mixed encrypted file restores");
        expect(build.CompleteCount==1 && build.PartialCount==4 && build.SaveProgress=="1 of 10 saved   ·   4 partial",
            "a partial slot is never counted as fully saved");
        expect(build.Saved("helmets").RecheckReason(helm).Contains("Life") &&
            build.Saved("body armours").RecheckReason(chest).Contains("Lightning resist"),"name the specific roll that needs a recheck");
        var waiting=build.Snapshot();
        waiting.Inventory.Pending.Add("helmets");
        expect(waiting.PartialCount==3 && waiting.CompleteCount==1,"pending partial counts once as pending");
        expect(waiting.TrayProgress.StartsWith("Gear saved: 1 of 10   ·   3 partial   /   Hold Alt again: helmet, ") && waiting.TrayProgress.EndsWith(" +3"),
            "tray names the slot that needs Alt again first, then the slots never saved: "+waiting.TrayProgress);
        waiting.Inventory.Pending.UnionWith(new[]{"boots","quivers","bows"});
        expect(waiting.TrayProgress.Contains("Hold Alt again: boots, bow, helmet +"),"tray lists three slots, then a count: "+waiting.TrayProgress);
        string longStatus=new string('a',49)+char.ConvertFromUtf32(0x1F600)+new string('b',25);
        expect(Lens.TrayText("Ready")=="FrostLens • Ready" && Lens.TrayText(longStatus).Length<=63 &&
            !char.IsHighSurrogate(Lens.TrayText(longStatus).Reverse().Skip(1).First()),"tray text stays inside the WinForms limit");
        var clean=item(new[]{"Storm Crown","Leatherbound Hood","Evasion Rating: 456","+135 to maximum Life"});
        var spare=item(new[]{"Spare Crown","Leatherbound Hood","Evasion Rating: 476","+170 to maximum Life"});
        var unknown=Comparison.Match(clean,spare,false,false,build,Rectangle.Empty);
        expect(unknown!=null && unknown.Verdict.Title==VerdictBanner.Again && unknown.Verdict.Note.Contains("partial") && unknown.Checklist.Pick==null,
            "Shift explains why a partial Alt cannot identify the equipped side");
        var lost=item(new[]{"Storm Crown","Leatherbound Hood","Evasion Rating: 456","+15 to Stun Threshold"});
        expect(!build.Inspect("helmets",lost) && build.AtPosition("helmets").Partial,"lost duplicate life cannot become a full read");
        var comparison=Comparison.Match(clean,spare,true,false,build,Rectangle.Empty);
        expect(comparison!=null && comparison.Checklist.Pick==null,"no confident decision from partial history");
        expect(build.Inspect("helmets",clean) && !build.Saved("helmets").Partial && clean.ReadyToCompare,"complete read replaces partial directly");
        expect(!build.Inspect("helmets",helm) && build.NeedsCheck("helmets"),"partial cannot overwrite complete");
        expect(!build.Inspect("helmets",helm) && build.NeedsCheck("helmets"),"repeat cannot bypass richer prior");
        expect(build.Inspect("helmets",clean),"good read reconfirms");
        var unreadable=item(new[]{"Iron Ring","+20 to maximum Life","to maximum Life","+23 to Dexterity"});
        expect(build.Inspect("rings2",unreadable) && build.ForRing(2).Saved("rings").Get("Life")==null &&
            build.ForRing(2).Saved("rings").Get("Dexterity")=="23","omit a readable copy when another has lost its value");
        expect(!build.Inspect("rings",item(new[]{"Iron Ring","to maximum Life"})),"empty facts cannot save");
        expect(!build.Inspect("rings",item(new[]{"Iron Ring","+5 to maximum Life","+37 to maximum Life"})),"ambiguous-only cannot save");
        expect(!build.Inspect("bows",item(new[]{"Winter Branch","Greatbow","Attacks per Second: 1.27","to Accuracy Rating"})),"no bow without damage");
        expect(!build.Inspect("rings",helm) && !build.Inspect(null,helm),"reject wrong slot and backpack");
        var amulet=item(new[]{"Rune Chain","Amber Amulet of the Fox","+30 to maximum Life","to Fire Resistance"});
        expect(amulet.RecognizedBase && !amulet.ExactBase && build.Inspect("amulets",amulet) &&
            build.Saved("amulets").Partial && build.Saved("amulets").Get("Life")=="30" &&
            !build.SeenOnAlt("amulets"),"recognized amulet with extra title words retains safe values only");
        var generic=item(new[]{"Amulet","+30 to maximum Life","to Fire Resistance"});
        expect(!generic.RecognizedBase && Reference.ReadWorn(generic)==null,"no partial save from a generic class");
        build.ClearGear();storage.SaveGear();
        expect(Version(path)=="FrostLens gear 1" && new Profiles(path).Selected.SavedCount==0,"clear removes partial metadata");
        File.Delete(Path.ChangeExtension(path,"gear"));
        File.Delete(Path.ChangeExtension(path,"gear.lock"));
    }
}
