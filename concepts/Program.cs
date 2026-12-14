using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Demo : Form {
    readonly PreviewCanvas canvas=new PreviewCanvas();
    readonly ComboBox found=new ComboBox(),worn=new ComboBox();
    readonly Button[] tabs=new Button[4];
    int style=3;
    bool loading;
    Gear equippedBow=Comparison.Samples[4],equippedBoots=Comparison.Samples[5];
    static readonly string[] modes={"Summary","Side by side","Explain stats","On hover"};
    void Box(ComboBox item,string title,int x){
        item.DropDownStyle=ComboBoxStyle.DropDownList;
        item.BackColor=Color.FromArgb(36,49,55);item.ForeColor=Color.White;
        item.AccessibleName=title;item.FlatStyle=FlatStyle.Flat;
        item.SetBounds(x,36,217,32);
        Controls.Add(new Label{Text=title,Left=x,Top=9,Width=216,Height=24,ForeColor=Color.Gainsboro});
        Controls.Add(item);
    }
    public Demo(){
        Text="FrostLens • Comparison preview";
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        BackColor=Color.FromArgb(12,18,22);
        Font=new Font("Segoe UI",16,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(1040,647);
        Box(found,"Item to check",571);Box(worn,"Equipped",799);
        found.Items.AddRange(Comparison.Samples);
        found.SelectedIndexChanged+=(s,e)=>ChangeItem();
        worn.SelectedIndexChanged+=(s,e)=>{
            if(loading)return;
            if(((Gear)found.SelectedItem).Boots)equippedBoots=worn.SelectedItem as Gear;
            else equippedBow=worn.SelectedItem as Gear;
            ShowComparison();
        };
        canvas.SetBounds(0,87,1040,560);Controls.Add(canvas);
        for(int position=0;position<4;position++){
            int j=(position+3)%4;
            int chosen=j;
            var b=tabs[j]=new Button{Text=modes[j],FlatStyle=FlatStyle.Flat,TabIndex=position};
            b.SetBounds(21+135*position,22,127,45);
            b.Click+=(s,e)=>{style=chosen;ShowComparison();};
            Controls.Add(b);
        }
        found.TabIndex=4;worn.TabIndex=5;
        found.SelectedIndex=0;
    }
    void ChangeItem(){
        loading=true;
        var gear=(Gear)found.SelectedItem;
        var previous=gear.Boots?equippedBoots:equippedBow;
        worn.Items.Clear();worn.Items.Add("Not saved");
        foreach(var item in Comparison.Samples)if(item.Boots==gear.Boots)worn.Items.Add(item);
        if(previous==null)worn.SelectedIndex=0;
        else worn.SelectedItem=previous;
        loading=false;ShowComparison();
    }
    void ShowComparison(){
        if(loading)return;
        for(int j=0;j<4;j++){
            bool on=style==j;
            tabs[j].BackColor=on?Color.Wheat:Color.FromArgb(27,40,47);
            tabs[j].ForeColor=on?BackColor:Color.White;
            tabs[j].FlatAppearance.BorderColor=on?Color.Wheat:Color.FromArgb(76,92,95);
            tabs[j].AccessibleName=modes[j]+(on?", selected":"");
        }
        canvas.Set(style,new Comparison(worn.SelectedItem as Gear,(Gear)found.SelectedItem));
    }
    static void Check(bool condition,string description){
        if(!condition)throw new InvalidOperationException(description);
    }
    static void Export(string dir){
        Directory.CreateDirectory(dir);
        using(var demo=new Demo()){
            demo.worn.SelectedIndex=0;
            demo.found.SelectedIndex=3;
            Check(demo.worn.SelectedItem==Comparison.Samples[5],"boots reference");
            demo.found.SelectedIndex=2;
            Check(demo.worn.SelectedIndex==0,"empty bow reference stays empty");
            demo.worn.SelectedItem=Comparison.Samples[1];
            demo.found.SelectedIndex=3;
            demo.found.SelectedIndex=0;
            Check(demo.worn.SelectedItem==Comparison.Samples[1],"remember equipped bow");
        }
        var items=Comparison.Samples;
        var scenarios=new[]{Advice.Better,Advice.Check,Advice.Keep,Advice.Check,Advice.Same,Advice.Same};
        using(var preview=new PreviewCanvas())
        using(var b=new Bitmap(PreviewCanvas.W,PreviewCanvas.H))
        using(var g=Graphics.FromImage(b)){
            int count=0;
            foreach(var baseline in new Gear[]{null,items[0],items[1],items[2],items[3],items[4],items[5]}){
                for(int i=0;i<items.Length;i++){
                    var target=items[i];var comparison=new Comparison(baseline,target);
                    if(baseline==null||baseline.Boots!=target.Boots)
                        Check(comparison.Result==Advice.Compare&&comparison.Delta==null,"missing baseline");
                    else if(baseline==items[target.Boots?5:4])
                        Check(comparison.Result==scenarios[i],"recommendation "+i);
                    else if(baseline==target)Check(comparison.Result==Advice.Same,"same gear");
                    if(comparison.Result==Advice.Better)Check(Array.TrueForAll(comparison.Delta,d=>d>=0),"unreported loss");
                    for(int j=0;j<4;j++){
                        preview.Set(j,comparison);preview.Draw(g,1);count++;
                        string file=null;
                        if(baseline==items[4]&&i==0&&j==3)file="hover";
                        if(baseline==items[4]&&i==0&&j==0)file="quick";
                        if(baseline==items[4]&&i==1&&j==1)file="compare";
                        if(baseline==items[5]&&i==3&&j==2)file="explain";
                        if(baseline==null&&i==0&&j==0)file="first-use";
                        if(baseline==items[4]&&i==2&&j==0)file="keep";
                        if(file!=null)b.Save(Path.Combine(dir,file+".png"),ImageFormat.Png);
                    }
                }
            }
            Check(items[0].Stats[0]==335&&items[4].Stats[0]==290,"displayed damage");
            Check(preview.Cropped==0,"Text exceeds available space.");
            Console.WriteLine(count+" comparison layouts checked");
        }
    }
    [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [STAThread] public static void Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        if(args.Length==1){Export(args[0]);return;}
        Application.Run(new Demo());
    }
}
