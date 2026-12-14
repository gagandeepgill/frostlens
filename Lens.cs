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
    HoverStamp stamp;
    readonly PanelView panel=new PanelView();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Model model=new Model();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=65};
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly ToolStripMenuItem status=new ToolStripMenuItem("Waiting for Path of Exile 2"){Enabled=false};
    bool paused,busy,closing,choosing;
    readonly EventWaitHandle request=new EventWaitHandle(false, EventResetMode.AutoReset,@"Local\FrostLensPicker");
    long previewUntil,nextScan;
    Point anchor;
    int version;
    bool verify;
    int stableSamples;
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
    public bool MarksShowing {get{return marks.Visible;}}
    public bool Reading {get{return busy;}}
    public HoverStamp VisibleStamp {get{return stamp;}}
    public void TestTick(){Tick(null,EventArgs.Empty);}
#endif
    public Lens(bool preview){
        var menu=new ContextMenuStrip();
        menu.Items.Add("FrostLens   /   Gear highlights").Enabled=false;
        menu.Items.Add(status);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Show sample for 12 seconds",null,(s,e)=>Preview());
        var pause=new ToolStripMenuItem("Pause hover reading"){CheckOnClick=true};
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
        tray.Icon=MakeIcon();tray.Text="FrostLens  •  Hover reader";
        tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Choose();};
        timer.Tick+=Tick;
        timer.Start();
        if(preview)Preview();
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
                Text="Hover an identified item in your inventory or stash. Move freely over the same item. Highlights stay while the same tooltip is visible and clear on focus loss. Use English and windowed or borderless mode.\r\n\r\nDiamonds mark build priorities. Green means damage, blue defense, purple build priority and yellow situational. Other stats keep their original color. Use the tray menu to toggle the marks or a compact card. A match describes the stat type. Compare actual numbers and your resistance caps before swapping. Click the snowflake to open the gear guide. Hover an equipped item first. Check the numbers and choose Use as my item. For rings, select Ring 1 or Ring 2. Apply changes to remember the item for this build until exit. Future hovers compare the same stat types, with more details in the guide. The arrow goes from your saved item to the one under the cursor. Clear the reference after changing gear.\r\n\r\nThe reference is Fubgun’s Ice Shot Deadeye. Turn on critical hit priority only after your crit swap. Aim for 75% fire, cold and lightning resistance. Check Spirit requirements before changing amulets.\r\n\r\n≈ compares visible values with standard roll ranges. T1 is strongest. A sum uses both damage endpoints. Combined mods, runes or poor text recognition can mislead. Hold Alt in game to verify.\r\n\r\nNo images are stored. No clipboard or game input. The Greatbow estimate uses Dec 14 asking prices from Conquerors of Wraeclast for 24 hours. Open comparisons in your browser from the tray to verify.\r\n\r\nItem data from Lailloken / Exile-UI, 9685d011\r\n"+stream.ReadToEnd().Replace("\r","").Replace("\n","\r\n")});
            f.ShowDialog();
        }
    }
    void Status(string message){
        if(status.Text==message)return;
        status.Text=message;tray.Text="FrostLens • "+message;
    }
    void HideAll(){stamp=null;marks.Hide();panel.Hide();}
    void Reset(){version++;previewUntil=0;HideAll();nextScan=0;}
    void Preview(){
        Reset();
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
    async void Tick(object sender,EventArgs e){
        if(closing||choosing)return;
#if TEST
        if(!Game.Mock)
#endif
        if(request.WaitOne(0)){Choose();return;}
        if(previewUntil>time.ElapsedMilliseconds)return;
        if(previewUntil!=0)Reset();
        if(paused)return;
        try{
            Rectangle game;
            if(!Game.Active(out game)){
                if(panel.Visible||marks.Visible||lastGame!=Rectangle.Empty){
                    Reset();lastGame=Rectangle.Empty;TraceHover("Game inactive, overlay hidden");
                }
                Status("Waiting for Path of Exile 2");return;
            }
            Point mouse=Game.Mouse;
            long now=time.ElapsedMilliseconds;
            if(game!=lastGame){
                Reset();anchor=mouse;lastGame=game;nextScan=now+100;
                TraceHover("Foreground game "+game.Size);
                Status("Hover an identified item");return;
            }
            // Movement can mean a different item, but the visible tooltip decides.
            bool moved=Math.Abs(anchor.X-mouse.X)>6||Math.Abs(anchor.Y-mouse.Y)>6;
            if(moved)anchor=mouse;
            if(busy)return;
            if(stamp!=null){
                if(!moved && now<nextScan)return;
                if(stamp.Stable()){
                    if(verify && ++stableSamples==5)TraceHover("Stable across five rechecks, visible="+marks.Visible);
                    nextScan=now+75;return;
                }
                Reset();nextScan=now+65;return;
            }
            // Bring forward a long idle retry without starving reads during motion.
            if(moved)nextScan=Math.Min(nextScan,now+65);
            if(now<nextScan)return;
            busy=true;
            int revision=version;
            try{
                var crop=Detect.Crop(game,mouse);
                if(!Game.Active(out game)||game!=lastGame){HideAll();return;}
                using(var b=Game.Take(crop)){
                    var pos=new Point(mouse.X-crop.X,mouse.Y-crop.Y);
                    var rc=Detect.Find(b,pos,game.Height);
                    if(rc.IsEmpty){HideAll();Status("Hover an identified item");nextScan=now+380;return;}
                    var selected=profiles.Selected;
                    Item item=await Task.Run(()=>Read(b,rc,model,selected));
                    if(closing||revision!=version||!Game.Active(out game)||game!=lastGame)return;
                    mouse=Game.Mouse;
                    if(item==null){HideAll();Status("Waiting for readable gear");nextScan=now+510;return;}
                    rc.Offset(crop.Location);
                    using(var original=b.Clone(new Rectangle(rc.X-crop.X,rc.Y-crop.Y,rc.Width,rc.Height),PixelFormat.Format32bppArgb)){
                        stamp=new HoverStamp(original,rc,item);
                        if(!stamp.Stable()){Reset();nextScan=now+70;return;}
                        latest=item;
#if TEST
                        if(Game.Mock)return;
#endif
                        if(inline)marks.Present(item,original,rc,game,mouse,selected,Legend.FreeSpace(b,crop));
                        if(details||!inline)panel.Present(item,game,Rectangle.Inflate(rc,game.Height/35,0),mouse,false,selected);
                    }
                    stableSamples=0;
                    if(verify)TraceHover("Read "+item.Slot+" rows="+item.Stats.Count+" visible="+marks.Visible+
                        " canSave="+(Reference.Read(item)!=null)+" shared="+item.Changes.Length);
                    Status(item.State+" • "+item.Matched+" matches");
                    nextScan=time.ElapsedMilliseconds+75;
                }
            }finally{busy=false;}
        }catch(Exception ex){
            if(closing)return;
            TraceHover("Retry "+ex.GetType().Name);HideAll();Status("Retrying • "+ex.GetType().Name.Substring(0,Math.Min(26,ex.GetType().Name.Length)));nextScan=time.ElapsedMilliseconds+1800;
        }
    }
    protected override void ExitThreadCore(){
        closing=true;version++;timer.Stop();timer.Dispose();marks.Dispose();panel.Dispose();request.Dispose();
        tray.Visible=false;tray.Icon.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();
        base.ExitThreadCore();
    }
}
