using System;
using System.IO;
using System.Text;

static class IdentityChecks {
    internal static Equipment Load(Model model,string name,int evasion,int set=1){
        string json=@"{'character':{'name':'NAME','league':'Test','realm':'poe2','equipment':[
            {'inventoryId':'BodyArmour','baseType':'Monastic Garb','properties':[{'name':'Evasion Rating','values':[['VALUE',1]]}]},
            {'inventoryId':'Ring','baseType':'Iron Ring','explicitMods':['+30 to maximum Life']},
            {'inventoryId':'Ring2','baseType':'Iron Ring','explicitMods':['+50 to maximum Life']},
            {'inventoryId':'Offhand','baseType':'Broadhead Quiver','explicitMods':['18% increased Projectile Speed']},
            {'inventoryId':'Offhand2','baseType':'Broadhead Quiver','explicitMods':['24% increased Projectile Speed']}
        ]}}".Replace("NAME",name).Replace("VALUE",evasion.ToString()).Replace('\'','"');
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))return Equipment.Read(stream,model,set);
    }

    public static void Run(Model model,Action<bool,string> expect){
        var presets=Build.Defaults();
        var early=presets[0];
        var hybrid=presets[2];
        var first=Load(model,"One",279);
        var second=Load(model,"Two",410);
        const string chest="body armours";
        first.Apply(early);
        expect(hybrid.SavedCount==0,"an import never fills another preset");
        first.Apply(hybrid);
        var before=hybrid.Snapshot();
        hybrid.Inventory.Pending.Add(chest);
        hybrid.Inventory.Pending.Add("rings2");
        hybrid.ClearTracked();
        expect(hybrid.Saved(chest)==null && hybrid.ForRing(2).Saved("rings")==null &&
            hybrid.Saved("rings").Get("Life")=="30","toggle preserves separate chest and ring invalidations");
        var replacement=model.Read(new[]{"Iron Ring","+75 to maximum Life"},hybrid);
        expect(hybrid.Inspect("rings2",replacement) && hybrid.ForRing(2).Saved("rings").Get("Life")=="75","reinspect the changed ring");
        hybrid.ClearTracked();
        expect(hybrid.ForRing(2).Saved("rings")==null && !hybrid.ForRing(2).SeenOnAlt("rings"),"dropping a replacement cannot revive the old ring");
        hybrid.Ring=2;hybrid.Forget("rings");hybrid.ClearTracked();
        expect(!hybrid.NeedsCheck("rings") && hybrid.Saved("rings")==null,"clearing removes the invalidated ring");
        first.Apply(hybrid);
        expect(hybrid.Saved(chest).Get("Evasion")=="279" && hybrid.ForRing(2).Saved("rings").Get("Life")=="50","confirmed import clears old invalidations");
        hybrid.StageConfirmed=true;
        hybrid.ConfirmedStats=Requirements.Parse(new[]{"Level 80, 100 Dex, 90 Int, 70 Str"});
        second.Preview(early);
        expect(hybrid.StageConfirmed && hybrid.ConfirmedStats!=null,"preview keeps current confirmations");
        expect(hybrid.Saved(chest)!=null && early.Saved(chest).Get("Evasion")=="279","an interrupted import leaves both profiles alone");
        second.Apply(early);
        expect(!hybrid.StageConfirmed && hybrid.ConfirmedStats==null,"another character resets stage and totals on sibling presets");
        expect(hybrid.SavedCount==0 && hybrid.NeedsCheck(chest) && hybrid.Saved(chest)==null &&
            early.Saved(chest).Get("Evasion")=="410","another character cannot silently use the previous chest");
        expect(hybrid.DifferentImport && hybrid.LoadoutLabel.Contains("One") && hybrid.LoadoutLabel.Contains("Set 1") &&
            hybrid.LastImportKey.Contains("Two") && !early.DifferentImport,"identify the conflicting import on the saved preset");
        hybrid.ClearTracked();
        expect(hybrid.Saved(chest)==null && hybrid.ForRing(1).Saved("rings")==null && hybrid.ForRing(2).Saved("rings")==null,
            "a toggle cannot revive gear from another character");
        second.Apply(hybrid);
        expect(!hybrid.DifferentImport && hybrid.Saved("quivers").Get("Projectile speed")=="18%" && early.Saved(chest)!=null,
            "same source can be imported independently without invalidating other matching presets");
        var alternate=Load(model,"Two",410,2);
        expect(alternate.Preview(early).Contains("weapon set 2") && hybrid.Saved(chest)!=null,"set preview has no side effects");
        alternate.Apply(early);
        expect(early.Source.Contains("Set 2") && early.Saved("quivers").Get("Projectile speed")=="24%" &&
            !hybrid.DifferentImport && hybrid.Saved("quivers").Get("Projectile speed")=="18%" && hybrid.SavedCount==4,
            "a weapon set switch on the same character keeps other presets (owner, 15 Dec 2026)");
        expect(early.Saved("rings").Get("Life")=="30" && early.ForRing(2).Saved("rings").Get("Life")=="50",
            "shared positions use the selected import");
        var direct=early.Snapshot();
        expect(direct.Inspect("rings",replacement),"a new direct ring reading needs no prior icon change");
        direct.ClearTracked();
        expect(direct.Saved("rings")==null && direct.ForRing(2).Saved("rings").Get("Life")=="50",
            "a new first ring invalidates only its old fallback");
        bool missing=false;
        try{Load(model,"",279);}catch(InvalidDataException){missing=true;}
        expect(missing && early.SavedCount==4,"missing source names cannot change saved gear");
        var fresh=Build.Defaults()[0];
        expect(fresh.Source==null && fresh.LastImportKey==null && fresh.SavedCount==0,"a new session starts with no character");
        expect(before.Saved(chest)!=null && before.SavedCount==4,"a detached snapshot stays isolated");
    }
}
