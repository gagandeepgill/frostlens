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
    static Icon MakeIcon(){
        using(var b=new Bitmap(32,32))
        using(var g=Graphics.FromImage(b))
        using(var p=new Pen(Color.FromArgb(127,224,255),2.6f)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(Brushes.MidnightBlue,0,0,32,32);
            g.TranslateTransform(16,16);
            for(int n=0;n<6;n++){g.DrawLine(p,0,0,13,0);g.DrawLine(p,7,0,10,-4);g.DrawLine(p,7,0,10,4);g.RotateTransform(60);}
            IntPtr ptr=b.GetHicon();
            try{using(var ic=Icon.FromHandle(ptr)) return (Icon)ic.Clone();}finally{DestroyIcon(ptr);}
        }
    }
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    ContextMenuStrip TrayMenu(){
        var menu=new ContextMenuStrip();
        menu.Items.Add("FrostLens   /   Gear highlights").Enabled=false;
        menu.Items.Add(BuildLine(BuildInfo.Sha,BuildInfo.Date,BuildInfo.Dirty)).Enabled=false;
        menu.Items.Add(status);
        menu.Items.Add(gearStatus);
        var setAside=menu.Items.Add("Set the unreadable gear file aside and save again…",null,(s,e)=>SetAsideGear());
        menu.Items.Add(lastAlt);
        var clear=menu.Items.Add("Clear saved gear for this build…",null,(s,e)=>ClearPreset());
        var import=new ToolStripMenuItem("Import equipped gear from PoB 2…");
        import.DropDownItems.Add("Weapon set 1…",null,(s,e)=>ImportGear(1));
        import.DropDownItems.Add("Weapon set 2…",null,(s,e)=>ImportGear(2));
        menu.Items.Add(import);
        menu.Items.Add("Link saved PoB build for Shift + Alt…",null,(s,e)=>LinkPob());
        menu.Items.Add("Unlink PoB build",null,(s,e)=>{
            Reset();profiles.Selected.PobPath=profiles.Selected.PobRevision=null;ClosePob();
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
        alt.Click+=(s,e)=>{altEnabled=alt.Checked;Reset();};
        menu.Items.Add(alt);
        var shift=new ToolStripMenuItem("Compare visible items on Shift"){Checked=true,CheckOnClick=true};
        shift.Click+=(s,e)=>{shiftEnabled=shift.Checked;Reset();};
        menu.Items.Add(shift);
        var left=new ToolStripMenuItem("Guess the worn Shift card from where the item is"){
            CheckOnClick=true,Checked=guessSide,
            ToolTipText="Without an Alt save: left card in the backpack, right card in the stash or a shop. Untick if your tooltips switch sides. A guessed side never saves gear."};
        left.Click+=(s,e)=>{guessSide=left.Checked;Reset();};
        menu.Items.Add(left);
        shift.ToolTipText="Hold Shift + Alt for detailed comparisons with both checks enabled. Clicking clears the details.";
        var scan=new ToolStripMenuItem("Check inventory on I"){Checked=true,CheckOnClick=true};
        scan.Click+=(s,e)=>{inventoryKey=scan.Checked;Reset();};
        menu.Items.Add(scan);
        var track=new ToolStripMenuItem("Track equipped gear"){Checked=trackEquipped,CheckOnClick=true};
        track.Click+=(s,e)=>{
            if(!track.Checked && profiles.All.Any(b=>b.HasTracked) && !YesNo(
                "Turning off tracking clears automatic readings for every build. Use Pause all item checks to keep them. Turn tracking off?",
                    "Track equipped gear")){
                track.Checked=true;return;
            }
            scan.Enabled=track.Checked;SetTracking(track.Checked);
        };
        menu.Items.Add(track);
        var pause=new ToolStripMenuItem("Pause all item checks"){CheckOnClick=true};
        pause.Click+=(s,e)=>{paused=pause.Checked; Reset();RefreshPob();Status(paused?"Paused":"Waiting for Path of Exile 2");};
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
        var keep=new ToolStripMenuItem("Keep my last 20 reads for testing"){CheckOnClick=true,
            ToolTipText="Saves the screen area each I, Alt or Shift press already read, with where the pointer was and what FrostLens said. On this PC only. The oldest is deleted after 20. Off at every start."};
        var openReads=new ToolStripMenuItem("Open saved reads",null,(s,e)=>OpenReads());
        var deleteReads=new ToolStripMenuItem("Delete saved reads…",null,(s,e)=>DeleteReads());
        keep.Click+=(s,e)=>{
            reads.On=keep.Checked;
            if(keep.Checked && !keptBefore){
                keptBefore=true;
                tray.ShowBalloonTip(5000,"Keeping your last 20 reads","Each press saves the screen area it read to "+reads.Root+" on this PC. Untick to stop.",ToolTipIcon.Info);
            }
        };
        menu.Items.Add(keep);
        menu.Items.Add(openReads);
        menu.Items.Add(deleteReads);
        menu.Opening+=(s,e)=>{
            int count=reads.Count();
            openReads.Visible=deleteReads.Visible=keep.Checked || count>0;
            openReads.Text="Open saved reads   /   "+count+" of "+SavedReads.Keep;
            deleteReads.Enabled=count>0;
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit FrostLens",null,(s,e)=>ExitThread());
        return menu;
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
                using(var owner=Front())
                if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
                string hash=PobSwap.Fingerprint(dialog.FileName);
                profiles.Selected.PobPath=dialog.FileName;
                profiles.Selected.PobRevision=hash;
                RefreshPob();
                Status("PoB linked for "+profiles.Selected.Name);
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
                gear.Apply(build,Equipment.Old(saved,now));applied=true;lastAlt.Visible=false;
                SaveGear();
                ClosePob();
                latest=null;
                MenuBuilds();
                Status(gear.Count+" positions loaded");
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
                Text="FrostLens is independent and has no affiliation with or endorsement from Grinding Gear Games.\r\n\r\nPress I once to open inventory. After a short delay FrostLens checks the ten supported slots on the right. It uses saved stats and flags icon changes. Hidden modifiers require a PoB import or a tooltip. Pressing I in chat or to close inventory can also trigger one local capture. Disable Check inventory on I in the tray to stop it.\r\n\r\nHold Shift over an item to compare two visible English tooltips. Hold Shift + Alt for a detailed comparison with both checks enabled. Adding the second key starts a new comparison if the first check already ran. Release either key or click to clear details. Release both before checking again. Each new hold can read one local screen crop, even if no items are visible. Turn this off in the tray menu. Alt and Shift check visible equipment icons in that same crop. Changed icons flag old stats for review. Hold Alt over the equipped item to refresh it. The left ring is Ring 1 and the right is Ring 2. Shift can remember a marked equipped item outside the ring slots. Turning tracking off restores only unchanged manual and imported references.\r\n\r\nHover an identified item and hold Alt alone. Each hold reads at most one local screen crop, including outside inventory. Keep the pointer still. Release Alt to clear, then hold again for another item. Movement or an eight-second timeout also clears the highlights. Use English and windowed or borderless mode.\r\n\r\nDiamonds mark build priorities. Green means damage, blue defense, purple build priority and yellow situational. Other stats keep their original color. Use the tray menu to toggle the marks or a compact card. A match describes the stat type. Compare actual numbers and your resistance caps before swapping. Click the snowflake to open the gear guide. Import equipped gear from the tray using Path of Building 2, or check one equipped item by holding Alt. Check the numbers and choose Use as my item. For rings, select Ring 1 or Ring 2. Apply changes to save the item for this build on this PC. Press I after a restart to check for changed icons. Use Alt again after a swap, especially when two items look alike. Future checks compare the same stat types, with more details in the guide. The arrow goes from your saved item to the one under the cursor. Shift can refresh the reference on your next comparison.\r\n\r\nThe reference is Fubgun’s Ice Shot Deadeye. Turn on critical hit priority only after your crit swap. Aim for 75% fire, cold and lightning resistance. Check Spirit requirements before changing amulets.\r\n\r\n≈ compares visible values with standard roll ranges. T1 is strongest. A sum uses both damage endpoints. Combined mods, runes or poor text recognition can mislead. Hold Alt in game to verify.\r\n\r\nNo images are stored unless you tick Keep my last 20 reads for testing. Then the screen area each press read stays in your FrostLens folder on this PC, newest 20 only. No clipboard or game input. The Greatbow estimate uses Dec 14 asking prices from Conquerors of Wraeclast for 24 hours. Open comparisons in your browser from the tray to verify.\r\n\r\nItem data from Lailloken / Exile-UI, 9685d011\r\n"+stream.ReadToEnd().Replace("\r","").Replace("\n","\r\n")});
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
    bool keptBefore;
    void KeepRead(Hold requested,Rectangle game,Rectangle crop){
        reading=null;
        if(!reads.On)return;
        var active=profiles.Selected;
        reading=new SavedReads.Read{Gesture=requested,At=DateTime.Now,Game=game.Size,
            Pointer=new Point(anchor.X-game.X,anchor.Y-game.Y),Origin=new Point(crop.X-game.X,crop.Y-game.Y),
            Stamp=BuildInfo.Sha+(BuildInfo.Dirty?"+local":""),Build=active.Custom?0:profiles.All.IndexOf(active)+1};
    }
    void Observe(string field,string value){if(reading!=null)reading.Observe(field,value);}
    void Say(string message){Status(message);Observe("status",message);}
    // Called once per press, after the answer is shown. Hands the crop over
    // instead of copying it; without the tick the crop is freed as before.
    void HandRead(Bitmap shot){
        var read=reading;reading=null;
        if(shot==null)return;
        if(read==null){shot.Dispose();return;}
        read.Observe("pending",SavedReads.Slots(profiles.Selected.Inventory.Pending));
        read.Frame=shot;
        reads.Save(read);
    }
    void OpenReads(){
        try{
            Directory.CreateDirectory(reads.Root);
            Process.Start(new ProcessStartInfo(reads.Root){UseShellExecute=true});
        }catch(Exception){using(var owner=Front())MessageBox.Show(owner,"Windows could not open "+reads.Root+".","FrostLens");}
    }
    void DeleteReads(){
        if(choosing || closing)return;
        int count=reads.Count();
        if(count==0)return;
        choosing=true;Reset();
        try{
            using(var owner=Front())
            if(MessageBox.Show(owner,"Delete the "+count+" saved read"+(count==1?"":"s")+" on this PC?","Delete saved reads",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(reads.DeleteAll()>0)using(var owner=Front())MessageBox.Show(owner,"Some saved reads are in use and were kept. Close the folder and try again.","FrostLens");
        }finally{choosing=false;}
    }
    // A failed check keeps its line for a few seconds so it can be seen.
    long failedUntil;
    void Status(string message){
        if(time.ElapsedMilliseconds<failedUntil)return;
        if(status.Text==message)return;
        status.Text=message;tray.Text=TrayText(message);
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
