using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Save safety (plan after PR 78): the save-file rule at every door, the
// backstop naming the slot, presets matched by name, the way out of an
// unreadable file, and the read-only gear-load mode. Synthetic gear only.
static class GearLoadChecks {
    // Check.exe gear-load <copy>: reads a COPY of profiles.gear and prints
    // what each preset holds. Never writes. Exit 0 readable, 1 not.
    public static int Load(string file){
        Console.OutputEncoding=new UTF8Encoding(false);
        if(!File.Exists(file)){Console.WriteLine("saved gear unreadable: no file at "+file);return 1;}
        try{
            var presets=Profiles.ReadCopy(file);
            foreach(var line in Lines(presets))Console.WriteLine(line);
            Console.WriteLine("saved gear readable: "+presets.Count+" presets, "+presets.Sum(b=>b.StoredCount)+" stored");
            return 0;
        }catch(Exception ex){
            Console.WriteLine("saved gear unreadable: "+ex.GetType().Name);
            return 1;
        }
    }
    public static string[] Lines(System.Collections.Generic.IEnumerable<Build> presets){
        return presets.Select(b=>"preset "+b.Name+": "+b.StoredCount+" stored, "+b.Inventory.Pending.Count+" pending, "+b.PartialCount+" partial").ToArray();
    }
    static string Hash(string file){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file)));
    }
    static Item Boots(Model model,Build b){return model.Read(Examples.Items[2],b);}
    static Reference Nameless(string slot,string basis,string name,string stat){
        return Reference.Read(new Item{Slot=slot,Base=basis,Name=name,Stats={new Stat{Text=stat}}});
    }

    public static void Run(Model model,Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        string file=Path.ChangeExtension(path,"gear");
        try{
            Doors(model,expect,path,file);
            Backstop(model,expect,path,file);
            Names(model,expect,path,file);
            SetAside(model,expect,path,file);
            GearLoad(model,expect,path,file);
        }finally{
            Build.OldNames.Clear();
            foreach(var f in Directory.GetFiles("bin",Path.GetFileName(file)+"*"))File.Delete(f);
            if(File.Exists(path))File.Delete(path);
        }
    }

    // A: every door turns away a reading the file could not hold, and
    // memory and the file stay as they were.
    static void Doors(Model model,Action<bool,string> expect,string path,string file){
        var store=new Profiles(path);
        var b=store.Selected;
        expect(b.Inspect("boots",Boots(model,b)),"doors: boots saved");
        var boots=b.StoredAt("boots");
        foreach(var name in new[]{"",null}){
            var item=Boots(model,b);
            item.Name=name;
            expect(!b.Inspect("boots",item) && b.StoredAt("boots")==boots,"Alt with "+(name==null?"no":"an empty")+" name is turned away");
            var caption=Nameless("boots","Bound Boots",name,"15% increased Movement Speed");
            expect(caption!=null && !b.Track(caption) && b.StoredAt("boots")==boots,"Shift caption with "+(name==null?"no":"an empty")+" name is turned away");
            var ring=Nameless("rings","Iron Ring",name,"+30 to maximum Life");
            expect(ring!=null && !b.Remember(ring) && b.StoredAt("rings")==null,"picker with "+(name==null?"no":"an empty")+" name is turned away");
        }
        var baseless=Boots(model,b);
        baseless.Base="";
        expect(!b.Inspect("boots",baseless) && b.StoredAt("boots")==boots,"Alt with an empty base is turned away");
        var good=Nameless("rings","Iron Ring","Grim Loop","+30 to maximum Life");
        b.ReplaceGear(new Reference[0],good,Nameless("rings","Iron Ring","","+40 to maximum Life"),new[]{"boots"});
        expect(b.StoredAt("rings").Name=="Grim Loop" && b.StoredAt("rings2")==null && b.Ring==1,"import keeps a good ring and turns a nameless one away");
        store.SaveGear();
        expect(!store.GearError && store.GearProblem==null,"no refused save after turned-away readings");
        b.Inspect("boots",Boots(model,b));
        b.ReplaceGear(new[]{Nameless("boots","Bound Boots","","15% increased Movement Speed")},null,null);
        expect(b.StoredAt("boots")!=null && b.StoredAt("boots").Name=="North Stride" && b.NeedsCheck("boots"),
            "an import piece the file could not hold keeps the saved item as Hold Alt again");
        store.SaveGear();
        expect(!store.GearError && new Profiles(path).Selected.StoredAt("boots").Name=="North Stride","the kept boots survive a restart");
    }

    // A: the read-back still catches what slips past, and says which slot.
    static void Backstop(Model model,Action<bool,string> expect,string path,string file){
        var store=new Profiles(path);
        var mid=store.All[1];
        expect(mid.Inspect("boots",Boots(model,mid)),"backstop: boots saved");
        store.SaveGear();
        var good=File.ReadAllBytes(file);
        mid.TestStore("rings",Nameless("rings","Iron Ring","","+30 to maximum Life"));
        store.SaveGear();
        expect(store.GearError && store.GearProblem=="Ring 1 on "+mid.Name+" could not be stored, so nothing was written. Hold Alt on it again.",
            "a refused save names the slot and preset: "+store.GearProblem);
        expect(File.ReadAllBytes(file).SequenceEqual(good),"a refused save keeps the old file");
        mid.Forget("rings");
        store.SaveGear();
        expect(!store.GearError && store.GearProblem==null,"saving works again once the slot is cleared");
        using(File.Open(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            mid.Forget("boots");
            store.SaveGear();
            expect(store.GearError && store.GearProblem==null && !store.GearBlocked,"a Windows failure keeps its own wording and is not blocked");
            expect(store.SetAside()==null && File.Exists(file),"set-aside is not offered after a write failure");
        }
        store.SaveGear();
        expect(!store.GearError,"retry after the lock is released");
    }

    // B: presets load by name, in any order, and through the old-name list.
    static void Names(Model model,Action<bool,string> expect,string path,string file){
        var store=new Profiles(path);
        var early=store.All[0];var mid=store.All[1];var hybrid=store.All[2];
        expect(mid.Inspect("boots",Boots(model,mid)),"names: Midgame boots");
        // Write the presets in another order: the reader matches names.
        store.All[1]=hybrid;store.All[2]=mid;
        store.SaveGear();
        store.All[1]=mid;store.All[2]=hybrid;
        expect(!store.GearError,"a reordered file passes the read-back");
        var back=new Profiles(path);
        expect(!back.GearError && back.All[1].StoredCount==1 && back.All[2].StoredCount==0,"a reordered file loads each preset by name");
        string real=mid.Name;
        mid.Name="Ice Shot · Mid (old)";
        Build.OldNames["Ice Shot · Mid (old)"]=real;
        mid.Inspect("gloves",model.Read(Examples.Items[6],mid));
        store.SaveGear();
        mid.Name=real;
        expect(!store.GearError,"a file under an old preset name passes the read-back");
        back=new Profiles(path);
        expect(!back.GearError && back.All[1].Name==real && back.All[1].StoredCount==2,"an old preset name loads through the list");
        Build.OldNames.Clear();
        var bytes=File.ReadAllBytes(file);
        back=new Profiles(path);
        expect(back.GearError && back.GearBlocked && back.All.All(p=>p.StoredCount==0),"an unknown preset name still blocks the file");
        back.All[0].Inspect("boots",Boots(model,back.All[0]));
        back.SaveGear();
        expect(File.ReadAllBytes(file).SequenceEqual(bytes),"a blocked file's bytes are kept");
    }

    // C: the way out renames, never deletes or overwrites, then saves.
    static void SetAside(Model model,Action<bool,string> expect,string path,string file){
        File.WriteAllText(file,"corrupted");
        var store=new Profiles(path);
        expect(store.GearBlocked,"a corrupt file blocks saving");
        expect(store.Selected.Inspect("boots",Boots(model,store.Selected)),"set-aside: boots in memory");
        string moved=store.SetAside();
        expect(moved!=null && File.ReadAllText(moved)=="corrupted" && Path.GetFileName(moved).StartsWith(Path.GetFileName(file)+".unreadable-"),
            "set-aside keeps the old bytes under the new name");
        expect(!store.GearBlocked && !store.GearError && File.Exists(file),"set-aside saves from memory");
        var back=new Profiles(path);
        expect(!back.GearError && back.Selected.StoredAt("boots")!=null,"saving works after set-aside");
        expect(store.SetAside()==null,"set-aside is offered only while blocked");
        File.WriteAllText(file,"corrupted again");
        store=new Profiles(path);
        string second=store.SetAside();
        expect(second!=null && second!=moved && File.ReadAllText(moved)=="corrupted" && File.ReadAllText(second)=="corrupted again",
            "a second set-aside never overwrites the first");
        File.WriteAllText(file,"corrupted");
        store=new Profiles(path);
        using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            expect(store.SetAside()==null && store.GearBlocked,"a failed rename stays blocked");
        }
        File.Delete(file);
    }

    // B: gear-load reads a copy and never changes it.
    static void GearLoad(Model model,Action<bool,string> expect,string path,string file){
        var store=new Profiles(path);
        var b=store.Selected;
        expect(b.Inspect("boots",Boots(model,b)) && b.Inspect("gloves",model.Read(Examples.Items[6],b)),"gear-load: two slots");
        store.SaveGear();
        string copy=file+".copy";
        File.Copy(file,copy);
        string hash=Hash(copy);
        var presets=Profiles.ReadCopy(copy);
        var lines=Lines(presets);
        expect(lines.Length==4 && lines[0]=="preset "+b.Name+": 2 stored, 0 pending, 0 partial" &&
            lines.Skip(1).All(l=>l.EndsWith(": 0 stored, 0 pending, 0 partial")),"gear-load counts per preset: "+string.Join(" | ",lines));
        expect(Hash(copy)==hash && Hash(file)==Hash(copy),"gear-load never changes the file");
        File.WriteAllText(copy,"corrupted");
        bool failed=false;
        try{Profiles.ReadCopy(copy);}catch(Exception){failed=true;}
        expect(failed && File.ReadAllText(copy)=="corrupted","gear-load reports an unreadable copy and leaves it");
    }
}
