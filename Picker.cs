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
    readonly Button apply=new Button();
    readonly Panel fields=new Panel(),preset=new Panel();
    readonly CardPreview preview=new CardPreview();
    readonly Color ink=PanelView.White,ice=PanelView.Ice;
    bool loading;
    void Add(Control c,int x,int y,int w,int h,Control parent=null){
        c.SetBounds(x,y,w,h);(parent??this).Controls.Add(c);
    }
    void Caption(string text,int x,int y,float size,Color color,Control parent=null){
        Add(new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel),AutoEllipsis=true},x,y,345,29,parent);
    }
    void Field(TextBox t,string label,int y){
        Caption(label,0,y,14,ink,fields);
        t.BorderStyle=BorderStyle.FixedSingle;t.MaxLength=90;t.AccessibleName=label;
        t.BackColor=Color.FromArgb(25,41,57);t.ForeColor=ink;
        Add(t,0,y+23,318,29,fields);
        t.TextChanged+=(s,e)=>RefreshCard();
    }
    void SelectBox(ComboBox c,string label,int x,int width){
        c.DropDownStyle=ComboBoxStyle.DropDownList;c.AccessibleName=label;
        c.FlatStyle=FlatStyle.Flat;c.Font=new Font("Segoe UI",17,FontStyle.Regular,GraphicsUnit.Pixel);
        c.BackColor=Color.FromArgb(37,53,65);c.ForeColor=ink;
        Add(c,x,81,width,32);
    }
    public Picker(Profiles store,Model m,Item latest){
        profiles=store;model=m;last=latest;
        Text="FrostLens • Switch build";DoubleBuffered=true;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;MinimizeBox=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",16,GraphicsUnit.Pixel);
        BackColor=Color.FromArgb(12,19,25);ForeColor=ink;
        ClientSize=new Size(902,614);
        Caption("FROSTLENS     /     BUILD SETTINGS",24,17,14,ice);
        Caption("Choose your build",24,43,22,ink);
        Caption("Preview gear",375,43,22,ink);
        list.Items.AddRange(profiles.All.ToArray());list.Items.Add("+  New custom build");
        if(last!=null)slots.Items.Add("Last hover   ·   "+last.Name);
        foreach(var n in Examples.Names)slots.Items.Add("Example   ·   "+n);
        SelectBox(list,"Build",24,320);SelectBox(slots,"Preview gear",375,501);
        slots.SelectedIndex=0;
        info.ForeColor=ice;Add(info,24,125,326,58);
        Add(preset,24,188,325,287);
        Caption("Gear priorities",0,0,17,ink,preset);
        goals.ForeColor=PanelView.Gold;Add(goals,0,34,318,69,preset);
        advice.ForeColor=ink;Add(advice,0,109,318,106,preset);
        descriptor.ForeColor=PanelView.Muted;descriptor.Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);Add(descriptor,0,218,318,69,preset);
        Add(fields,24,187,324,281);
        Field(name,"Profile name",0);name.MaxLength=27;
        Field(want,"Priority stats, separated by commas",68);
        Field(avoid,"Low priority, separated by commas",136);
        Field(gear,"Gear types, or leave blank for any",204);
        Add(new Label{Text="Diamonds mark targets. Green is damage, blue defense, purple priority and yellow situational. Other stats keep their color.",ForeColor=PanelView.Muted,Font=new Font("Segoe UI",14,GraphicsUnit.Pixel)},24,471,321,65);
        Add(preview,375,130,501,459);
        apply.ForeColor=BackColor;apply.BackColor=ice;apply.FlatStyle=FlatStyle.Flat;apply.FlatAppearance.BorderSize=0;
        apply.Font=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel);
        var cancel=new Button{Text="Cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
        Add(apply,133,546,211,44);Add(cancel,24,546,98,44);CancelButton=cancel;AcceptButton=apply;
        list.SelectedIndexChanged+=(s,e)=>RefreshBuild();
        slots.SelectedIndexChanged+=(s,e)=>RefreshCard();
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
        info.Text=edit?"Try cast speed or maximum life. Low priority wins ties.":
            b.Hybrid?"Use an ES helmet, evasion chest and hybrid boots for Ghost Dance.":
            b.Crit?"Optional crit setup. Choose this after investing in critical hits.":
            b.Mid?"Non-crit. Improve quiver damage and speed. Keep elemental resists capped.":
            "Early maps. Prioritize life, evasion and elemental resistances.";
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
        preview.Render(i,b,index<0);
        goals.Text=i.State=="Off build"?"Outside this build’s gear types":string.Join("    /    ",i.Targets.Select(t=>t.Name));
        advice.Text=i.Focus;
        descriptor.Text="Fire, cold and lightning    75% each\nChaos resistance    30–50% suggested\nFull Spirit setup    30+ on amulet";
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
        Choice=b;DialogResult=DialogResult.OK;
    }
}
