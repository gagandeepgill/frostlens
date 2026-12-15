using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
class Picker:Form {
    readonly Profiles profiles;
    readonly Model model;
    readonly Item last;
    public Build Choice;
    readonly ComboBox list=new ComboBox(),slots=new ComboBox();
    readonly TextBox name=new TextBox(),want=new TextBox(),avoid=new TextBox(),gear=new TextBox();
    readonly Label info=new Label(), goals=new Label(), advice=new Label(),descriptor=new Label();
    readonly Button apply=new Button(),remember=new Button(),forget=new Button();
    readonly Label reference=new Label(),source=new Label();
    readonly Color brass=PanelView.Gold;
    Reference pending;
    bool clearing;
    int ring=1;
    readonly Button ring1=new Button(),ring2=new Button();
    readonly Label heading=new Label();
    readonly ListBox comparison=new ListBox();
    string referenceSlot;
    readonly Panel fields=new Panel(),preset=new Panel();
    readonly CardPreview preview=new CardPreview();
    readonly Color ink=PanelView.White,ice=PanelView.Ice;
    bool loading;
    void Add(Control c,int x,int y,int w,int h,Control parent=null){
        c.SetBounds(x,y,w,h);(parent??this).Controls.Add(c);
    }
    void Caption(string text,int x,int y,float size,Color color,Control parent=null){
        Add(new Label{Text=text,ForeColor=color,Font=new Font(size>=20?"Cambria":"Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel),AutoEllipsis=true},x,y,327,31,parent);
    }
    void Field(TextBox t,string label,int y){
        Caption(label,0,y,14,ink,fields);
        t.BorderStyle=BorderStyle.FixedSingle;t.MaxLength=90;t.AccessibleName=label;
        t.BackColor=Color.FromArgb(40,39,36);t.ForeColor=ink;
        Add(t,0,y+23,318,29,fields);
        t.TextChanged+=(s,e)=>RefreshCard();
    }
    void SelectBox(ComboBox c,string label,int x,int width){
        c.DropDownStyle=ComboBoxStyle.DropDownList;c.AccessibleName=label;
        c.FlatStyle=FlatStyle.Flat;c.Font=new Font("Segoe UI",17,FontStyle.Regular,GraphicsUnit.Pixel);
        c.BackColor=Color.FromArgb(47,44,39);c.ForeColor=ink;
        c.DrawMode=DrawMode.OwnerDrawFixed;
        c.ItemHeight=25;
        c.DrawItem+=(s,e)=>{
            if(e.Index<0)return;
            bool focus=(e.State&DrawItemState.Selected)!=0;
            var fill=focus?Color.FromArgb(68,56,37):c.BackColor;
            using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,e.Bounds);
            TextRenderer.DrawText(e.Graphics,c.GetItemText(c.Items[e.Index]),c.Font,Rectangle.Inflate(e.Bounds,-4,0),
                focus?brass:ink,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        Add(c,x,81,width,32);
    }
    public Picker(Profiles store,Model m,Item latest){
        profiles=store;model=m;last=latest;
        Text="FrostLens  •  Gear guide";DoubleBuffered=true;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;MinimizeBox=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",16,GraphicsUnit.Pixel);
        BackColor=Color.FromArgb(17,18,18);ForeColor=ink;
        ClientSize=new Size(902,614);
        Caption("F R O S T L E N S      /      G E A R   G U I D E",24,14,12,brass);
        source.AutoEllipsis=true;source.UseMnemonic=false;source.ForeColor=ice;
        Add(source,375,11,501,26);
        Caption("Your build",24,39,25,ink);
        Caption("Inspect an item",375,39,25,ink);
        list.Items.AddRange(profiles.All.ToArray());list.Items.Add("+  New custom build");
        if(last!=null)slots.Items.Add("Last check   ·   "+last.Name);
        foreach(var n in Examples.Names)slots.Items.Add("Example   ·   "+n);
        SelectBox(list,"Build",24,320);SelectBox(slots,"Preview gear",375,501);
        slots.SelectedIndex=0;
        info.ForeColor=PanelView.Muted;Add(info,25,121,319,63);
        Add(preset,24,193,325,337);
        Caption("WHAT TO LOOK FOR",0,0,13,brass,preset);
        goals.ForeColor=ink;Add(goals,0,25,322,65,preset);
        heading.ForeColor=brass;heading.Font=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
        Add(heading,0,87,320,24,preset);
        comparison.BackColor=BackColor;comparison.ForeColor=ink;comparison.BorderStyle=BorderStyle.None;
        comparison.Font=new Font("Cambria",16,GraphicsUnit.Pixel);comparison.IntegralHeight=true;
        comparison.AccessibleName="Saved item to checked item";Add(comparison,0,112,319,71,preset);
        Add(ring1,0,186,155,33,preset);Add(ring2,162,186,155,33,preset);
        ring1.Text="Ring 1";ring2.Text="Ring 2";
        ring1.Click+=(s,e)=>SelectRing(1);
        ring2.Click+=(s,e)=>SelectRing(2);
        advice.ForeColor=ink;Add(advice,0,120,322,67,preset);
        descriptor.ForeColor=PanelView.Muted;descriptor.Font=new Font("Segoe UI",15,GraphicsUnit.Pixel);Add(descriptor,0,185,322,43,preset);
        reference.ForeColor=ice;reference.Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);
        Add(reference,0,234,322,57,preset);
        foreach(var btn in new[]{remember,forget,ring1,ring2}){
            btn.FlatStyle=FlatStyle.Flat;btn.FlatAppearance.BorderColor=Color.FromArgb(116,92,58);
            btn.ForeColor=brass;btn.Font=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        }
        Add(remember,0,294,208,36,preset);Add(forget,216,294,102,36,preset);
        remember.Click+=(s,e)=>{pending=Reference.Read(last);clearing=false;RefreshCard();};
        forget.Click+=(s,e)=>{clearing=pending==null && !clearing;pending=null;RefreshCard();};
        Add(fields,24,187,324,343);
        Field(name,"Profile name",0);name.MaxLength=27;
        Field(want,"Priority stats, separated by commas",68);
        Field(avoid,"Low priority, separated by commas",136);
        Field(gear,"Gear types, or leave blank for any",204);
        Add(new Label{Text="Try your rules on an example. Diamonds mark the stats you picked.",ForeColor=PanelView.Muted,Font=new Font("Segoe UI",14,GraphicsUnit.Pixel)},0,281,320,59,fields);
        Add(preview,375,130,501,459);
        apply.ForeColor=BackColor;apply.BackColor=brass;apply.FlatStyle=FlatStyle.Flat;apply.FlatAppearance.BorderSize=0;
        apply.Font=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
        var cancel=new Button{Text="Cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
        Add(apply,133,546,211,44);Add(cancel,24,546,98,44);CancelButton=cancel;AcceptButton=apply;
        list.SelectedIndexChanged+=(s,e)=>RefreshBuild();
        slots.SelectedIndexChanged+=(s,e)=>{ResetReference();RefreshCard();};
        apply.Click+=(s,e)=>Accept();
        list.SelectedItem=profiles.Selected;
        Shown+=(s,e)=>{Activate();list.Focus();};
    }
    void RefreshBuild(){
        loading=true;
        var b=list.SelectedItem as Build;
        bool edit=b==null||b.Custom;
        fields.Visible=edit;preset.Visible=!edit;
        name.Text=edit&&b!=null?b.Name:"";want.Text=edit&&b!=null?b.Want:"";
        avoid.Text=edit&&b!=null?b.Avoid:"";gear.Text=edit&&b!=null?b.Gear:"";
        ResetReference();
        info.Text=b==null?"Enter the stats you want. Low priority wins ties.":Guide.Stage(b);
        source.Text=profiles.GearError?"Gear file unavailable. Changes are temporary.":b==null || b.Source==null?"":(b.DifferentImport?"Recheck gear   /   ":"Imported   /   ")+b.Source;
        source.ForeColor=profiles.GearError || b!=null && b.DifferentImport?brass:ice;
        apply.Text=edit?"Save and use build":"Use this build";
        loading=false;RefreshCard();
    }
    string Clean(TextBox t){return t.Text.Trim().Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');}
    void RefreshCard(){
        if(loading||slots.SelectedIndex<0)return;
        var b=list.SelectedItem as Build;
        if(b==null||b.Custom)b=new Build(Clean(name)==""?"Custom build":Clean(name)){Custom=true,Want=Clean(want),Avoid=Clean(avoid),Gear=Clean(gear)};
        int index=slots.SelectedIndex-(last==null?0:1);
        var i=index<0?Examples.Regrade(last,b):model.Read(Examples.Items[index],b);
        if(i==null)return;
        if(!b.Custom){
            bool isRing=i.Slot=="rings";
            bool switchRing=isRing && ring!=b.Ring;
            ring1.Visible=ring2.Visible=isRing;
            descriptor.Visible=!isRing;
            ring1.BackColor=ring==1?Color.FromArgb(76,57,30):BackColor;
            ring2.BackColor=ring==2?Color.FromArgb(76,57,30):BackColor;
            if(switchRing){
                b=b.ForRing(ring);
                i=Examples.Regrade(i,b);
            }
            referenceSlot=i.Slot;
            var saved=b.Saved(i.Slot);
            var value=index<0?Reference.Read(last):null;
            bool comparable=Targets.Supports(i.Slot);
            string slot=isRing?"ring "+ring:Reference.Label(i.Slot);
            bool same=value!=null && value.Same(saved);
            remember.Visible=value!=null && pending==null && !clearing && !same;
            remember.Text="Use as my "+slot;
            forget.Visible=saved!=null || pending!=null || b.NeedsCheck(i.Slot);
            forget.Text=pending!=null || clearing?"Undo":"Clear";
            reference.Text=Utility.Supports(i.Slot)?"Compare matching flasks or charms with Shift. These items aren't saved.":
                !comparable?"Choose an Ice Shot gear slot for comparisons.":
                clearing?"Apply to clear the saved "+slot+" for this build.":
                pending!=null?"Apply to remember "+pending.Name+" for this build. "+pending.Summary:
                b.NeedsCheck(i.Slot)?"Recheck this "+slot+" with Alt or import your current gear.":
                saved!=null?(saved.Partial?"Partial   ·   ":b.Restored(i.Slot)?"Saved   ·   ":b.SeenOnAlt(i.Slot)?"Seen on Alt   ·   ":b.IsTracked(i.Slot)?"Seen on Shift   ·   ":"Saved   ·   ")+saved.Name+Environment.NewLine+saved.Summary:
                value!=null?"Use this "+slot+" as your reference? Check the numbers before saving.":
                index<0?"No clear values for this "+slot+". Check the item in game.":
                isRing?"Use Alt on a ring, then select its position here.":"Hold Shift to compare two items and remember your equipped "+slot+".";
            apply.Text=clearing || pending!=null || switchRing?"Apply changes":"Use this build";
            if(clearing || pending!=null){
                // Preview the choice without mutating the active profile on Cancel.
                var draft=new Build(b.Name){Crit=b.Crit,Mid=b.Mid,Hybrid=b.Hybrid};
                i=Examples.Regrade(i,draft);
                if(pending!=null){
                    i.Focus=pending.Summary+"   ·   Ready to save";
                    i.Why="Apply, then check another item of the same type.";
                }
            }
        }
        comparison.Visible=i.Changes.Length!=0;
        advice.Visible=i.Changes.Length==0;
        heading.Text=i.Changes.Length==0?"YOUR NEXT STEP":"SAVED   →   CHECKED";
        comparison.Items.Clear();
        comparison.Items.AddRange(i.Changes);
        preview.Render(i,b,index<0);
        goals.Text=i.State=="Off build"?"Outside this build’s gear types":string.Join("   ·   ",i.Targets.Select(t=>t.Name));
        advice.Text=b.Hybrid?"Keep this setup while you use Ghost Dance. Check your energy shield after a swap.":
            b.Crit?"Use Midgame if you aren’t building around critical hits yet.":
            b.Mid?"Try Hybrid if you add Ghost Dance, or Critical if your gear supports critical hits.":
            "Switch to Midgame when you survive maps comfortably and need more damage.";
        descriptor.Text=b.Inventory.Pending.Count==0?"A diamond marks a stat your build wants.":
            b.Inventory.Reminder();
    }
    void SelectRing(int n){
        if(ring==n)return;
        ResetReference();ring=n;RefreshCard();
    }
    void ResetReference(){
        pending=null;clearing=false;referenceSlot=null;
        var b=list.SelectedItem as Build;
        ring=b==null?1:b.Ring;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        using(var line=new Pen(Color.FromArgb(92,76,52))){
            e.Graphics.DrawLine(line,359,23,359,589);
            e.Graphics.DrawLine(line,24,183,342,183);
            e.Graphics.DrawLine(line,24,534,342,534);
        }
    }
    void Accept(){
        var b=list.SelectedItem as Build;
        if(b==null||b.Custom){
            string label=Clean(name),needs=Clean(want);
            if(label.Length==0||!needs.Split(',').Any(t=>t.Count(ch=>ch<128&&char.IsLetter(ch))>=2)||profiles.All.Any(x=>x!=b&&x.Name.Equals(label,StringComparison.OrdinalIgnoreCase))){
                info.Text="Enter a unique build name and at least one English priority phrase.";return;
            }
            if(b==null){b=new Build(label){Custom=true};profiles.All.Add(b);}
            b.Name=label;b.Want=needs;b.Avoid=Clean(avoid);b.Gear=Clean(gear);
        }
        if(!b.Custom){
            // Turned away before anything changes: the save file could not hold it.
            if(pending!=null && !pending.Savable(true)){
                info.Text="This item can’t be saved: its name or values didn’t read. Hold Alt on it again.";return;
            }
            if(referenceSlot=="rings")b.Ring=ring;
            if(clearing && referenceSlot!=null)b.Forget(referenceSlot);
            if(pending!=null)b.Remember(pending);
        }
        Choice=b;DialogResult=DialogResult.OK;
    }
}
