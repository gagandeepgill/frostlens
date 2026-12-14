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
    bool inline=true,details;
    bool shown,comparing,shiftEnabled=true,shiftArmed;
    long compareAt;
    ScanKey key;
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
    int version;
    bool verify;
    void TraceHover(string state){
        if(!verify || time.Elapsed.TotalMinutes>=10)return;
        try{Console.WriteLine(time.ElapsedMilliseconds+" ms   "+state);}
        catch(IOException){verify=false;}
    }
    Rectangle lastGame;
    static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrostLens","profiles.tsv");

    readonly Profiles profiles=new Profiles(config);
    ToolStripMenuItem builds;
    void Choose(){
        if(choosing)return;
        choosing=true;Reset();
        if(key!=null)key.Enable(false);
        using(var picker=new Picker(profiles,model,latest)){
            if(picker.ShowDialog()==DialogResult.OK) SelectBuild(picker.Choice);
            choosing=false;
        }
    }
    void SelectBuild(Build b){
        Reset();profiles.Selected=b;
        try{profiles.Save();}catch(Exception){MessageBox.Show("The profile is active for this session. Windows could not save it.","FrostLens");}
        MenuBuilds();
    }
    void MenuBuilds(){
        builds.Text="Switch build    /    "+profiles.Selected.Name;
        builds.DropDownItems.Clear();
        foreach(var b in profiles.All){
            var li=new ToolStripMenuItem(b.Name){Checked=b==profiles.Selected};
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
    public Lens(bool preview,bool test){
        Game.Mock=test;
    }
    public bool Reading {get{return busy;}}
    public bool Showing {get{return shown;}}
    public void TestPress(){Scan(false);}
    public void TestShiftEnabled(bool value){shiftEnabled=value;Reset();}
    public void TestExpire(){expires=0;TestTick();}
    public void TestTick(){Tick(null,EventArgs.Empty);}
#endif
    public Lens(bool preview){
        var menu=new ContextMenuStrip();
        menu.Items.Add("FrostLens   /   Gear highlights").Enabled=false;
        menu.Items.Add(status);
        menu.Items.Add("Import equipped gear from PoB 2…",null,(s,e)=>ImportGear());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Show sample for 12 seconds",null,(s,e)=>Preview());
        var shift=new ToolStripMenuItem("Compare visible items on Shift"){Checked=true,CheckOnClick=true};
        shift.Click+=(s,e)=>{shiftEnabled=shift.Checked;Reset();};
        menu.Items.Add(shift);
        var pause=new ToolStripMenuItem("Pause all item checks"){CheckOnClick=true};
        pause.Click+=(s,e)=>{paused=pause.Checked; Reset();Status(paused?"Paused":"Waiting for Path of Exile 2");};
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
        tray.Icon=MakeIcon();tray.Text="FrostLens  •  Shift compare  /  Ctrl+F8 item check";
        tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Choose();};
        key=new ScanKey(()=>Scan(false));
        tray.ShowBalloonTip(5000,"FrostLens","Hold Shift over gear to compare both tooltips in one local screen read. Disable Shift in the tray menu.",ToolTipIcon.Info);
        timer.Tick+=Tick;
        timer.Start();
        if(preview)Preview();
    }
    void ImportGear(){
        if(choosing||closing)return;
        if(profiles.Selected.Custom){
            MessageBox.Show("Select an Ice Shot build to compare equipped items.","FrostLens");
            return;
        }
        choosing=true;Reset();
        if(key!=null)key.Enable(false);
        try{
            using(var dialog=new OpenFileDialog{
                Title="Choose poe_api_response.json after importing your character in Path of Building 2",
                Filter="Character response (*.json)|*.json",FileName="poe_api_response.json",RestoreDirectory=true}){
                if(dialog.ShowDialog()!=DialogResult.OK)return;
                Equipment gear;
                using(var file=File.OpenRead(dialog.FileName))gear=Equipment.Read(file,model);
                var build=profiles.Selected;
                if(MessageBox.Show(gear.Preview(build),"FrostLens   /   Check your gear",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                gear.Apply(build);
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
                Text="Hold Shift over an item to compare two visible English tooltips. Release Shift to clear. Each new hold reads one local screen crop, even if no items are visible. Turn this off in the tray menu. Left and right refer to screen position when the equipped label is missing.\r\n\r\nHover an identified item and press Ctrl+F8 once. Each press takes one local screen crop. Hold still while reading. Moving away or waiting eight seconds clears the highlights. Use English and windowed or borderless mode.\r\n\r\nDiamonds mark build priorities. Green means damage, blue defense, purple build priority and yellow situational. Other stats keep their original color. Use the tray menu to toggle the marks or a compact card. A match describes the stat type. Compare actual numbers and your resistance caps before swapping. Click the snowflake to open the gear guide. Import equipped gear from the tray using Path of Building 2, or check one equipped item with Ctrl+F8. Check the numbers and choose Use as my item. For rings, select Ring 1 or Ring 2. Apply changes to remember the item for this build until exit. Future checks compare the same stat types, with more details in the guide. The arrow goes from your saved item to the one under the cursor. Clear the reference after changing gear.\r\n\r\nThe reference is Fubgun’s Ice Shot Deadeye. Turn on critical hit priority only after your crit swap. Aim for 75% fire, cold and lightning resistance. Check Spirit requirements before changing amulets.\r\n\r\n≈ compares visible values with standard roll ranges. T1 is strongest. A sum uses both damage endpoints. Combined mods, runes or poor text recognition can mislead. Hold Alt in game to verify.\r\n\r\nNo images are stored. No clipboard or game input. The Greatbow estimate uses Dec 14 asking prices from Conquerors of Wraeclast for 24 hours. Open comparisons in your browser from the tray to verify.\r\n\r\nItem data from Lailloken / Exile-UI, 9685d011\r\n"+stream.ReadToEnd().Replace("\r","").Replace("\n","\r\n")});
            f.ShowDialog();
        }
    }
    void Status(string message){
        if(status.Text==message)return;
        status.Text=message;tray.Text="FrostLens • "+message;
    }
    void HideAll(){shown=false;marks.Hide();panel.Hide();}
    void Reset(){version++;compareAt=0;shiftArmed=false;comparing=false;previewUntil=0;HideAll();expires=0;}
    void Preview(){
        Reset();
        if(key!=null)key.Enable(false);
        previewUntil=time.ElapsedMilliseconds+12000;
        var demo=model.Read(new[]{"Frost Stride","Bound Boots","Boots","Evasion Rating: 279","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity","20% increased Spell Damage"},profiles.Selected);
        panel.Present(demo,Screen.FromPoint(Game.Mouse).WorkingArea,Rectangle.Empty,Game.Mouse,true,profiles.Selected);
    }
    public static async Task<Item> Read(Bitmap screen,Rectangle card,Model model,Build build){
        using(var roi=screen.Clone(card,PixelFormat.Format32bppArgb)){
            var lines=await Reader.Scan(roi).ConfigureAwait(false);
            return model.Read(lines,build);
        }
    }
    void Tick(object sender,EventArgs e){
        if(closing||choosing)return;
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
            if(key!=null)key.Enable(false);
            if(!lastGame.IsEmpty){Reset();lastGame=Rectangle.Empty;}
            Status(paused?"Paused":"Waiting for Path of Exile 2");return;
        }
        if(game!=lastGame){Reset();lastGame=game;}
        bool hotkey=key==null||key.Enable(true);
        if((busy||shown||comparing) && !Still(game))Reset();
        // Leave Shift with the game. Require a release while focused before
        // accepting another press, including after movement or cancellation.
        if(shiftEnabled){
            if(!Game.ShiftHeld)shiftArmed=true;
            else if(shiftArmed){
                Reset();
                comparing=true;
                anchor=Game.Mouse;
                compareAt=time.ElapsedMilliseconds+110;
                expires=compareAt+8000;
            }else if(compareAt!=0 && time.ElapsedMilliseconds>=compareAt && !busy){
                compareAt=0;
                Scan(true);
            }
        }
        if(!busy&&!shown && !comparing)Status(!hotkey?"Ctrl+F8 unavailable":
            shiftEnabled?"Shift to compare  /  Ctrl+F8 to check":"Hover gear and press Ctrl+F8");
    }
    bool Still(Rectangle game){
        var mouse=Game.Mouse;
        return (!comparing||Game.ShiftHeld) && game==lastGame && time.ElapsedMilliseconds<expires &&
            Math.Abs(mouse.X-anchor.X)<=6 && Math.Abs(mouse.Y-anchor.Y)<=6;
    }
    async void Scan(bool pair){
        if(closing||choosing||busy||paused||previewUntil!=0)return;
        try{
            Rectangle game;
            if(!Game.Active(out game)||game!=lastGame)return;
            if(!pair){
                Reset();
                anchor=Game.Mouse;
                expires=time.ElapsedMilliseconds+8000;
            }
            int revision=version;
            var crop=Detect.Crop(game,anchor);
            if(!Game.Active(out game)||!Still(game))return;
            busy=true;
            using(var b=Game.Take(crop)){
                var pos=new Point(anchor.X-crop.X,anchor.Y-crop.Y);
                if(pair){
                    var build=profiles.Selected;
                    var comparison=await Task.Run(()=>Comparison.Read(b,pos,model,build));
                    if(closing||revision!=version||!Game.Active(out game)||!Still(game))return;
                    if(comparison==null){Status("Need two readable items of the same type");return;}
                    var box=comparison.Place(b,pos);
                    if(box.IsEmpty){Status("No space for comparison");return;}
                    shown=true;
#if TEST
                    if(Game.Mock)return;
#endif
                    box.Offset(crop.Location);
                    using(var layer=comparison.Render(box.Size))marks.ShowLayer(layer,box.Location);
                    Status("Release Shift to clear");
                    return;
                }
                var rc=Detect.Find(b,pos,game.Height);
                if(rc.IsEmpty){Status("No tooltip found");return;}
                var selected=profiles.Selected;
                Item item=await Task.Run(()=>Read(b,rc,model,selected));
                if(closing||revision!=version||!Game.Active(out game)||!Still(game))return;
                if(item==null){Status("No readable gear");return;}
                latest=item;shown=true;
#if TEST
                if(Game.Mock)return;
#endif
                using(var original=b.Clone(rc,PixelFormat.Format32bppArgb)){
                    rc.Offset(crop.Location);
                    if(inline)marks.Present(item,original,rc,game,anchor,selected,Legend.FreeSpace(b,crop));
                    if(details||!inline)panel.Present(item,game,Rectangle.Inflate(rc,game.Height/35,0),anchor,false,selected);
                }
                TraceHover("Read "+item.Slot+" rows="+item.Stats.Count+" shared="+item.Changes.Length);
                Status(item.State+" • "+item.Matched+" matches");
            }
        }catch(Exception ex){
            if(!closing){Reset();TraceHover(ex.GetType().Name);Status("Check failed");}
        }finally{busy=false;}
    }
    protected override void ExitThreadCore(){
        closing=true;version++;key.Dispose();timer.Stop();timer.Dispose();marks.Dispose();panel.Dispose();request.Dispose();
        tray.Visible=false;tray.Icon.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
        base.ExitThreadCore();
    }
}

// Register only while the game is foreground. MOD_NOREPEAT prevents held-key scans.
sealed class ScanKey:NativeWindow,IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    const int Id=1,Hotkey=0x0312;
    const uint ControlNoRepeat=0x0002|0x4000;
    readonly Action press;
    bool enabled;
    public ScanKey(Action press){
        this.press=press;
        CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
    }
    public bool Enable(bool value){
        if(value!=enabled){
            if(value)enabled=RegisterHotKey(Handle,Id,ControlNoRepeat,(uint)Keys.F8);
            else{UnregisterHotKey(Handle,Id);enabled=false;}
        }
        return enabled;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==Hotkey && m.WParam.ToInt32()==Id){
            if(enabled)press();
            return;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){Enable(false);DestroyHandle();}
}
