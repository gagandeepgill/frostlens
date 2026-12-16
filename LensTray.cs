using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

partial class Lens {
    void ClearPreset(){
        var b=profiles.Selected;
        if(b.Custom)return;
        choosing=true;Reset();
        try{
            using(var owner=Front())
            if(MessageBox.Show(owner,"Remove saved gear and unlink PoB for "+b.Name+"? Other builds and your PoB files will stay unchanged.",
                "Clear saved gear",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            b.ClearGear();lastAlt.Visible=false;
            latest=null;ClosePob();SaveGear();MenuBuilds();
        }finally{choosing=false;}
    }
    // A hidden owner that keeps FrostLens's own dialogs above a borderless
    // game, so an open dialog (which pauses checks) is never out of sight.
    // Its window is made topmost when a dialog asks for it and is never shown,
    // so it takes no focus from the game.
    internal static Form Front(){
        return new Form{TopMost=true,ShowInTaskbar=false};
    }
    static bool YesNo(string text,string title){
        using(var owner=Front())
            return MessageBox.Show(owner,text,title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void Choose(){
        if(choosing)return;
        choosing=true;Reset();
        try{
            var choice=Pick();
            if(choice!=null)SelectBuild(choice);
        }finally{choosing=false;}
    }
    Build Pick(){
#if TEST
        if(TestPick!=null)return TestPick();
#endif
        using(var picker=new Picker(profiles,model,latest){TopMost=true})
            return picker.ShowDialog()==DialogResult.OK?picker.Choice:null;
    }
    void SelectBuild(Build b){
        Reset();profiles.Selected.ConfirmedStats=null;profiles.Selected=b;
        RefreshPob();lastAlt.Visible=false;
        bool failed=profiles.GearError;
        try{profiles.Save();}catch(Exception){using(var owner=Front())MessageBox.Show(owner,"The profile is active for this session. Windows could not save it.","FrostLens");}
        if(!failed && profiles.GearError)WarnSave();
        MenuBuilds();
        pobText=profiles.Selected.PobPath==null?PobLine(null):CheckPob(profiles.Selected);
        RefreshHealth();
    }
    void MenuBuilds(){
        builds.Text="Switch build    /    "+profiles.Selected.Name;
        builds.DropDownItems.Clear();
        foreach(var b in profiles.All){
            string label=b.Name+(b.Source==null?"":"   /   "+b.LoadoutLabel);
            var li=new ToolStripMenuItem(label.Replace("&","&&")){Checked=b==profiles.Selected};
            li.Click+=(s,e)=>SelectBuild(b);builds.DropDownItems.Add(li);
        }
        builds.DropDownItems.Add("Manage custom builds…",null,(s,e)=>Choose());
    }
    // The whole icon turns amber when something needs the owner: a badge is
    // unreadable at tray size (owner, 16 Dec 2026, "Go, as mocked").
    internal static readonly Color Amber=Color.FromArgb(240,168,40),AmberText=Color.FromArgb(160,82,0),Green=Color.FromArgb(46,160,67);
    internal static Icon MakeIcon(bool amber=false){
        using(var b=new Bitmap(32,32))
        using(var g=Graphics.FromImage(b))
        using(var fill=new SolidBrush(amber?Amber:Color.MidnightBlue))
        using(var p=new Pen(amber?Color.MidnightBlue:Color.FromArgb(127,224,255),2.6f)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(fill,0,0,32,32);
            g.TranslateTransform(16,16);
            for(int n=0;n<6;n++){g.DrawLine(p,0,0,13,0);g.DrawLine(p,7,0,10,-4);g.DrawLine(p,7,0,10,4);g.RotateTransform(60);}
            IntPtr ptr=b.GetHicon();
            try{using(var ic=Icon.FromHandle(ptr)) return (Icon)ic.Clone();}finally{DestroyIcon(ptr);}
        }
    }
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    ContextMenuStrip TrayMenu(){
        var menu=new ContextMenuStrip();
        // The verdict line, with its dot in the tick gutter. Enabled so the dot
        // keeps its colour; clicking it does nothing.
        headline=new ToolStripMenuItem("FrostLens   /   Ready");
        menu.Items.Add(headline);
        menu.Items.Add(BuildLine(BuildInfo.Sha,BuildInfo.Date,BuildInfo.Dirty)).Enabled=false;
        menu.Items.Add(status);
        checksRow=new ToolStripMenuItem{Visible=false};
        menu.Items.Add(checksRow);
        menu.Items.Add(gearStatus);
        pobStatus=new ToolStripMenuItem{Enabled=false};
        menu.Items.Add(pobStatus);
        int afterPob=menu.Items.Count;
        var setAside=menu.Items.Add("Set the unreadable gear file aside and save again…",null,(s,e)=>SetAsideGear());
        menu.Items.Add(lastAlt);
        var clear=menu.Items.Add("Clear saved gear for this build…",null,(s,e)=>ClearPreset());
        var import=new ToolStripMenuItem("Import equipped gear from PoB 2…");
        import.DropDownItems.Add("Weapon set 1…",null,(s,e)=>ImportGear(1));
        import.DropDownItems.Add("Weapon set 2…",null,(s,e)=>ImportGear(2));
        menu.Items.Add(import);
        var refresh=menu.Items.Add("Refresh my character in PoB…",null,(s,e)=>OpenPob());
        helperRow=new ToolStripMenuItem(Health.HelperRow){Visible=false};
        lastSessionRow=new ToolStripMenuItem{Enabled=false,Visible=false};
        menu.Items.Insert(afterPob,lastSessionRow);
        menu.Items.Insert(afterPob,helperRow);
        menu.Items.Add("Link saved PoB build for Shift + Alt…",null,(s,e)=>LinkPob());
        menu.Items.Add("Unlink PoB build",null,(s,e)=>{
            Reset();profiles.Selected.PobPath=profiles.Selected.PobRevision=null;ClosePob();SaveLinks();RefreshHealth();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Show sample for 12 seconds",null,(s,e)=>Preview());
        var stats=new ToolStripMenuItem("Confirm totals for next comparison…");
        menu.Items.Add(stats);
        stats.Click+=(s,e)=>{
            if(choosing || closing)return;
            choosing=true;Reset();
            try{Requirements.Confirm(profiles.Selected);}
            finally{choosing=false;}
        };
        var alt=new ToolStripMenuItem("Check one item on Alt"){Checked=true,CheckOnClick=true};
        alt.Click+=(s,e)=>{altEnabled=alt.Checked;Reset();RefreshHealth();};
        menu.Items.Add(alt);
        var shift=new ToolStripMenuItem("Compare visible items on Shift"){Checked=true,CheckOnClick=true};
        shift.Click+=(s,e)=>{shiftEnabled=shift.Checked;Reset();RefreshHealth();};
        menu.Items.Add(shift);
        var left=new ToolStripMenuItem("Guess the worn Shift card from where the item is"){
            CheckOnClick=true,Checked=guessSide,
            ToolTipText="Without an Alt save: left card in the backpack, right card in the stash or a shop. Untick if your tooltips switch sides. A guessed side never saves gear."};
        left.Click+=(s,e)=>{guessSide=left.Checked;Reset();};
        menu.Items.Add(left);
        shift.ToolTipText="Hold Shift + Alt for detailed comparisons with both checks enabled. Clicking clears the details.";
        var scan=new ToolStripMenuItem("Check inventory on I"){Checked=true,CheckOnClick=true};
        scan.Click+=(s,e)=>{inventoryKey=scan.Checked;Reset();RefreshHealth();};
        menu.Items.Add(scan);
        var track=new ToolStripMenuItem("Track equipped gear"){Checked=trackEquipped,CheckOnClick=true};
        track.Click+=(s,e)=>{
            if(!track.Checked && profiles.All.Any(b=>b.HasTracked) && !YesNo(
                "Turning off tracking clears automatic readings for every build. Use Pause all item checks to keep them. Turn tracking off?",
                    "Track equipped gear")){
                track.Checked=true;return;
            }
            scan.Enabled=track.Checked;SetTracking(track.Checked);RefreshHealth();
        };
        menu.Items.Add(track);
        var pause=new ToolStripMenuItem("Pause all item checks"){CheckOnClick=true};
        pause.Click+=(s,e)=>{paused=pause.Checked; Reset();RefreshPob();Status(paused?"Paused":"Waiting for Path of Exile 2");RefreshHealth();};
        menu.Items.Add(pause);
        var highlight=new ToolStripMenuItem("Highlight priorities inside tooltip"){Checked=true,CheckOnClick=true};
        highlight.Click+=(s,e)=>{inline=highlight.Checked;Reset();};
        menu.Items.Add(highlight);
        var legend=new ToolStripMenuItem("Show color legend"){Checked=true,CheckOnClick=true};
        legend.Click+=(s,e)=>{marks.ShowLegend=legend.Checked;Reset();};
        menu.Items.Add(legend);
        var show=new ToolStripMenuItem("Show item details beside tooltip"){CheckOnClick=true};
        show.Click+=(s,e)=>{details=show.Checked;Reset();};
        menu.Items.Add(show);
        var compact=new ToolStripMenuItem("Compact side panel"){CheckOnClick=true};
        compact.Click+=(s,e)=>{panel.Compact=compact.Checked;Reset();};
        menu.Items.Add(compact);
        builds=new ToolStripMenuItem();MenuBuilds();menu.Items.Add(builds);
        var stage=new ToolStripMenuItem{CheckOnClick=true};
        menu.Opening+=(s,e)=>{
            var b=profiles.Selected;
            gearStatus.Visible=profiles.GearError || !b.Custom;
            pobStatus.Visible=!b.Custom;
            pobStatus.Text=CheckPob(b).Replace("&","&&");
            refresh.Visible=!b.Custom && b.PobPath!=null && PobLink.PobExe(b.PobPath)!=null;
            // Only when the file was rejected at start, never after a failed write.
            setAside.Visible=profiles.GearBlocked;
            gearStatus.Text=profiles.GearError?"Gear file unavailable  /  Changes are temporary":
                b.TrayProgress;
            clear.Visible=!b.Custom;
            stats.Enabled=!b.Custom && shiftEnabled;
            stats.Text=b.ConfirmedStats==null?"Confirm totals for next comparison…":"Update confirmed totals for next comparison…";
            stage.Visible=!b.Custom && (b.Hybrid || b.Crit);
            stage.Text=b.Hybrid?"I use Ghost Dance now":"I use critical hits now";
            stage.Checked=b.StageConfirmed;
            RefreshHealth();
        };
        stage.Click+=(s,e)=>{Reset();profiles.Selected.StageConfirmed=stage.Checked;};
        menu.Items.Add(stage);
        var market=new ToolStripMenuItem("Greatbow prices • Conquerors of Wraeclast");
        market.DropDownItems.Add("Compare +3 Greatbows on Trade",null,(s,e)=>OpenLink(Market.Greatbows));
        market.DropDownItems.Add("Compare +3 bows with an extra arrow",null,(s,e)=>OpenLink(Market.ArrowBows));
        market.DropDownItems.Add("Dec 14 asks only • no confirmed sales").Enabled=false;
        menu.Items.Add(market);
        menu.Items.Add("Gear guide and build settings…",null,(s,e)=>Choose());
        menu.Items.Add("Fubgun’s Ice Shot guide",null,(s,e)=>OpenLink("https://mobalytics.gg/poe-2/builds/ice-shot-deadeye"));
        menu.Items.Add("Guide and data license",null,(s,e)=>Guide());
        menu.Items.Add(new ToolStripSeparator());
        // Always on (owner, 15 Dec 2026: "have it on always"): no tick. The line
        // says what is kept; Delete still clears them.
        var keep=new ToolStripMenuItem("Keeping the last "+SavedReads.Keep+" reads on this PC"){Enabled=false,
            ToolTipText="Each I, Alt or Shift press saves the screen area it already read, with where the pointer was and what FrostLens said. On this PC only. The oldest is deleted after "+SavedReads.Keep+". A read that missed is kept apart in the misses folder, newest "+SavedReads.KeepMisses+"."};
        var openReads=new ToolStripMenuItem("Open saved reads",null,(s,e)=>OpenReads());
        var deleteReads=new ToolStripMenuItem("Delete saved reads…",null,(s,e)=>DeleteReads());
        menu.Items.Add(keep);
        menu.Items.Add(openReads);
        menu.Items.Add(deleteReads);
        menu.Items.Add("Open press log",null,(s,e)=>OpenLog());
        menu.Opening+=(s,e)=>{
            int count=reads.Count(),missed=reads.MissCount();
            openReads.Visible=deleteReads.Visible=reads.On || count+missed>0;
            openReads.Text=ReadsLine(count,missed);
            deleteReads.Enabled=count+missed>0;
            lastSessionRow.Text=Health.SessionRow(lastSession,missed)??"";
            lastSessionRow.Visible=lastSession!=null;
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit FrostLens",null,(s,e)=>RequestExit(false));
        return menu;
    }
    internal static string DeleteAsk(int count,int missed){
        string reads=count+" saved read"+(count==1?"":"s");
        if(missed==0)return "Delete the "+reads+" on this PC?";
        return "Delete the "+reads+" and the "+missed+" kept missed read"+(missed==1?"":"s")+" on this PC? Kept misses are what the next log check learns from.";
    }
    void SetAsideGear(){
        if(choosing || closing || !profiles.GearBlocked)return;
        choosing=true;Reset();
        try{
            if(!YesNo("FrostLens could not read profiles.gear when it started, so gear saved since then is temporary.\r\n\r\n"+
                "Rename that file to profiles.gear.unreadable-<date and time> in the same folder, and save this session’s gear to a new file? "+
                "Nothing is deleted. Gear stored only in the old file stays in the renamed file.","Saved gear unavailable"))return;
            var moved=profiles.SetAside();
            using(var owner=Front())MessageBox.Show(owner,moved==null?
                "Windows could not rename profiles.gear. Nothing changed, and gear changes stay temporary.":
                "The unreadable file is kept as "+Path.GetFileName(moved)+". "+(profiles.GearError?
                    "The new file could not be written yet. FrostLens tries again on the next save.":"Gear saves again."),"FrostLens");
            MenuBuilds();
        }finally{choosing=false;}
    }
    void LinkPob(){
        if(choosing || closing)return;
        choosing=true;Reset();
        try{
            using(var dialog=new OpenFileDialog{Title="Link this preset to a saved PoB 2 build",
                Filter="PoB 2 build (*.xml)|*.xml",RestoreDirectory=true}){
                // Start at the newest save, so linking is usually Open.
                string documents=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                var folders=PobLink.BuildFolders(profiles.Selected.PobPath,documents,AppDomain.CurrentDomain.BaseDirectory);
                var newest=PobLink.NewestSave(folders);
                if(newest!=null){dialog.InitialDirectory=Path.GetDirectoryName(newest);dialog.FileName=Path.GetFileName(newest);}
                else dialog.InitialDirectory=PobLink.StartFolder(folders,documents);
                using(var owner=Front())
                if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
                var build=profiles.Selected;
                string oldPath=build.PobPath,oldRevision=build.PobRevision;
                build.PobPath=dialog.FileName;
                string line=CheckPob(build);
                if(build.PobRevision==null){
                    build.PobPath=oldPath;build.PobRevision=oldRevision;
                    using(var owner=Front())MessageBox.Show(owner,line+".\r\nThe previous link is kept.","FrostLens");
                    return;
                }
                RefreshPob();
                SaveLinks();
                Status("PoB linked for "+build.Name);
            }
        }catch(Exception){Status("Could not link build");}
        finally{choosing=false;}
    }
    void ImportGear(int weaponSet){
        if(choosing||closing)return;
        if(profiles.Selected.Custom){
            using(var owner=Front())MessageBox.Show(owner,"Select an Ice Shot build to compare equipped items.","FrostLens");
            return;
        }
        choosing=true;Reset();
        bool applied=false;
        try{
            using(var dialog=new OpenFileDialog{
                Title="Choose poe_api_response.json after importing your character in Path of Building 2",
                Filter="Character response (*.json)|*.json",FileName="poe_api_response.json",RestoreDirectory=true}){
                using(var owner=Front())
                if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
                Equipment gear;
                var saved=File.GetLastWriteTimeUtc(dialog.FileName);
                using(var file=File.OpenRead(dialog.FileName))gear=Equipment.Read(file,model,weaponSet);
                var build=profiles.Selected;
                var now=DateTime.UtcNow;
                using(var owner=Front())
                if(MessageBox.Show(owner,gear.Preview(build,saved,now),"FrostLens   /   Check your gear",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                bool unlinked=build.ImportDropsLink(gear.Source);
                gear.Apply(build,Equipment.Old(saved,now));applied=true;lastAlt.Visible=false;
                SaveGear();
                // A kept link warms the helper again when the game is next in front.
                RefreshPob();
                latest=null;
                MenuBuilds();
                Status(ImportStatus(gear.Count,unlinked));
            }
        }catch(Exception){
            using(var owner=Front())MessageBox.Show(owner,applied?
                "Gear was imported, but the tray menu didn’t finish updating. Check the saved gear line in the tray menu.":
                "No gear changed. In Path of Building 2, import your character’s items, then choose the new poe_api_response.json. A character list or build XML won’t work.","FrostLens");
        }finally{choosing=false;}
    }
    void OpenLink(string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception){using(var owner=Front())MessageBox.Show(owner,"The default browser could not open the link.","FrostLens");}
    }
    void Guide(){
        using(var f=new Form{Text="FrostLens   /   Gear highlights",TopMost=true,StartPosition=FormStartPosition.CenterScreen,Width=630,Height=580})
        using(var stream=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("license"))){
            f.Controls.Add(new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,
                Font=new Font("Segoe UI",11),BackColor=Color.FromArgb(18,29,42),ForeColor=Color.AliceBlue,
                Text="FrostLens is independent and has no affiliation with or endorsement from Grinding Gear Games.\r\n\r\nPress I once to open inventory. After a short delay FrostLens checks the ten supported slots on the right. It uses saved stats and flags icon changes. Hidden modifiers require a PoB import or a tooltip. Pressing I in chat or to close inventory can also trigger one local capture. Disable Check inventory on I in the tray to stop it.\r\n\r\nHold Shift over an item to compare two visible English tooltips. Hold Shift + Alt for a detailed comparison with both checks enabled. Adding the second key starts a new comparison if the first check already ran. Release either key or click to clear details. Release both before checking again. Each new hold can read one local screen crop, even if no items are visible. Turn this off in the tray menu. Alt and Shift check visible equipment icons in that same crop. Changed icons flag old stats for review. Hold Alt over the equipped item to refresh it. The left ring is Ring 1 and the right is Ring 2. Shift can remember a marked equipped item outside the ring slots. Turning tracking off restores only unchanged manual and imported references.\r\n\r\nHover an identified item and hold Alt alone. Each hold reads at most one local screen crop, including outside inventory. Keep the pointer still. Release Alt to clear, then hold again for another item. Movement or an eight-second timeout also clears the highlights. Use English and windowed or borderless mode.\r\n\r\nDiamonds mark build priorities. Green means damage, blue defense, purple build priority and yellow situational. Other stats keep their original color. Use the tray menu to toggle the marks or a compact card. A match describes the stat type. Compare actual numbers and your resistance caps before swapping. Click the snowflake to open the gear guide. Import equipped gear from the tray using Path of Building 2, or check one equipped item by holding Alt. Check the numbers and choose Use as my item. For rings, select Ring 1 or Ring 2. Apply changes to save the item for this build on this PC. Press I after a restart to check for changed icons. Use Alt again after a swap, especially when two items look alike. Future checks compare the same stat types, with more details in the guide. The arrow goes from your saved item to the one under the cursor. Shift can refresh the reference on your next comparison.\r\n\r\nThe reference is Fubgun’s Ice Shot Deadeye. Turn on critical hit priority only after your crit swap. Aim for 75% fire, cold and lightning resistance. Check Spirit requirements before changing amulets.\r\n\r\n≈ compares visible values with standard roll ranges. T1 is strongest. A sum uses both damage endpoints. Combined mods, runes or poor text recognition can mislead. Hold Alt in game to verify.\r\n\r\nThe screen area each press read stays in your FrostLens folder on this PC, newest 200 only, plus up to 100 reads that missed (Delete saved reads in the tray clears them). A text line per press is kept on this PC. No clipboard or game input. The Greatbow estimate uses Dec 14 asking prices from Conquerors of Wraeclast for 24 hours. Open comparisons in your browser from the tray to verify.\r\n\r\nItem data from Lailloken / Exile-UI, 9685d011\r\n"+stream.ReadToEnd().Replace("\r","").Replace("\n","\r\n")});
            f.ShowDialog();
        }
    }
    // Saved reads: the press's own crop and answer, only while the tick is on.
    SavedReads reads=new SavedReads(SavedReads.DefaultRoot);
#if TEST
    public SavedReads TestReads {get{return reads;}}
    public void TestKeepReads(string root,bool on){reads=new SavedReads(root){On=on};}
#endif
    SavedReads.Read reading;
    // Made for every read, tick on or off: the press log uses the same answers.
    void KeepRead(Hold requested,Rectangle game,Rectangle crop){
        var active=profiles.Selected;
        reading=new SavedReads.Read{Gesture=requested,At=DateTime.Now,Game=game.Size,
            Pointer=new Point(anchor.X-game.X,anchor.Y-game.Y),Origin=new Point(crop.X-game.X,crop.Y-game.Y),
            Stamp=Stamp,Build=active.Custom?0:profiles.All.IndexOf(active)+1};
    }
    static string Stamp {get{return BuildInfo.Sha+(BuildInfo.Dirty?"+local":"");}}
    void Observe(string field,string value){if(reading!=null)reading.Observe(field,value);}
    void Say(string message){Status(message);Observe("status",message);}
    // Called once per press when its read ends: writes the press log line, then
    // hands the crop over instead of copying it; without the tick the crop is freed as before.
    void HandRead(Bitmap shot,int revision,Hold requested,Press pressed){
        var read=reading;reading=null;
        if(read!=null)read.Observe("pending",SavedReads.Slots(profiles.Selected.Inventory.Pending));
        bool keep=reads.On && shot!=null && read!=null;
        if(pressed!=null && !closing){
            long ms=time.ElapsedMilliseconds-pressed.At;
            string key=PressLog.Key(pressed.Key);
            string line;
            string[] miss=null;
            if(pressed.Error!=null){line=key+" check failed "+pressed.Error+" after "+ms+" ms";miss=new[]{SavedReads.Failed,pressed.Error};}
            else if(shot==null)line=key+" no read "+Invalid(revision,requested);
            else if(!Valid(revision,requested)){
                string why=revision!=version && stopped!=null?stopped:Invalid(revision,requested);
                line=key+" read dropped, "+why+", after "+ms+" ms";
                miss=new[]{SavedReads.Dropped,why};
            }else{
                line=key+" read "+ms+" ms "+Answer(read);
                if(read!=null)miss=SavedReads.Miss(requested,read.Observed);
            }
            if(keep)line+=" crop "+SavedReads.FolderName(read);
            Log(pressed.When,line);
            session.Presses++;
            if(line.StartsWith(key+" read ") && !line.StartsWith(key+" read dropped"))session.Read++;
            if(miss!=null){
                session.Misses++;
                // Before the hand-over: Save puts it with the kept misses.
                if(read!=null)reads.Pin(read,miss[0],miss[1]);
            }
        }
        if(shot==null)return;
        if(!keep){shot.Dispose();return;}
        read.Frame=shot;
        reads.Save(read);
    }
    static string Answer(SavedReads.Read read){
        if(read==null || read.Observed.Count==0)return "no answer";
        return string.Join(", ",read.Observed.Select(p=>p.Key+" "+p.Value));
    }

    // Press log: one line per I, Alt or Shift press. A press opens when its key
    // starts a hold and gets exactly one line: a read, a dropped read, a failed
    // check, or no read with the reason. A key that starts no hold gets one line
    // per down edge. Nothing is captured for it and it adds no timer.
    PressLog log=new PressLog(PressLog.DefaultRoot);
#if TEST
    public void TestPressLog(string root){log=root==null?null:new PressLog(root);}
    public PressLog TestLog {get{return log;}}
#endif
    internal sealed class Press {public Hold Key;public long At;public DateTime When;public string Error;}
    // The press waiting for its delay. Scan takes it over when the delay ends.
    Press press;
    Hold seen;
    Size foundGame;
    void Log(DateTime at,string text){if(log!=null)log.Write(at,text);}
    // This run's presses for the exit line: every press line, the reads that
    // gave an answer (a miss included), and the misses (each also kept in reads\misses when it has a crop).
    internal sealed class Session {public int Presses,Read,Misses;}
    internal Session session=new Session();
    // A plain Shift whose linked character did not judge it, known after the read.
    void CharacterMissed(SavedReads.Read read,string outcome){
        if(!SavedReads.CharacterMissed(outcome))return;
        // One press is one miss in the count, even if it was already dropped.
        if(read==null || read.Missed.Count==0)session.Misses++;
        reads.Pin(read,SavedReads.ShiftCharacter,outcome);
    }
    void StartPress(Hold key){
        // Should not happen: a waiting press is always closed before the next hold.
        if(press!=null){Log(press.When,PressLog.Key(press.Key)+" no read a new press started first");session.Presses++;}
        press=new Press{Key=key,At=time.ElapsedMilliseconds,When=DateTime.Now};
    }
    // Why the running read was cancelled: the first reason given after it started.
    string stopped;
    Press TakePress(){var p=press;press=null;stopped=null;return p;}
    // A press still waiting for its delay. Once Scan has it, its read writes the line.
    void NotRead(string why){
        if(busy && stopped==null)stopped=why;
        if(press==null)return;
        var p=press;press=null;
        Log(p.When,PressLog.Key(p.Key)+" no read "+why+(busy?", previous read still running":""));
        session.Presses++;
    }
    // A key that starts no hold. Other keys (Space, Enter, typing) are never logged.
    void Unread(Hold down,string why){
        if(down==Hold.Blocked && !Game.OwnKey)return;
        Log(DateTime.Now,PressLog.Key(down)+" no read "+why);
        session.Presses++;
    }
    string Refused(Hold down){
        if(down==Hold.Blocked)return "blocked chord (Ctrl, Win, Tab, Esc, Space, Enter, F4, Print Screen, I with a modifier, or a click with Alt)";
        if(down==Hold.Alt && !altEnabled)return "Alt check turned off in the tray";
        if(down==Hold.Shift && !shiftEnabled)return "Shift compare turned off in the tray";
        if(down==Hold.Detail && (!altEnabled || !shiftEnabled))return "Shift+Alt needs both checks on in the tray";
        if(down==Hold.Inventory && !trackEquipped)return "tracking turned off in the tray";
        if(down==Hold.Inventory && !inventoryKey)return "I check turned off in the tray";
        if(down==Hold.Inventory && profiles.Selected.Custom)return "custom build selected";
        return null;
    }
    // Why a hold ended: a press waiting for its delay, or the read it started.
    string Cancel(Hold down,Rectangle game){
        long now=time.ElapsedMilliseconds;
        string before=press==null?"":" before the read";
        if(game!=lastGame)return "game window changed";
        if(down!=current && !(current==Hold.Inventory && down==Hold.None)){
            if(down!=Hold.None)return "key changed to "+PressLog.Key(down)+before;
            if(press==null)return "key released";
            return "released after "+(now-press.At)+" ms, reads at "+PressLog.DelayMs(current)+" ms";
        }
        if(now>=expires)return "timed out";
        return "pointer moved "+Moved()+" px"+before;
    }
    // Why a captured or nearly captured read was not shown.
    string Invalid(int revision,Hold requested){
        if(closing)return "FrostLens closing";
        Rectangle game;
        bool active=false;
        try{active=Game.Active(out game);}catch(Exception){}
        if(!active)return "game lost focus";
        var down=Game.Inspection;
        if(requested!=Hold.Inventory && down!=requested)return down==Hold.None?"key released":"key changed to "+PressLog.Key(down);
        if(requested==Hold.Inventory && down!=Hold.None && down!=Hold.Inventory)return "key changed to "+PressLog.Key(down);
        int px=Moved();
        if(px>0 && requested!=Hold.Inventory)return "pointer moved "+px+" px";
        if(time.ElapsedMilliseconds>=expires && expires!=0)return "timed out";
        return "cancelled";
    }
    int Moved(){
        var p=Game.Mouse;
        return (int)Math.Round(Math.Sqrt((double)(p.X-anchor.X)*(p.X-anchor.X)+(double)(p.Y-anchor.Y)*(p.Y-anchor.Y)));
    }
    // While paused the game is still checked for focus, so a press there says why
    // nothing happened. Only the key state is read: no capture.
    void PausedKey(){
        if(!paused){seen=Hold.None;return;}
        Rectangle game;
        bool active=false;
        try{active=Game.Active(out game);}catch(Exception){}
        if(!active){seen=Hold.None;return;}
        var down=Game.Inspection;
        bool fresh=down!=seen;seen=down;
        if(fresh && down!=Hold.None)Unread(down,"paused in the tray");
    }
    void GameFound(Size size){
        if(size==foundGame)return;
        foundGame=size;
        Log(DateTime.Now,"game "+size.Width+"x"+size.Height);
    }
    void LogStart(){
        Log(DateTime.Now,"start build "+Stamp+", I "+(inventoryKey && trackEquipped?"on":"off")+", Alt "+(altEnabled?"on":"off")+
            ", Shift "+(shiftEnabled?"on":"off")+", tracking "+(trackEquipped?"on":"off")+", reads "+(reads.On?"kept":"not kept"));
    }
    void Exiting(){
        Log(DateTime.Now,ExitLine(session));
        if(log!=null)log.Flush(1000);
    }
    internal static string ReadsLine(int count,int missed){
        return "Open saved reads   /   "+count+" of "+SavedReads.Keep+(missed>0?", "+missed+" missed kept":"");
    }
    // "exit, 42 presses, 35 read, 3 missed": the sweep and press_report read it.
    internal static string ExitLine(Session s){
        return "exit, "+s.Presses+" presses, "+s.Read+" read, "+s.Misses+" missed";
    }
    void OpenLog(){
        try{
            Directory.CreateDirectory(log.Root);
            if(!File.Exists(log.File))File.WriteAllText(log.File,"");
            Process.Start(new ProcessStartInfo(log.File){UseShellExecute=true});
        }catch(Exception){using(var owner=Front())MessageBox.Show(owner,"Windows could not open "+log.File+".","FrostLens");}
    }
    void OpenReads(){
        try{
            Directory.CreateDirectory(reads.Root);
            Process.Start(new ProcessStartInfo(reads.Root){UseShellExecute=true});
        }catch(Exception){using(var owner=Front())MessageBox.Show(owner,"Windows could not open "+reads.Root+".","FrostLens");}
    }
    void DeleteReads(){
        if(choosing || closing)return;
        int count=reads.Count(),missed=reads.MissCount();
        if(count+missed==0)return;
        choosing=true;Reset();
        try{
            using(var owner=Front())
            if(MessageBox.Show(owner,DeleteAsk(count,missed),"Delete saved reads",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(reads.DeleteAll()>0)using(var owner=Front())MessageBox.Show(owner,"Some saved reads are in use and were kept. Close the folder and try again.","FrostLens");
        }finally{choosing=false;}
    }
    // A failed check keeps its line for a few seconds so it can be seen.
    long failedUntil;
    void Status(string message){
        if(time.ElapsedMilliseconds<failedUntil)return;
        if(status.Text==message)return;
        status.Text=message;tray.Text=TrayText(health!=null && health.NeedsYou?health.Hover:message);
    }

    // Tray health (owner, 16 Dec 2026, "Go, as mocked"; rules in Health.cs).
    ToolStripMenuItem headline,checksRow,helperRow,lastSessionRow,pobStatus;
    Health health;
    bool amberIcon;
    // Set where a read or save may have changed the answer; the tick applies it
    // once no key is held, so nothing runs during a hold.
    bool healthDirty;
    // The selected preset's PoB line from its last CheckLink.
    string pobText;
    // The link (path and revision) whose helper did not get ready, if any.
    string helperFailed;
    // Pop-ups already shown this run, one per problem.
    readonly System.Collections.Generic.HashSet<string> warned=new System.Collections.Generic.HashSet<string>();
    // The previous run, from the press log's tail, read once at start.
    Health.Session lastSession;
    static Bitmap amberDot,greenDot;
#if TEST
    public Health TestHealth {get{return health;}}
    public bool TestAmberIcon {get{return amberIcon;}}
    public System.Collections.Generic.List<string> TestBalloons=new System.Collections.Generic.List<string>();
    public void TestHelper(bool ready){Warmed(null,LinkKey(profiles.Selected),ready?"ready":"PoB unavailable · Local engine missing");}
    public void TestRefreshHealth(){RefreshHealth();}
    public void TestLinkLine(string line){pobText=line;}
    // The real tray menu, built as at start, with the start icon.
    public ContextMenuStrip TestMenu(){
        var menu=TrayMenu();tray.ContextMenuStrip=menu;
        if(tray.Icon==null){tray.Icon=MakeIcon();amberIcon=false;}
        RefreshHealth();
        return menu;
    }
    public Icon TestIcon {get{return tray.Icon;}}
    public string TestTrayText {get{return tray.Text;}}
    public ToolStripMenuItem[] TestRows {get{return new[]{headline,status,checksRow,gearStatus,pobStatus,helperRow,lastSessionRow};}}
    public void TestLastSession(Health.Session s){lastSession=s;}
    public void TestMarkHealth(){healthDirty=true;}
    public bool TestHealthDirty {get{return healthDirty;}}
    public void TestSelect(Build b){if(!profiles.All.Contains(b))profiles.All.Add(b);SelectBuild(b);}
#endif
    static string LinkKey(Build b){return b.PobPath+"\n"+b.PobRevision;}
    Health.Facts HealthFacts(){
        var b=profiles.Selected;
        return new Health.Facts{GearError=profiles.GearError,Custom=b.Custom,Paused=paused,
            AltOn=altEnabled,ShiftOn=shiftEnabled,IOn=inventoryKey,TrackOn=trackEquipped,
            AltAsk=b.Custom?null:b.AltAsk,Linked=b.PobPath!=null,LinkUsable=b.PobRevision!=null,
            HelperFailed=b.PobPath!=null && helperFailed==LinkKey(b),PobLine=pobText};
    }
    void RefreshHealth(){
        healthDirty=false;
        if(closing)return;
        var h=Health.Of(HealthFacts());
        health=h;
        if(headline!=null){
            headline.Text=h.Headline;
            headline.Image=Dot(h.NeedsYou);
            headline.ForeColor=h.NeedsYou?AmberText:SystemColors.ControlText;
            status.Visible=h.Checks==null;
            checksRow.Visible=h.Checks!=null;
            if(h.Checks!=null)checksRow.Text=h.Checks;
            Paint(checksRow,h.Checks!=null);
            Paint(gearStatus,h.GearAmber);
            Paint(pobStatus,h.PobAmber);
            helperRow.Visible=h.Helper!=null;
            Paint(helperRow,h.Helper!=null);
        }
        // Swap the icon only when the level changes, and free the old one.
        bool was=amberIcon;
        if(h.NeedsYou!=amberIcon && tray.Icon!=null){
            var old=tray.Icon;
            tray.Icon=MakeIcon(h.NeedsYou);
            old.Dispose();
        }
        amberIcon=h.NeedsYou;
        // Hover names the first problem; back to the status line once all is fine.
        if(h.NeedsYou)tray.Text=TrayText(h.Hover);
        else if(was)tray.Text=TrayText(status.Text);
        var b=profiles.Selected;
        if(!b.Custom && b.PobPath!=null){
            var link=b.PobRevision==null?Health.LinkBalloon(pobText,b.PobPath):null;
            if(link!=null)Balloon("link "+b.PobPath+" "+link[0],link);
            else if(h.Helper!=null)Balloon("helper "+LinkKey(b),Health.HelperBalloon);
        }
    }
    void Balloon(string key,string[] tip){
        if(!warned.Add(key))return;
#if TEST
        TestBalloons.Add(tip[0]);
#endif
        if(tray.Visible)tray.ShowBalloonTip(5000,tip[0],tip[1],ToolTipIcon.Warning);
    }
    // An amber row is enabled so its colour shows (a disabled item draws grey);
    // it has no action. A grey row is disabled as before.
    static void Paint(ToolStripMenuItem row,bool amber){
        row.Enabled=amber;
        row.ForeColor=amber?AmberText:SystemColors.ControlText;
        row.Image=amber?Dot(true):null;
    }
    static Bitmap Dot(bool amber){
        if(amber && amberDot!=null)return amberDot;
        if(!amber && greenDot!=null)return greenDot;
        var b=new Bitmap(16,16);
        using(var g=Graphics.FromImage(b))
        using(var fill=new SolidBrush(amber?Amber:Green)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(fill,4,4,8,8);
        }
        if(amber)amberDot=b;else greenDot=b;
        return b;
    }
    // The warm task's answer, on the UI thread. Only the helper still in use
    // counts: one closed by a build switch or the game closing is not a fault.
    void Warmed(PobSession session,string key,string result){
        if(closing || session!=pob)return;
        bool ready=result=="ready";
        // A save changed under it: the next game focus picks the new save up.
        if(!ready && result!=null && result.StartsWith(PobSession.Changed,StringComparison.Ordinal))return;
        helperFailed=ready?null:key;
        healthDirty=true;
    }
    // The selected preset's PoB link, file name only.
    internal static string PobLine(string path){
        return path==null?"PoB: not linked   /   link your character below":"PoB: linked to "+Path.GetFileName(path);
    }
    static string latestTree;
    static string LatestTree(){
        if(latestTree==null){
            try{latestTree=PobLink.LatestTree(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "PathOfBuilding-PoE2-0.26.0","src","GameVersions.lua"));}catch(Exception){}
            latestTree=latestTree??"";
        }
        return latestTree;
    }
    // Reads the linked save again: a newer save of the same file is adopted
    // (its new revision), and a file FrostLens cannot use gets no revision,
    // so Shift + Alt runs no PoB line from it. The path stays linked, so
    // saving the build again in PoB fixes it without linking again.
    internal static string CheckLink(Build b,string latest,DateTime now){
        if(b.PobPath==null){b.PobRevision=null;return PobLine(null);}
        string name=Path.GetFileName(b.PobPath);
        PobLink.Info info;
        try{
            if(!File.Exists(b.PobPath)){b.PobRevision=null;return "PoB: "+name+" not found   /   Link it again";}
            info=PobLink.Describe(b.PobPath);
            if(PobLink.Newer(info.Tree,latest)){b.PobRevision=null;return "PoB: "+info.Name+" has a newer passive tree than FrostLens reads";}
            b.PobRevision=PobSwap.Fingerprint(b.PobPath);
        }catch(Exception){b.PobRevision=null;return "PoB: "+name+" could not be read   /   Save it again in PoB";}
        return PobLink.Line(info,now);
    }
    string CheckPob(Build b){
        string before=b.PobRevision;
        string line=CheckLink(b,LatestTree(),DateTime.UtcNow);
        if(b==profiles.Selected){
            if(before!=b.PobRevision)ClosePob();
            pobText=line;healthDirty=true;
        }
        return line;
    }
    void SaveLinks(){
        healthDirty=true;
        try{profiles.SaveLinks();}catch(Exception){Status("PoB link kept for this session only");}
    }
    // Opens PoB 2 so the owner can press Import and Save; FrostLens never
    // signs in or imports itself. PoB opens on a new build, not the linked
    // one (it takes no build path at launch).
    void OpenPob(){
        var exe=profiles.Selected.PobPath==null?null:PobLink.PobExe(profiles.Selected.PobPath);
        if(exe==null)return;
        try{
            Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=true});
            Status("PoB open: load "+Path.GetFileNameWithoutExtension(profiles.Selected.PobPath)+", Import, then Save");
        }catch(Exception){Status("Could not open Path of Building");}
    }
    // An import keeps the preset's link unless it is a different character
    // (the preview says so first).
    internal static string ImportStatus(int count,bool unlinked){
        return count+" positions loaded"+(unlinked?"   /   PoB link removed (different character)":"");
    }
    // Which commit this exe was built from, stamped by build.sh. A clean build shows the commit date,
    // an edited or unknown one shows when it was built.
    internal static string BuildLine(string sha,string date,bool dirty){
        if(sha=="unknown")return "Build unknown   /   built "+date;
        return dirty?"Build "+sha+" + local changes   /   built "+date:"Build "+sha+"   /   "+date;
    }
    // A long tooltip must never tear down the overlay after a successful read.
    internal static string TrayText(string message){
        string text="FrostLens • "+message;
        return text.Length<=63?text:text.Substring(0,char.IsHighSurrogate(text[61])?61:62)+"…";
    }
}
