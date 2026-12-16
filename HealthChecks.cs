using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Tray health line and amber icon (owner, 16 Dec 2026, "Go, as mocked"): the
// pure rules for every state the mock showed, the last-session row from the
// press log's tail, pop-ups once per problem, the real tray menu's rows and
// icon, and what the start read and a menu refresh cost.
static class HealthChecks {
    public static void Run(Action<bool,string> expect){
        Rules(expect);
        AltAsk(expect);
        string root=Path.Combine(Path.GetTempPath(),"FrostLensHealthCheck-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(root);
            LastSession(root,expect);
            Tray(expect);
        }finally{
            try{if(Directory.Exists(root))Directory.Delete(root,true);}catch(Exception){}
        }
    }
    static Health.Facts Fine(){
        return new Health.Facts{Linked=true,LinkUsable=true,PobLine="PoB: LabelDE · Deadeye 71 · saved 1 min ago"};
    }
    static void Rules(Action<bool,string> expect){
        var h=Health.Of(Fine());
        expect(!h.NeedsYou && h.Headline=="FrostLens   /   Ready" && h.Hover==null && !h.GearAmber && !h.PobAmber && h.Checks==null && h.Helper==null,
            "everything works: Ready, nothing amber");

        var f=Fine();f.AltAsk="Hold Alt again: boots, quiver";
        h=Health.Of(f);
        expect(h.Headline=="FrostLens   /   1 thing needs you" && h.GearAmber && !h.PobAmber && h.Hover=="Needs you: Hold Alt again: boots, quiver",
            "a slot waiting for Alt turns the gear line amber and names it on hover: "+h.Headline+" / "+h.Hover);
        expect(Lens.TrayText(h.Hover)=="FrostLens • Needs you: Hold Alt again: boots, quiver","hover text as mocked");

        f=Fine();f.LinkUsable=false;f.PobLine="PoB: LabelDE.xml not found   /   Link it again";
        h=Health.Of(f);
        expect(h.PobAmber && h.Problems.Count==1 && h.Hover=="Needs you: LabelDE.xml not found","a missing character file turns the PoB line amber: "+h.Hover);

        f=Fine();f.HelperFailed=true;
        h=Health.Of(f);
        expect(h.Helper==Health.HelperRow && !h.PobAmber && h.Hover=="Needs you: Character helper did not start","a helper that did not start gets its own row");
        f.LinkUsable=false;
        expect(Health.Of(f).Helper==null && Health.Of(f).Problems.Count==1,"an unusable link is the one problem, not the helper too");

        f=Fine();f.GearError=true;f.AltAsk="Hold Alt again: boots";
        h=Health.Of(f);
        expect(h.GearAmber && h.Problems.Count==1 && h.Hover=="Needs you: Gear file unavailable","an unreadable gear file is one problem on the gear line");

        f=Fine();f.ShiftOn=false;f.IOn=false;
        h=Health.Of(f);
        expect(h.Checks=="Off: Shift, I   /   tick them below" && h.Hover=="Needs you: Off: Shift, I","a check turned off is amber: "+h.Checks);
        f=Fine();f.IOn=false;f.TrackOn=false;
        expect(Health.Of(f).Checks=="Off: tracking   /   tick it below","with tracking off the greyed I tick is not named");
        f=Fine();f.Paused=true;f.AltOn=false;
        expect(Health.Of(f).Checks=="Paused   /   untick Pause all item checks below" && Health.Of(f).Problems.Count==1,"pause is one problem");

        f=Fine();f.Linked=false;f.LinkUsable=false;f.PobLine=Lens.PobLine(null);
        h=Health.Of(f);
        expect(h.PobAmber && h.Hover=="Needs you: PoB not linked" && Lens.PobLine(null)=="PoB: not linked   /   link your character below","no character linked is amber");

        f=new Health.Facts{Custom=true,AltAsk="Hold Alt on: bow",Linked=false};
        expect(!Health.Of(f).NeedsYou,"a custom build has no gear or character lines, so never amber for them");
        f.ShiftOn=false;
        expect(Health.Of(f).Problems.Count==1,"a check turned off still counts on a custom build");

        f=Fine();f.AltOn=false;f.AltAsk="Hold Alt again: boots";f.HelperFailed=true;
        h=Health.Of(f);
        expect(h.Headline=="FrostLens   /   3 things need you" && h.Problems[0]=="Off: Alt" && h.Problems[2]=="Character helper did not start",
            "count and order follow the menu: "+string.Join(" | ",h.Problems));
        expect(Lens.TrayText("Needs you: "+new string('x',80)).Length<=63,"a long hover stays inside the WinForms limit");

        var tip=Health.LinkBalloon("PoB: LabelDE.xml not found   /   Link it again",Path.Combine("PoB","Builds","LabelDE.xml"));
        expect(tip!=null && tip[0]=="Character file not found" && tip[1].StartsWith("Shift uses your priorities until LabelDE.xml is linked again."),"pop-up for a missing file as mocked");
        expect(Health.LinkBalloon("PoB: LabelDE.xml could not be read   /   Save it again in PoB","LabelDE.xml")[0]=="Character file could not be read" &&
            Health.LinkBalloon("PoB: LabelDE has a newer passive tree than FrostLens reads","LabelDE.xml")[0]=="Character file is newer than FrostLens" &&
            Health.LinkBalloon("PoB: LabelDE · Deadeye 71 · saved 3 days ago","LabelDE.xml")==null && Health.LinkBalloon(Lens.PobLine(null),null)==null,
            "pop-ups only for a file that broke by itself, never for age or no link");
    }
    static void AltAsk(Action<bool,string> expect){
        var b=Build.Defaults().First(x=>!x.Custom);
        expect(b.AltAsk=="Hold Alt on: amulet, belt, body armour +7" || b.AltAsk.StartsWith("Hold Alt on: ") && b.AltAsk.EndsWith(" +7"),
            "a preset with nothing saved names the slots to Alt: "+b.AltAsk);
        b.Inventory.Pending.Add("boots");
        expect(b.AltAsk.StartsWith("Hold Alt again: boots, ") && b.TrayProgress.EndsWith("   /   "+b.AltAsk),"slots waiting for Alt again come first: "+b.TrayProgress);
    }
    static void LastSession(string root,Action<bool,string> expect){
        Func<string,string> at=t=>"2026-12-16 13:40:01.511 "+t;
        var s=Health.LastSession(new[]{at("start build 8bc0f32, I on"),at("Alt read 140 ms status x"),at("exit, 42 presses, 39 read, 3 missed")});
        expect(s!=null && s.Clean && s.Presses==42 && s.Missed==3,"a clean run gives its counts");
        expect(Health.SessionRow(s,3)=="Last session: 42 presses, 3 missed kept" && Health.SessionRow(s,0)=="Last session: 42 presses, 3 missed","row says kept only while misses are kept");
        s=Health.LastSession(new[]{at("start build f9fc721, I on"),at("exit")});
        expect(Health.SessionRow(s,0)=="Last session: closed cleanly","an older build's exit line has no counts");
        s=Health.LastSession(new[]{at("start build a"),at("exit, 1 presses, 1 read, 0 missed"),at("start build b"),at("Alt read 140 ms")});
        expect(Health.SessionRow(s,0)=="Last session: did not close cleanly","a run with no exit line did not close cleanly");
        expect(Health.SessionRow(Health.LastSession(new[]{at("exit, 1 presses, 1 read, 0 missed")}),0)=="Last session: 1 press, 0 missed","one press");
        expect(Health.LastSession(new string[0])==null && Health.LastSession(Path.Combine(root,"none.log"))==null,"no log, no row");

        // A full 1 MB log: only its last 64 KB is read, and the cut first line is skipped.
        string file=Path.Combine(root,"presses.log");
        var text=new StringBuilder();
        text.Append(at("start build 8bc0f32, I on")+"\r\n");
        while(text.Length<PressLog.Roll)text.Append(at("Shift read 212 ms status Keep yours, verdict keep, cards 2, slot body armours")+"\r\n");
        text.Append(at("exit, 4000 presses, 3990 read, 7 missed")+"\r\n");
        File.WriteAllText(file,text.ToString(),new UTF8Encoding(false));
        s=Health.LastSession(file);
        expect(s!=null && s.Clean && s.Presses==4000 && s.Missed==7,"the exit line is found at the end of a 1 MB log");
        File.AppendAllText(file,at("start build next, I on")+"\r\n"+at("Alt read 99 ms")+"\r\n");
        expect(!Health.LastSession(file).Clean,"a start with no exit after it is an unclean close");
        Health.LastSession(file);
        var watch=Stopwatch.StartNew();
        const int runs=20;
        for(int i=0;i<runs;i++)Health.LastSession(file);
        double ms=watch.Elapsed.TotalMilliseconds/runs;
        Console.WriteLine("Tray health: start read of a 1 MB press log "+ms.ToString("0.00")+" ms (64 KB tail, once per start)");
        expect(ms<50,"the start read stays small");
        watch.Restart();
        var fine=Fine();
        for(int i=0;i<10000;i++)Health.Of(fine);
        Console.WriteLine("Tray health: rules "+(watch.Elapsed.TotalMilliseconds*1000/10000).ToString("0.00")+" us per refresh");
    }
    static void Tray(Action<bool,string> expect){
        string profile=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        try{
            using(var lens=new Lens(false,true,profile)){
                var b=lens.TestBuild;
                lens.TestRefreshHealth();
                // A new profile: nothing saved and no PoB link.
                expect(lens.TestHealth.Problems.Count==2 && lens.TestHealth.GearAmber && lens.TestHealth.PobAmber,"a fresh preset needs Alt and a link: "+lens.TestHealth.Headline);

                var menu=lens.TestMenu();
                var rows=lens.TestRows;
                var head=rows[0];var status=rows[1];var checks=rows[2];var gear=rows[3];var pob=rows[4];var helper=rows[5];
                expect(menu.Items[0]==head && head.Text=="FrostLens   /   2 things need you" && head.Image!=null && lens.TestAmberIcon,
                    "the first menu line is the verdict, with its dot, and the icon is amber");
                expect(gear.Enabled && gear.ForeColor==Lens.AmberText && gear.Image!=null && pob.Enabled && pob.ForeColor==Lens.AmberText,
                    "the problem lines turn amber (enabled, so the colour shows)");
                expect(!checks.Available && status.Available && !helper.Available,"no amber rows for things that are fine");
                expect(lens.TestTrayText.StartsWith("FrostLens • Needs you: Hold Alt on: "),"hover names the first problem: "+lens.TestTrayText);
                using(var px=lens.TestIcon.ToBitmap()){
                    var c=px.GetPixel(6,6);
                    expect(c.R>200 && c.G>130 && c.B<90,"the whole icon is amber: "+c);
                }

                // A check turned off replaces the status line with its amber row.
                lens.TestPause(true);lens.TestRefreshHealth();
                expect(checks.Available && !status.Available && checks.Text.StartsWith("Paused") && checks.ForeColor==Lens.AmberText &&
                    head.Text=="FrostLens   /   3 things need you","pause gets an amber row");
                lens.TestPause(false);lens.TestRefreshHealth();

                // A custom build with every check on: Ready, snowflake icon back, no pop-up.
                var preset=b;
                var amberStart=lens.TestIcon;
                lens.TestSelect(new Build("Caster"){Custom=true,Want="spell damage"});
                expect(!lens.TestAmberIcon && head.Text=="FrostLens   /   Ready" && head.ForeColor!=Lens.AmberText && lens.TestIcon!=amberStart &&
                    lens.TestTrayText=="FrostLens • "+status.Text,"all fine: Ready, the snowflake icon and the status on hover");
                var icon=lens.TestIcon;
                lens.TestRefreshHealth();
                expect(lens.TestIcon==icon,"the icon is not replaced while the level stays the same");
                expect(lens.TestBalloons.Count==0,"no pop-up for a missing link or slots");

                // Back to the preset, linked.
                lens.TestSelect(preset);
                b.PobPath=Path.Combine("bin","LabelDE.xml");b.PobRevision="r1";
                lens.TestLinkLine("PoB: LabelDE · Deadeye 71 · saved 1 min ago");
                lens.TestRefreshHealth();
                expect(!pob.Enabled && pob.ForeColor!=Lens.AmberText,"a usable link stays grey");

                // The helper did not start: own row, one pop-up per run.
                lens.TestHelper(false);
                expect(lens.TestHealthDirty,"the helper's answer marks the health line for the next free tick");
                lens.TestRefreshHealth();lens.TestRefreshHealth();
                expect(helper.Available && helper.ForeColor==Lens.AmberText && lens.TestBalloons.Count(t=>t=="Character helper did not start")==1,
                    "a helper that did not start gets its row and one pop-up: "+string.Join(" | ",lens.TestBalloons));
                lens.TestHelper(true);lens.TestRefreshHealth();
                expect(!helper.Available,"a ready helper clears its row");

                // The character file went missing: amber PoB line, one pop-up.
                b.PobRevision=null;lens.TestLinkLine("PoB: LabelDE.xml not found   /   Link it again");
                lens.TestRefreshHealth();lens.TestRefreshHealth();
                expect(pob.ForeColor==Lens.AmberText && lens.TestBalloons.Count(t=>t=="Character file not found")==1,"a missing character file: amber line and one pop-up");
                // Nothing runs during a hold: the tick waits until no key is held.
                lens.TestMarkHealth();
                Game.Fixture=null;lens.TestTick();
                expect(!lens.TestHealthDirty,"a free tick applies a pending refresh");

                var watch=Stopwatch.StartNew();
                const int runs=200;
                for(int i=0;i<runs;i++)lens.TestRefreshHealth();
                Console.WriteLine("Tray health: menu refresh (rules, rows, hover; icon unchanged) "+(watch.Elapsed.TotalMilliseconds/runs).ToString("0.000")+" ms");
                watch.Restart();
                for(int i=0;i<20;i++)Lens.MakeIcon(i%2==0).Dispose();
                Console.WriteLine("Tray health: icon swap "+(watch.Elapsed.TotalMilliseconds/20).ToString("0.000")+" ms, only when the level changes");
                menu.Dispose();
            }
        }finally{
            Game.Mock=false;Game.Fixture=null;
            foreach(var ext in new[]{"tsv","gear","gear.lock","pob-link.tsv"}){var f=Path.ChangeExtension(profile,ext);if(File.Exists(f))File.Delete(f);}
        }
    }
}
