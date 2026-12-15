using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

static class GearStoreChecks {
    public static void Run(Model model,Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        string file=Path.ChangeExtension(path,"gear");
        var store=new Profiles(path);
        var b=store.Selected;
        foreach(var sample in Examples.Items.Take(9)){
            var item=model.Read(sample,b);
            expect(b.Inspect(item.Slot,item),"accept equipped "+item.Slot);
        }
        expect(b.Inspect("rings2",model.Read(new[]{"Iron Ring","+77 to maximum Life"},b)),"equip second ring");
        b.Ring=2;
        b.StageConfirmed=true;
        b.ConfirmedStats=Requirements.Parse(new[]{"Level 89"});
        b.PobPath="not-linked.xml";
        b.PobRevision="test";
        b.Inventory.FailedAlt.Add("quivers");
        store.SaveGear();
        expect(!store.GearError && !File.Exists(path) && File.Exists(file),"automatic save before first profile edit");
        var encrypted=File.ReadAllBytes(file);
        expect(!Encoding.UTF8.GetString(encrypted).Contains("North Stride"),"no plain item names");
        store=new Profiles(path);
        var restored=store.Selected;
        expect(restored.SavedCount==10 && !restored.SeenOnAlt("boots"),"all slots restored without assuming a comparison side");
        expect(restored.Ring==2 && restored.Saved("rings").Get("Life")=="77" &&
            restored.ForRing(1).Saved("rings").Get("Life")=="49","two ring positions retained");
        foreach(var sample in Examples.Items.Take(9)){
            var slot=model.Read(sample,b).Slot;
            expect(restored.Saved(slot).Same(b.Saved(slot)),"restore stats for "+slot);
        }
        expect(!restored.StageConfirmed && restored.ConfirmedStats==null && restored.PobPath==null &&
            restored.PobRevision==null && restored.Inventory.FailedAlt.Count==0,"session-only state excluded");
        expect(store.All.Skip(1).All(p=>p.SavedCount==0),"preset isolation");
        store.SaveGear();
        expect(encrypted.SequenceEqual(File.ReadAllBytes(file)),"unchanged check skips encryption and rewrite");
        var old=model.Read(Examples.Items[2],restored);
        var spare=model.Read(new[]{"Boot Rush","Bound Boots","15% increased Movement Speed","+57 to maximum Life"},restored);
        spare.Needs=Requirements.Parse(new[]{"Level 64, 120 Dex"});
        var sameCaption=restored.Snapshot();
        expect(Comparison.Match(old,spare,true,false,sameCaption,Rectangle.Empty).TrackEquipped(sameCaption) &&
            sameCaption.SeenOnAlt("boots"),"same real Shift caption revalidates restored Alt without visible icon");
        var noCaption=Comparison.Match(old,spare,false,false,restored,Rectangle.Empty);
        expect(noCaption.Verdict.Detail.Contains("Press I") && noCaption.Verdict.Kind==GearVerdict.CheckFirst,
            "a restored inspection offers an inventory check before another Alt");
        var manual=Comparison.Match(spare,old,false,false,restored,Rectangle.Empty,true,false,true);
        expect(!manual.TrackEquipped(restored),"manually choosing a side cannot replace stored gear");
        var marked=Comparison.Match(old,spare,false,true,restored,Rectangle.Empty);
        expect(marked.TrackEquipped(restored),"right equipped caption confirms replacement");
        store.SaveGear();
        store=new Profiles(path);
        restored=store.Selected;
        expect(restored.Saved("boots").Get("Move speed")=="15%" &&
            restored.Saved("boots").Needs.Summary==spare.Needs.Summary,"replacement and requirements restored");
        restored.Inventory.Pending.Add("bows");
        restored.Forget("rings");
        store.SaveGear();
        store=new Profiles(path);
        expect(store.Selected.NeedsCheck("bows") && store.Selected.Saved("bows")==null &&
            store.Selected.Saved("rings")==null && store.Selected.ForRing(1).Saved("rings")!=null,"pending and clear survive");
        var concurrent=new Profiles(path);
        store.Selected.ClearGear();
        store.SaveGear();
        concurrent.Selected.Forget("boots");
        concurrent.SaveGear();
        expect(concurrent.GearError && new Profiles(path).Selected.SavedCount==0,"stale process cannot undo clear");
        var other=store.All[2];
        IdentityChecks.Load(model,"Alpha",279).Apply(other);
        store.Selected=other;
        store.Save();
        store=new Profiles(path);
        expect(store.Selected.Hybrid && store.Selected.Source.Contains("Alpha") && store.Selected.SavedCount==4,
            "preset and import survive together");
        var chest=model.Read(Examples.Items[4],store.Selected);
        expect(store.Selected.Inspect("body armours",chest),"recheck imported item");
        store.SaveGear();
        store=new Profiles(path);
        store.Selected.ClearTracked();
        store.SaveGear();
        store=new Profiles(path);
        expect(store.Selected.Saved("body armours")==null && store.Selected.NeedsCheck("body armours"),
            "discarding tracking cannot revive a stale imported chest");
        IdentityChecks.Load(model,"Beta",312).Apply(store.All[0]);
        store.SaveGear();
        store=new Profiles(path);
        expect(store.Selected.DifferentImport && store.Selected.SavedCount==0 && store.All[0].SavedCount==4,
            "switching character keeps other presets quarantined");
        using(File.Open(file+".lock",FileMode.Open,FileAccess.Write,FileShare.None)){
            store.All[0].Forget("quivers");
            store.SaveGear();
            expect(store.GearError && new Profiles(path).All[0].SavedCount==4,"write failure preserves last complete snapshot");
        }
        store.SaveGear();
        expect(!store.GearError && new Profiles(path).All[0].SavedCount==3,"retry after lock release");
        store.Selected.ClearGear();
        store.SaveGear();
        var empty=new Profiles(path);
        expect(empty.Selected.Source==null && empty.Selected.LastImportKey==null && empty.All[0].SavedCount==3,
            "forget import identity only on cleared preset");
        File.WriteAllText(file,"corrupted");
        store=new Profiles(path);
        expect(store.GearError && store.Selected.Hybrid && store.All.All(p=>p.SavedCount==0),"corrupt gear isolated from settings");
        store.Selected.Remember(Reference.Read(old));
        store.Save();
        expect(store.GearError && File.ReadAllText(file)=="corrupted","bad original preserved");
        File.Delete(file);
        File.Delete(file+".lock");
        File.Delete(path);
    }
}
