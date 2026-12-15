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

class Lens : ApplicationContext {
    readonly Marks marks=new Marks();
    Item latest;
    bool inline=true,details,confirmLeft;
    bool altEnabled=true,shiftEnabled=true,trackEquipped=true,inventoryKey=true,armed;
    Hold current;
    long captureAt;
    const int AltDelayMs=125,ShiftDelayMs=110,DetailDelayMs=165,InventoryDelayMs=200;
    readonly PanelView panel=new PanelView();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Model model=new Model();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=65};
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly ToolStripMenuItem status=new ToolStripMenuItem("Waiting for Path of Exile 2"){Enabled=false};
    bool paused,busy,closing,choosing;
    readonly EventWaitHandle request=new EventWaitHandle(false, EventResetMode.AutoReset,@"Local\FrostLensPicker");
    long previewUntil,expires;
    Point anchor;
    Rectangle holdArea,travel;
    int version;
    bool verify;
    void TraceHover(string state){
        if(!verify || time.Elapsed.TotalMinutes>=10)return;
        try{Console.WriteLine(time.ElapsedMilliseconds+" ms   "+state);}
        catch(IOException){verify=false;}
    }
    Rectangle lastGame;
    static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","profiles.tsv");

    readonly Profiles profiles;
    ToolStripMenuItem builds;
    readonly ToolStripMenuItem lastAlt=new ToolStripMenuItem{Enabled=false,Visible=false};
    readonly ToolStripMenuItem gearStatus=new ToolStripMenuItem{Enabled=false};
    void SaveGear(){
        bool failed=profiles.GearError;
        profiles.SaveGear();
        if(!failed && profiles.GearError)WarnSave();
    }
    void WarnSave(){
        if(tray.Visible)tray.ShowBalloonTip(5000,"Gear not saved","Windows could not update saved gear. Check the FrostLens tray menu.",ToolTipIcon.Warning);
    }
    void ClearPreset(){
        var b=profiles.Selected;
        if(b.Custom)return;
        choosing=true;Reset();
        try{
            if(MessageBox.Show("Remove saved gear and unlink PoB for "+b.Name+"? Other builds and your PoB files will stay unchanged.",
                "Clear saved gear",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            b.ClearGear();lastAlt.Visible=false;
            latest=null;ClosePob();SaveGear();MenuBuilds();
        }finally{choosing=false;}
    }
    void Choose(){
        if(choosing)return;
        choosing=true;Reset();
        using(var picker=new Picker(profiles,model,latest)){
            if(picker.ShowDialog()==DialogResult.OK) SelectBuild(picker.Choice);
            choosing=false;
        }
    }
    void SelectBuild(Build b){
        Reset();profiles.Selected.ConfirmedStats=null;profiles.Selected=b;
        RefreshPob();lastAlt.Visible=false;
        bool failed=profiles.GearError;
        try{profiles.Save();}catch(Exception){MessageBox.Show("The profile is active for this session. Windows could not save it.","FrostLens");}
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
    [STAThread] static void Main(string[] args){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        bool first;
        using(var mutex=new Mutex(true,@"Local\FrostLensIceShot",out first)){
            if(!first){
                if(args.Contains("--check-hover"))return;
                EventWaitHandle other;
                if(EventWaitHandle.TryOpenExisting(@"Local\FrostLensPicker",out other))using(other){other.Set();}
                return;
            }
            try{
                if(!Reader.Ready){MessageBox.Show("English text recognition is unavailable. Install English OCR under Windows language options, then reopen FrostLens.","FrostLens");return;}
                var app=new Lens(args.Contains("--preview"));
                app.verify=args.Contains("--check-hover");
                app.TraceHover("Ready, waiting for foreground game");
                Application.Run(app);
            }catch(Exception ex){MessageBox.Show(ex.Message,"FrostLens could not start");}
        }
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
#if TEST
    public Lens(bool preview,bool test,string testProfile=null){
        profiles=new Profiles(testProfile);
        Game.Mock=test;
    }
    public InventorySummary TestSummary {get;private set;}
    public void TestInventoryKey(bool value){inventoryKey=value;Reset();}
    public Build TestBuild {get{return profiles.Selected;}}
    public bool Reading {get{return busy;}}
    public bool Showing {get;private set;}
    public Item TestItem {get{return latest;}}
    public void TestAltEnabled(bool value){altEnabled=value;Reset();}
    public void TestPause(bool value){paused=value;Reset();}
    public void TestTracking(bool value){SetTracking(value);}
    public void TestShiftEnabled(bool value){shiftEnabled=value;Reset();}
    public void TestExpire(){expires=0;TestTick();}
    public void TestPulse(){Pulse(null,EventArgs.Empty);}
    public void TestTick(){Tick(null,EventArgs.Empty);}
#endif
    public Lens(bool preview){
        profiles=new Profiles(config);
        var menu=new ContextMenuStrip();
        menu.Items.Add("FrostLens   /   Gear highlights").Enabled=false;
        menu.Items.Add(status);
        menu.Items.Add(gearStatus);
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
        var left=new ToolStripMenuItem("My equipped item is on the left in backpack comparisons"){
            CheckOnClick=true,Checked=confirmLeft,
            ToolTipText="Leave off if the tooltips switch sides. This session only. Manual comparisons never save gear."};
        left.Click+=(s,e)=>{confirmLeft=left.Checked;Reset();};
        menu.Items.Add(left);
        shift.ToolTipText="Hold Shift + Alt for detailed comparisons with both checks enabled. Clicking clears the details.";
        var scan=new ToolStripMenuItem("Check inventory on I"){Checked=true,CheckOnClick=true};
        scan.Click+=(s,e)=>{inventoryKey=scan.Checked;Reset();};
        menu.Items.Add(scan);
        var track=new ToolStripMenuItem("Track equipped gear"){Checked=trackEquipped,CheckOnClick=true};
        track.Click+=(s,e)=>{
            if(!track.Checked && profiles.All.Any(b=>b.HasTracked) &&
                MessageBox.Show("Turning off tracking clears automatic readings for every build. Use Pause all item checks to keep them. Turn tracking off?",
                    "Track equipped gear",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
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
            gearStatus.Text=profiles.GearError?"Gear file unavailable  /  Changes are temporary":
                b.SaveProgress+(b.Inventory.Pending.Count>0?"   /   "+b.Inventory.Pending.Count+" to recheck":"");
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
        menu.Items.Add("Exit FrostLens",null,(s,e)=>ExitThread());
        tray.Icon=MakeIcon();tray.Text="FrostLens  •  Alt to check  /  Shift to compare";
        tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Choose();};
        if(profiles.GearError)tray.ShowBalloonTip(5000,"Saved gear unavailable","The original profiles.gear file was kept. Changes are temporary.",ToolTipIcon.Warning);
        else tray.ShowBalloonTip(5000,"FrostLens","I checks inventory icons. Alt reads one item. Shift compares two. Shift + Alt shows details. Each press can capture one screen area, including while typing or closing inventory. Gear saves on this PC for each build. Turn checks off in the tray.",ToolTipIcon.Info);
        timer.Tick+=Pulse;
        timer.Start();
        if(preview)Preview();
    }
    void SetTracking(bool enabled){
        Reset();
        trackEquipped=enabled;lastAlt.Visible=false;
        if(!enabled)foreach(var build in profiles.All)build.ClearTracked();
        SaveGear();
    }
    CancellationTokenSource simulation;
    PobSession pob;
    long retirePob;
    void ClosePob(){
        if(pob!=null){pob.Dispose();pob=null;}
    }
    void RefreshPob(){
        ClosePob();
        var build=profiles.Selected;
        if(paused || build.PobPath==null || build.PobRevision==null)return;
        var session=pob=new PobSession(build.PobPath,build.PobRevision);
        retirePob=time.ElapsedMilliseconds+300000;
        Task.Run(()=>{
            try{session.Warm();}
            catch(Exception){/* A later manual comparison can retry. */}
        });
    }
    void LinkPob(){
        if(choosing || closing)return;
        choosing=true;Reset();
        try{
            using(var dialog=new OpenFileDialog{Title="Link this preset to a saved PoB 2 build",
                Filter="PoB 2 build (*.xml)|*.xml",RestoreDirectory=true}){
                if(dialog.ShowDialog()!=DialogResult.OK)return;
                string hash=PobSwap.Fingerprint(dialog.FileName);
                profiles.Selected.PobPath=dialog.FileName;
                profiles.Selected.PobRevision=hash;
                RefreshPob();
                Status("PoB linked for "+profiles.Selected.Name);
            }
        }catch(Exception){Status("Could not link build");}
        finally{choosing=false;}
    }
    // Only a linked swap needs
    // more time, and a late result must never revive an expired hold.
    internal static long SwapDeadline(long expires,long now,ShiftChecklist check){
        return check.SwapRequest!=null && now<expires?expires+12000:expires;
    }
    void DrawPair(Comparison pair,Rectangle box){
        using(var layer=pair.Render(box.Size))marks.ShowLayer(layer,box.Location);
    }
    // Give an exact repeat one frame to return before painting a pending label.
    // A slower calculation must not block the ordinary verdict.
    internal static async Task<string> FirstFrame(Task<string> answer,Action pending,CancellationToken token){
        if(!answer.IsCompleted)await Task.WhenAny(answer,Task.Delay(16));
        if(!token.IsCancellationRequested && !answer.IsCompleted)pending();
        return await answer;
    }
    async void Simulate(Comparison pair,Build active,Rectangle box,int revision){
        var request=pair.Checklist.SwapRequest;
        if(request==null)return;
        var path=active.PobPath;
        var hash=active.PobRevision;
        if(path==null || hash==null)return;
        if(pob==null || pob.Path!=path || pob.Revision!=hash){
            ClosePob();
            pob=new PobSession(path,hash);
        }
        retirePob=time.ElapsedMilliseconds+300000;
        var session=pob;
        using(var source=new CancellationTokenSource()){
            simulation=source;
            string result="PoB unavailable · Check saved build";
            try{
                var answer=Task.Run(()=>session.Run(request,source.Token));
                result=await FirstFrame(answer,()=>{
                    if(session!=pob || !Valid(revision,Hold.Detail) || active!=profiles.Selected ||
                        path!=active.PobPath || hash!=active.PobRevision)return;
                    try{DrawPair(pair,box);}catch(Exception){Reset();}
                },source.Token);
            }catch(Exception){/* Keep the visible gear comparison on engine failure. */}
            finally{if(simulation==source)simulation=null;}
            if(source.IsCancellationRequested || session!=pob || !Valid(revision,Hold.Detail) ||
                active!=profiles.Selected || path!=active.PobPath || hash!=active.PobRevision)return;
            expires=Math.Min(expires,time.ElapsedMilliseconds+8000);
            pair.Checklist.Simulation=result;
            try{DrawPair(pair,box);}
            catch(Exception){Reset();}
        }
    }
    void ImportGear(int weaponSet){
        if(choosing||closing)return;
        if(profiles.Selected.Custom){
            MessageBox.Show("Select an Ice Shot build to compare equipped items.","FrostLens");
            return;
        }
        choosing=true;Reset();
        try{
            using(var dialog=new OpenFileDialog{
                Title="Choose poe_api_response.json after importing your character in Path of Building 2",
                Filter="Character response (*.json)|*.json",FileName="poe_api_response.json",RestoreDirectory=true}){
                if(dialog.ShowDialog()!=DialogResult.OK)return;
                Equipment gear;
                using(var file=File.OpenRead(dialog.FileName))gear=Equipment.Read(file,model,weaponSet);
                var build=profiles.Selected;
                if(MessageBox.Show(gear.Preview(build),"FrostLens   /   Check your gear",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                gear.Apply(build);lastAlt.Visible=false;
                SaveGear();
                ClosePob();
                latest=null;
                MenuBuilds();
                Status(gear.Count+" positions loaded");
            }
        }catch(Exception){
            MessageBox.Show("No gear changed. In Path of Building 2, import your character’s items, then choose the new poe_api_response.json. A character list or build XML won’t work.","FrostLens");
        }finally{choosing=false;}
    }
    void OpenLink(string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception){MessageBox.Show("The default browser could not open the link.","FrostLens");}
    }
    void Guide(){
        using(var f=new Form{Text="FrostLens   /   Gear highlights",StartPosition=FormStartPosition.CenterScreen,Width=630,Height=580})
        using(var stream=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("license"))){
            f.Controls.Add(new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,
                Font=new Font("Segoe UI",11),BackColor=Color.FromArgb(18,29,42),ForeColor=Color.AliceBlue,
                Text="FrostLens is independent and has no affiliation with or endorsement from Grinding Gear Games.\r\n\r\nPress I once to open inventory. After a short delay FrostLens checks the ten supported slots on the right. It uses saved stats and flags icon changes. Hidden modifiers require a PoB import or a tooltip. Pressing I in chat or to close inventory can also trigger one local capture. Disable Check inventory on I in the tray to stop it.\r\n\r\nHold Shift over an item to compare two visible English tooltips. Hold Shift + Alt for a detailed comparison with both checks enabled. Adding the second key starts a new comparison if the first check already ran. Release either key or click to clear details. Release both before checking again. Each new hold can read one local screen crop, even if no items are visible. Turn this off in the tray menu. Alt and Shift check visible equipment icons in that same crop. Changed icons flag old stats for review. Hold Alt over the equipped item to refresh it. The left ring is Ring 1 and the right is Ring 2. Shift can remember a marked equipped item outside the ring slots. Turning tracking off restores only unchanged manual and imported references.\r\n\r\nHover an identified item and hold Alt alone. Each hold reads at most one local screen crop, including outside inventory. Keep the pointer still. Release Alt to clear, then hold again for another item. Movement or an eight-second timeout also clears the highlights. Use English and windowed or borderless mode.\r\n\r\nDiamonds mark build priorities. Green means damage, blue defense, purple build priority and yellow situational. Other stats keep their original color. Use the tray menu to toggle the marks or a compact card. A match describes the stat type. Compare actual numbers and your resistance caps before swapping. Click the snowflake to open the gear guide. Import equipped gear from the tray using Path of Building 2, or check one equipped item by holding Alt. Check the numbers and choose Use as my item. For rings, select Ring 1 or Ring 2. Apply changes to save the item for this build on this PC. Press I after a restart to check for changed icons. Use Alt again after a swap, especially when two items look alike. Future checks compare the same stat types, with more details in the guide. The arrow goes from your saved item to the one under the cursor. Shift can refresh the reference on your next comparison.\r\n\r\nThe reference is Fubgun’s Ice Shot Deadeye. Turn on critical hit priority only after your crit swap. Aim for 75% fire, cold and lightning resistance. Check Spirit requirements before changing amulets.\r\n\r\n≈ compares visible values with standard roll ranges. T1 is strongest. A sum uses both damage endpoints. Combined mods, runes or poor text recognition can mislead. Hold Alt in game to verify.\r\n\r\nNo images are stored. No clipboard or game input. The Greatbow estimate uses Dec 14 asking prices from Conquerors of Wraeclast for 24 hours. Open comparisons in your browser from the tray to verify.\r\n\r\nItem data from Lailloken / Exile-UI, 9685d011\r\n"+stream.ReadToEnd().Replace("\r","").Replace("\n","\r\n")});
            f.ShowDialog();
        }
    }
    void Status(string message){
        if(status.Text==message)return;
        status.Text=message;tray.Text=TrayText(message);
    }
    // A long tooltip must never tear down the overlay after a successful read.
    internal static string TrayText(string message){
        string text="FrostLens • "+message;
        return text.Length<=63?text:text.Substring(0,char.IsHighSurrogate(text[61])?61:62)+"…";
    }
    void HideAll(){
#if TEST
        Showing=false;TestSummary=null;
#endif
        marks.Hide();panel.Hide();
    }
    void Reset(){holdArea=Rectangle.Empty;version++;if(simulation!=null)simulation.Cancel();captureAt=0;armed=false;current=Hold.None;previewUntil=0;HideAll();expires=0;}
    void Preview(){
        Reset();
        previewUntil=time.ElapsedMilliseconds+12000;
        var demo=model.Read(new[]{"Frost Stride","Bound Boots","Boots","Evasion Rating: 279","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity","20% increased Spell Damage"},profiles.Selected);
        panel.Present(demo,Screen.FromPoint(Game.Mouse).WorkingArea,Rectangle.Empty,Game.Mouse,true,profiles.Selected);
    }
    public static async Task<Item> WornRead(Bitmap screen,Rectangle card,Model model,Build build,Item first){
        if(first==null || first.State!="Check reading" || !first.ExactBase)return first;
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb)){
            var gaps=first.Stats.Where(s=>s.Detail=="value unclear").ToArray();
            var rows=await Reader.Advanced(roi,gaps).ConfigureAwait(false);
            var next=model.Read(rows,build);
            return CompleteRetry(first,next)?next:first;
        }
    }
    // Re-read only a failed, previously saved slot, from the same capture.
    // A few pixels of padding can change how Windows groups words. Accept a
    // whole independent reading only if it agrees with every stored value.
    public static async Task<Item> WornSlot(Bitmap screen,Rectangle card,Model model,Build build,Item first,string slot){
        var item=await WornRead(screen,card,model,build,first).ConfigureAwait(false);
        var prior=build.AtPosition(slot);
        if(prior==null || !prior.MissingFrom(item))return item;
        int pad=Math.Max(2,screen.Height/400);
        foreach(int shift in new[]{pad,-pad}){
            var bounds=card;
            bounds.Offset(shift,0);
            bounds.Intersect(new Rectangle(Point.Empty,screen.Size));
            if(bounds.Width<=0)continue;
            var retry=await Read(screen,bounds,model,build).ConfigureAwait(false);
            if(retry==null || retry.Slot!=item.Slot)continue;
            retry=await WornRead(screen,bounds,model,build,retry).ConfigureAwait(false);
            if(!prior.RecoveredBy(retry) || !RequirementsAgree(item.Needs,retry.Needs,prior.Needs))continue;
            int dx=bounds.X-card.X;
            foreach(var row in retry.Stats)row.Box.Offset(dx,0);
            for(int i=0;i<retry.TextBoxes.Length;i++)retry.TextBoxes[i].Offset(dx,0);
            retry.BaseBox.Offset(dx,0);
            retry.TitleBox.Offset(dx,0);
            return retry;
        }
        return item;
    }
    internal static bool RequirementsAgree(Requirements first,Requirements retry,Requirements saved){
        if(first==null)return saved==null || retry!=null && retry.Summary==saved.Summary;
        if(retry==null)return false;
        if(retry.Summary==first.Summary)return true;
        return first.Summary=="unclear" && saved!=null && retry.Summary==saved.Summary;
    }
    static bool PercentageRow(Stat stat){
        return System.Text.RegularExpressions.Regex.IsMatch(stat.Text,@"(?i)^(?:increased |reduced |to critical (?:hit chance|damage bonus)|to (?:fire|cold|lightning|chaos|all elemental) resistance)");
    }
    public static bool CompleteRetry(Item first,Item next){
        if(first==null || next==null || !first.ExactBase || !next.ExactBase ||
            next.Name!=first.Name || next.Base!=first.Base || next.Slot!=first.Slot ||
            !first.Properties.SequenceEqual(next.Properties) ||
            (first.Needs==null?"":first.Needs.Summary)!=(next.Needs==null?"":next.Needs.Summary) ||
            next.State=="Check reading" || next.Stats.Count!=first.Stats.Count)return false;
        // Accept only a numeric prefix on the same line. A range that failed
        // validation in Model still has parentheses and cannot qualify here.
        for(int i=0;i<first.Stats.Count;i++){
            var prior=first.Stats[i];
            var after=next.Stats[i];
            if(after.Text==prior.Text)continue;
            if(prior.Detail!="value unclear" || !after.Text.EndsWith(" "+prior.Text,StringComparison.OrdinalIgnoreCase) ||
                !prior.Box.IsEmpty && !prior.Box.IntersectsWith(after.Box))return false;
            string prefix=after.Text.Substring(0,after.Text.Length-prior.Text.Length-1);
            if(!System.Text.RegularExpressions.Regex.IsMatch(prefix,PercentageRow(prior)?
                @"^\+?[0-9]{1,3}(?:[.,][0-9]{1,2})?%$":@"^\+?[1-9][0-9]{0,3}$"))return false;
        }
        return true;
    }
    public static async Task<Item> Read(Bitmap screen,Rectangle card,Model model,Build build){
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb)){
            var lines=await Reader.Scan(roi).ConfigureAwait(false);
            return model.Read(lines,build);
        }
    }
    // Sample taps more frequently while the game is active. Keep the usual
    // foreground checks at their prior cadence unless the gesture changes.
    bool FastPoll {get{return (inventoryKey && trackEquipped) || altEnabled || shiftEnabled;}}
    long nextTick;
    Hold lastGesture;
    void Pulse(object sender,EventArgs e){
        bool watch=!lastGame.IsEmpty && !paused && !choosing && FastPoll;
        var gesture=watch?Game.Inspection:Hold.None;
        bool due=captureAt!=0 && !busy && time.ElapsedMilliseconds>=captureAt;
        if(!due && time.ElapsedMilliseconds<nextTick && gesture==lastGesture)return;
        lastGesture=gesture;
        Tick(sender,e);
        nextTick=time.ElapsedMilliseconds+60;
        timer.Interval=!lastGame.IsEmpty && FastPoll?15:65;
    }
    void Tick(object sender,EventArgs e){
        if(closing||choosing)return;
        if(pob!=null && simulation==null && time.ElapsedMilliseconds>=retirePob)ClosePob();
#if TEST
        if(!Game.Mock)
#endif
        if(request.WaitOne(0)){Choose();return;}
        if(previewUntil>time.ElapsedMilliseconds)return;
        if(previewUntil!=0)Reset();
        Rectangle game=Rectangle.Empty;
        bool active=false;
        try{active=!paused && Game.Active(out game);}
        catch(ArgumentException){}
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception){}
        if(!active){
            if(!lastGame.IsEmpty){Reset();lastGame=Rectangle.Empty;}
            Status(paused?"Paused":"Waiting for Path of Exile 2");return;
        }
        if(game!=lastGame){Reset();lastGame=game;}
        var down=Game.Inspection;
        if(current==Hold.Inventory){
            // A tap is enough. Releasing I arms the next gesture without
            // dismissing the scan or tying it to the original pointer.
            bool next=armed && down!=Hold.None;
            if(!next && (down==Hold.Inventory || down==Hold.None) && Still(game)){
                if(down==Hold.None)armed=true;
                CaptureOnce();
                return;
            }
            Reset();
            armed=next;
        }
        // Adding the second modifier is a fresh press. Cancel the pending
        // single-key read or invalidate its result before starting the pair.
        if(down==Hold.Detail && (current==Hold.Shift || current==Hold.Alt) && Still(game)){
            Reset();
            armed=true;
        }
        if(current!=Hold.None && (down!=current || !Still(game)))Reset();
        // A neutral sample in the foreground is required after every hold,
        // cancelled read, focus change or chord. A held key never rearms.
        if(down==Hold.None){
            armed=true;
            if(altEnabled && profiles.Selected.Inventory.Pending.Count>0){
                Status(profiles.Selected.Inventory.Reminder());
                return;
            }
            Status(altEnabled?(shiftEnabled?"Alt to check  /  Shift to compare":"Hold Alt to check gear"):
                shiftEnabled?"Hold Shift to compare":trackEquipped && inventoryKey && !profiles.Selected.Custom?"I to check inventory":"Item checks off");
            return;
        }
        if(armed){
            armed=false;
            if(down==Hold.Blocked || (down==Hold.Alt && !altEnabled) || (down==Hold.Shift && !shiftEnabled))return;
            if(down==Hold.Detail && (!altEnabled || !shiftEnabled))return;
            if(down==Hold.Inventory && (!trackEquipped || !inventoryKey || profiles.Selected.Custom))return;
            current=down;
            anchor=Game.Mouse;
            travel=new Rectangle(anchor,new Size(1,1));
            if(down!=Hold.Inventory){
                holdArea=Inventory.AltArea(game.Size,new Point(anchor.X-game.X,anchor.Y-game.Y));
                if(!holdArea.IsEmpty)holdArea.Offset(game.Location);
            }
            captureAt=time.ElapsedMilliseconds+(down==Hold.Inventory?InventoryDelayMs:down==Hold.Alt?AltDelayMs:down==Hold.Detail?DetailDelayMs:ShiftDelayMs);
            expires=captureAt+(down==Hold.Inventory?3000:8000);
        }
        CaptureOnce();
    }
    void CaptureOnce(){
        if(captureAt!=0 && time.ElapsedMilliseconds>=captureAt && !busy){
            // Consume the request before capture. Even an empty crop or OCR error
            // must wait for a new manual press.
            captureAt=0;
            Scan(current);
        }
    }
    bool Still(Rectangle game){
        if(game!=lastGame || time.ElapsedMilliseconds>=expires)return false;
        if(current==Hold.Inventory)return true;
        var mouse=Game.Mouse;
        // A provisional highlight can shrink after OCR. Returning to the
        // first cell cannot undo a sampled move outside the confirmed item.
        travel=Rectangle.Union(travel,new Rectangle(mouse,new Size(1,1)));
        return (holdArea.IsEmpty?new Rectangle(anchor.X-6,anchor.Y-6,13,13):holdArea).Contains(travel);
    }
    bool Valid(int revision,Hold requested){
        Rectangle game;
        if(closing || revision!=version || current!=requested || !Game.Active(out game) || !Still(game))return false;
        var down=Game.Inspection;
        if(requested==Hold.Inventory)return down==Hold.None || (down==Hold.Inventory && !armed);
        return down==requested;
    }
    void SetHoldArea(Bitmap frame,Point pos,Rectangle crop,bool shift,bool panel,string slot=null){
        holdArea=Rectangle.Empty;
        if(shift && crop.Left==lastGame.Left && pos.X<frame.Height*.62)
            holdArea=Inventory.StashArea(frame,pos,slot);
        else if(panel || shift && crop.Right==lastGame.Right){
            holdArea=Inventory.AltArea(frame.Size,pos,frame,slot);
            // A pair of tooltips can cover the inventory heading. In that case
            // require a complete highlighted group, never a guessed grid cell.
            if(!panel && holdArea==Inventory.AltArea(frame.Size,pos))holdArea=Rectangle.Empty;
        }
        if(!holdArea.IsEmpty)holdArea.Offset(crop.Location);
    }
    void CheckWorn(Build build,string slot,string hovered,Item item){
        if(slot==null || !trackEquipped || build.Custom)return;
        string label=Inventory.Label(slot);
        string title="Not saved",detail;
        if(item==null)detail="Hold Alt until the tooltip appears.";
        else if(hovered!=slot)detail="Slot unclear. Reopen with I, retry Alt.";
        else if((slot=="rings2"?"rings":slot)!=item.Slot || !model.KnownBase(item.Base,item.Slot))
            detail="Item type unclear. Retry Alt.";
        else if(!build.Inspect(slot,item))detail="Rolls unclear. Check the worn item.";
        else{
            SaveGear();
            var saved=build.AtPosition(slot);
            if(profiles.GearError)detail="File unavailable. Temporary only.";
            else{
                item.SaveConfirmed=!saved.Partial;
                title=saved.Partial?"Partial":"Saved "+build.CompleteCount+"/10";
                detail=saved.Partial?saved.RecheckReason(item):
                    slot=="rings" || slot=="rings2"?label+" saved for this build.":
                    item.ReadyToCompare?"Hold Shift over the spare to compare.":"Saved for this build.";
            }
        }
        if(item!=null){
            item.SaveTitle=title;item.SaveDetail=detail;
            if(profiles.GearError){item.Focus="Temporary only";item.Why="Windows could not save gear.";}
        }
        lastAlt.Text="Last Alt   /   "+label+"   /   "+title+"   /   "+detail;
        lastAlt.Visible=true;
        TraceHover("Alt "+slot+" "+title+" "+detail);
    }
    async void Scan(Hold requested){
        if(closing||choosing||busy||paused||previewUntil!=0)return;
        int revision=version;
        try{
            var game=lastGame;
            if(!holdArea.IsEmpty){
                var point=Game.Mouse;
                if(!holdArea.Contains(point)){Reset();return;}
                anchor=point;
            }
            var crop=requested==Hold.Inventory?Inventory.Crop(game):Detect.Crop(game,anchor,requested==Hold.Shift || requested==Hold.Detail);
            if(!Valid(revision,requested)){Reset();return;}
            busy=true;
            using(var b=Game.Take(crop)){
                var pos=new Point(anchor.X-crop.X,anchor.Y-crop.Y);
                var active=profiles.Selected;
                var build=active.Snapshot();
                if(requested==Hold.Shift || requested==Hold.Detail)active.ConfirmedStats=null;
                if(requested==Hold.Inventory){
                    int count=await Task.Run(()=>build.Inventory.ScanPanel(b));
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    if(count<0){TraceHover("Inventory not visible");Status("Inventory not visible");return;}
                    build.FilterChanges();
                    active.Inventory=build.Inventory;
                    var summary=new InventorySummary(count,active);
                    var bounds=summary.Place(game);
                    TraceHover("Inventory slots="+count+" saved="+summary.Saved+" pending="+active.Inventory.Pending.Count);
                    Status(count+"/10 slots checked");
#if TEST
                    if(Game.Mock){TestSummary=summary;Showing=!bounds.IsEmpty;return;}
#endif
                    if(!bounds.IsEmpty)using(var layer=summary.Render(bounds.Size))marks.ShowLayer(layer,bounds.Location);
                    return;
                }
                bool detailed=requested==Hold.Detail;
                bool shift=requested==Hold.Shift || detailed;
                var rc=shift?Rectangle.Empty:Detect.Single(b,pos,game.Height);
                bool hasPanel=crop.Right==game.Right && (Inventory.PanelEdges(b) || (!shift && (Inventory.DimTitle(b,rc,pos) || build.Inventory.KnownPanel(b,rc,pos))));
                bool inventory=trackEquipped && !active.Custom && crop.Right==game.Right && (shift || hasPanel);
                // Use the selected cells while OCR runs, then check their dimensions
                // against the slot from this same frame before publishing any result.
                SetHoldArea(b,pos,crop,shift,hasPanel);
                string hovered=null;
                Fragment[] rows=null;
                if(inventory && !shift && !rc.IsEmpty){
                    // Work on independent bitmaps. Filter changed references
                    // before comparing the recognized rows with saved stats.
                    using(var roi=b.Clone(rc,PixelFormat.Format32bppArgb)){
                        var icons=Task.Run(()=>build.Inventory.Read(b,pos,rc,false));
                        var text=Task.Run(()=>Reader.Scan(roi));
                        await Task.WhenAll(icons,text);
                        if(!Valid(revision,requested) || active!=profiles.Selected)return;
                        hovered=icons.Result;
                        rows=text.Result;
                    }
                    build.FilterChanges();
                }else if(inventory){
                    hovered=await Task.Run(()=>build.Inventory.Read(b,pos,rc,shift));
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    build.FilterChanges();
                }
                if(shift){
                    var canInspect=altEnabled && trackEquipped;
                    bool manual=confirmLeft && crop.Right==game.Right;
                    var comparison=await Task.Run(()=>Comparison.Read(b,pos,model,build,canInspect,detailed,manual));
                    if(revision!=version)return;
                    if(comparison!=null)SetHoldArea(b,pos,crop,true,hasPanel,comparison.Slot);
                    if(!Valid(revision,requested) || active!=profiles.Selected)return;
                    // A Shift crop without inventory must not reuse an observation from a prior gesture.
                    if(trackEquipped)active.Inventory=build.Inventory;
                    if(comparison==null){Status("Need two readable items of the same type");return;}
                    if(trackEquipped)comparison.TrackEquipped(active);
                    var box=comparison.Place(b,pos);
                    if(box.IsEmpty){Status("No space for comparison");return;}
                    if(detailed)expires=SwapDeadline(expires,time.ElapsedMilliseconds,comparison.Checklist);
#if TEST
                    if(Game.Mock){Showing=true;return;}
#endif
                    box.Offset(crop.Location);
                    if(detailed && comparison.Checklist.SwapRequest!=null && active.PobRevision!=null)
                        Simulate(comparison,active,box,revision);
                    else DrawPair(comparison,box);
                    Status(detailed?"Release Shift or Alt to clear":"Release Shift to clear");
                    return;
                }
                Item item=null;
                if(!rc.IsEmpty){
                    if(rows==null)item=await Task.Run(()=>Read(b,rc,model,build));
                    else item=await Task.Run(()=>model.Read(rows,build));
                }
                if(hovered!=null && item!=null && (hovered=="rings2"?"rings":hovered)==item.Slot)
                    item=await WornSlot(b,rc,model,build,item,hovered);
                if(revision!=version)return;
                if(hasPanel && item!=null)SetHoldArea(b,pos,crop,false,true,item.Slot);
                if(!Valid(revision,requested) || active!=profiles.Selected)return;
                if(inventory)active.Inventory=build.Inventory;
                if(crop.Right==game.Right)CheckWorn(active,Inventory.AtSlot(b.Size,pos),hovered,item);
                if(item==null){Status("No readable gear");return;}
                latest=item;
#if TEST
                if(Game.Mock){Showing=true;return;}
#endif
                using(var original=b.Clone(rc,PixelFormat.Format32bppArgb)){
                    rc.Offset(crop.Location);
                    if(details||!inline)panel.Present(item,game,Rectangle.Inflate(rc,game.Height/35,0),anchor,false,active);
                    if(inline){
                        var clear=Legend.FreeSpace(b,crop);
                        var reserved=panel.Visible?panel.Bounds:Rectangle.Empty;
                        marks.Present(item,original,rc,game,anchor,active,r=>!reserved.IntersectsWith(r)&&clear(r),
                            StatGuide.Scenery(b,crop,game,rc,anchor,reserved));
                    }
                }
                TraceHover("Read "+item.Slot+" rows="+item.Stats.Count+" shared="+item.Changes.Length);
                Status(item.State+" • "+item.Matched+" matches");
            }
        }catch(Exception ex){
            if(!closing && revision==version){Reset();TraceHover(ex.GetType().Name);Status("Check failed");}
        }finally{if(!closing)SaveGear();busy=false;}
    }
    protected override void ExitThreadCore(){
        closing=true;profiles.SaveGear();version++;if(simulation!=null)simulation.Cancel();ClosePob();timer.Stop();timer.Dispose();marks.Dispose();panel.Dispose();request.Dispose();
        tray.Visible=false;tray.Icon.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
        base.ExitThreadCore();
    }
}
