using System;
using System.IO;
using System.Linq;

// The remembered PoB link: path only, read back at start, a newer save of the
// same file adopted, a too-new tree refused, and nothing written into
// profiles.tsv that an older FrostLens would reject.
static class PobLinkChecks {
    const string Xml="<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<PathOfBuilding2>\n"+
        "<Build ascendClassName=\"Deadeye\" className=\"Ranger\" level=\"70\" targetVersion=\"0_1\" viewMode=\"IMPORT\"></Build>\n"+
        "<Tree activeSpec=\"1\"><Spec treeVersion=\"{0}\" classId=\"2\"/></Tree>\n</PathOfBuilding2>\n";
    public static void Run(Action<bool,string> expect){
        string dir=Path.Combine(Path.GetTempPath(),"frostlens-link-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{Checks(dir,expect);}
        finally{Directory.Delete(dir,true);}
    }
    static void Checks(string dir,Action<bool,string> expect){
        var now=new DateTime(2026,12,15,20,0,0,DateTimeKind.Utc);
        expect(PobLink.Age(TimeSpan.FromSeconds(20))=="just now" && PobLink.Age(TimeSpan.FromMinutes(12))=="12 min ago" &&
            PobLink.Age(TimeSpan.FromHours(5.5))=="5 h ago" && PobLink.Age(TimeSpan.FromDays(1.2))=="1 day ago" &&
            PobLink.Age(TimeSpan.FromDays(9))=="9 days ago","save age reads in minutes, hours or days");
        expect(PobLink.Newer("1_1","1_0") && PobLink.Newer("2_0","1_9") && !PobLink.Newer("1_0","1_0") &&
            !PobLink.Newer("0_5","1_0") && !PobLink.Newer(null,"1_0") && !PobLink.Newer("1_1",""),
            "a tree is refused only when it is later than the engine's newest");
        string lua=Path.Combine(dir,"GameVersions.lua");
        File.WriteAllText(lua,"treeVersionList = { \"0_1\", \"0_2\", \"0_5\", \"1_0\" }\nlatestTreeVersion = treeVersionList[#treeVersionList]\n");
        expect(PobLink.LatestTree(lua)=="1_0","newest tree comes from the engine's GameVersions.lua");

        string builds=Path.Combine(dir,"Builds");
        Directory.CreateDirectory(builds);
        string xml=Path.Combine(builds,"LabelDE.xml");
        File.WriteAllText(xml,string.Format(Xml,"1_0"));
        File.SetLastWriteTimeUtc(xml,now.AddHours(-3));
        var b=new Build("Ice Shot Early"){PobPath=xml};
        string line=Lens.CheckLink(b,"1_0",now);
        expect(line=="PoB: LabelDE · Deadeye 70 · saved 3 h ago","tray line names the save, class, level and age: "+line);
        expect(b.PobRevision==PobSwap.Fingerprint(xml),"a readable save gets its revision");
        string first=b.PobRevision;
        File.WriteAllText(xml,string.Format(Xml,"1_0").Replace("level=\"70\"","level=\"71\""));
        File.SetLastWriteTimeUtc(xml,now.AddMinutes(-2));
        line=Lens.CheckLink(b,"1_0",now);
        expect(b.PobRevision!=null && b.PobRevision!=first && line=="PoB: LabelDE · Deadeye 71 · saved 2 min ago",
            "a newer save of the same file is adopted without linking again");
        File.WriteAllText(xml,string.Format(Xml,"1_1"));
        line=Lens.CheckLink(b,"1_0",now);
        expect(b.PobRevision==null && b.PobPath==xml && line.Contains("newer passive tree"),
            "a tree newer than the engine is refused, the link is kept for the next save");
        File.WriteAllText(xml,"<!DOCTYPE x [<!ENTITY a \"b\">]><PathOfBuilding2/>");
        line=Lens.CheckLink(b,"1_0",now);
        expect(b.PobRevision==null && line.Contains("could not be read"),"an unreadable save is refused");
        var gone=new Build("Ice Shot Early"){PobPath=Path.Combine(builds,"missing.xml"),PobRevision="old"};
        expect(Lens.CheckLink(gone,"1_0",now).Contains("not found") && gone.PobRevision==null,"a missing save is refused");
        expect(PobLink.PobExe(xml)==null,"no Refresh item without PoB's own exe beside its Builds folder");
        File.WriteAllText(Path.Combine(dir,"Path of Building-PoE2.exe"),"");
        expect(PobLink.PobExe(xml)==Path.Combine(dir,"Path of Building-PoE2.exe"),"Refresh finds a portable PoB beside its Builds folder");
        File.SetLastWriteTimeUtc(xml,now.AddDays(-1));
        string newer=Path.Combine(builds,"Other.xml");
        File.WriteAllText(newer,string.Format(Xml,"1_0"));
        File.SetLastWriteTimeUtc(newer,now);
        expect(PobLink.NewestSave(new[]{null,builds,Path.Combine(dir,"nope")})==newer,"the link dialog starts at the newest save");
        // The PC layout: outputs\FrostLens-x\bin\FrostLens.exe (with the
        // pinned engine, no exe of PoB's own) beside outputs\PathOfBuilding-PoE2-desktop.
        string outputs=Path.Combine(dir,"outputs"),bin=Path.Combine(outputs,"FrostLens-x","bin");
        Directory.CreateDirectory(Path.Combine(bin,"PathOfBuilding-PoE2-0.26.0","Builds"));
        File.WriteAllText(Path.Combine(bin,"PathOfBuilding-PoE2-0.26.0","Builds","engine.xml"),"");
        string portable=Path.Combine(outputs,"PathOfBuilding-PoE2-desktop"),portableBuilds=Path.Combine(portable,"Builds");
        Directory.CreateDirectory(portableBuilds);
        File.WriteAllText(Path.Combine(portable,"Path of Building-PoE2.exe"),"");
        string label=Path.Combine(portableBuilds,"LabelDE.xml"),older=Path.Combine(portableBuilds,"Old.xml");
        File.WriteAllText(label,string.Format(Xml,"1_0"));File.WriteAllText(older,string.Format(Xml,"1_0"));
        File.SetLastWriteTimeUtc(older,now.AddDays(-2));File.SetLastWriteTimeUtc(label,now.AddHours(-1));
        string documents=Path.Combine(dir,"Documents");
        var folders=PobLink.BuildFolders(null,documents,bin+Path.DirectorySeparatorChar);
        expect(folders.Contains(portableBuilds) && !folders.Any(f=>f.Contains("0.26.0")),
            "the link dialog finds a portable PoB 2 two folders above FrostLens, not the engine copy: "+string.Join(" | ",folders));
        expect(PobLink.NewestSave(folders)==label,"with no link, the dialog preselects the portable PoB's newest save");
        File.Delete(label);File.Delete(older);
        expect(PobLink.NewestSave(folders)==null && PobLink.StartFolder(folders,documents)==portableBuilds,
            "an empty portable Builds folder is still where the dialog starts");
        expect(PobLink.StartFolder(PobLink.BuildFolders(null,documents,Path.Combine(dir,"a","b","elsewhere")),documents)==documents,
            "with no PoB folder at all the dialog starts in Documents, never the start-up folder");
        expect(PobLink.BuildFolders(xml,documents,null)[0]==builds,"the current link's folder comes first");
        var watch=new PobLink.Watch();
        expect(watch.Changed(xml) && !watch.Changed(xml),"the first look reads the save, the same file time does not");
        File.SetLastWriteTimeUtc(xml,now.AddMinutes(5));
        expect(watch.Changed(xml) && !watch.Changed(xml),"a newer save is seen once");
        watch.Forget();
        expect(watch.Changed(xml),"after a failed read the save is read again");
        expect(watch.Changed(newer),"a different linked file is read");

        // Round trip through the settings: path only, in its own file.
        string tsv=Path.Combine(dir,"profiles.tsv");
        var store=new Profiles(tsv);
        store.Selected.PobPath=xml;
        store.Save();store.SaveLinks();
        string links=PobLink.FileFor(tsv);
        expect(File.Exists(links) && File.ReadAllLines(links).SequenceEqual(new[]{store.Selected.Name+"\t"+xml}),
            "the link file holds the preset name and path only");
        expect(File.ReadAllLines(tsv).All(l=>l.IndexOf(".xml",StringComparison.OrdinalIgnoreCase)<0),"profiles.tsv stays in the format older builds read");
        var again=new Profiles(tsv);
        expect(again.Selected.PobPath==xml && again.Selected.PobRevision==null,"the link survives a restart; the revision is checked again");
        again.Selected.SetImport("Set 1\tAster\tDawn\tpc");
        again.SaveLinks();
        expect(new Profiles(tsv).Selected.PobPath==xml,"an import keeps the link after a restart");
        again.Selected.SetImport("Set 1\tBryn\tDawn\tpc");
        again.SaveLinks();
        expect(!File.Exists(links) && new Profiles(tsv).Selected.PobPath==null,"a different character's import drops the link after a restart too");
        File.WriteAllLines(links,new[]{"bad line","Ice Shot Early\trelative.xml","Ice Shot Early\t"+xml+"\textra"});
        expect(new Profiles(tsv).All.All(x=>x.PobPath==null),"bad link lines are skipped");
    }
}
