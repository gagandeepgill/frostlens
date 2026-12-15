using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class PobSwap {
    public const string Release="ExileLens-26968f47dadf71fa1e5055be8459dc069c9a4d22";
    public static string Run(string input,CancellationToken cancel){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var start=new ProcessStartInfo("python.exe","-I -B pob_swap.py"){
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        using(var worker=new Process{StartInfo=start}){
            string answer=null;
            worker.OutputDataReceived+=(s,e)=>{
                if(e.Data!=null && e.Data.StartsWith("FROST_RESULT ",StringComparison.Ordinal))
                    answer=e.Data.Substring(13);
            };
            cancel.ThrowIfCancellationRequested();
            worker.Start();
            try{
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
                using(var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                    limit.CancelAfter(60000);
                    using(limit.Token.Register(()=>{
                        try{if(!worker.HasExited)worker.Kill();}
                        catch(InvalidOperationException){}
                        catch(System.ComponentModel.Win32Exception){}
                    })){
                        var data=Encoding.UTF8.GetBytes(input);
                        using(var pipe=worker.StandardInput.BaseStream)pipe.Write(data,0,data.Length);
                        worker.WaitForExit();
                        cancel.ThrowIfCancellationRequested();
                        if(limit.IsCancellationRequested)return "PoB timed out. Try a smaller build.";
                    }
                }
                if(worker.ExitCode!=0 || string.IsNullOrEmpty(answer))return "PoB failed. Check Python and run bash setup-pob.sh.";
                using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(answer)))
                    return (string)new DataContractJsonSerializer(typeof(string)).ReadObject(stream);
            }finally{
                if(!worker.HasExited)worker.Kill();
            }
        }
    }
}

sealed class GearLab : Form {
    public const string Example="Item Class: Bows\r\nRarity: Rare\r\nWinter Branch\r\nGreatbow\r\n--------\r\nItem Level: 80\r\n--------\r\n150% increased Physical Damage\r\nAdds 20 to 40 Physical Damage\r\n15% increased Attack Speed";
    readonly Model model;
    readonly Build build;
    readonly TextBox raw=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=8192};
    readonly ComboBox slot=new ComboBox(),context=new ComboBox();
    readonly Button run=new Button(),choose=new Button(),sample=new Button();
    readonly Label score=new Label(),parts=new Label(),file=new Label();
    readonly TextBox output=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,
        ScrollBars=ScrollBars.Vertical,WordWrap=true};
    readonly Color ink=Color.FromArgb(24,28,31),field=Color.FromArgb(36,42,46);
    string path;
    CancellationTokenSource active;

    void Place(Control c,int x,int y,int w,int h,string text){
        c.SetBounds(x,y,w,h);
        c.Text=text;
        c.ForeColor=PanelView.White;
        c.BackColor=c is Label?ink:field;
        if(c is Label){((Label)c).AutoEllipsis=true;((Label)c).UseMnemonic=false;}
        var button=c as Button;
        if(button!=null){button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;button.Cursor=Cursors.Hand;}
        Controls.Add(c);
    }
    void Caption(int x,int y,string text){
        var label=new Label();
        Place(label,x,y,340,24,text);
        label.ForeColor=PanelView.Ice;
    }
    public GearLab(Model m,Build b){
        model=m;build=b.Snapshot();
        Text="FrostLens  /  Gear Lab";
        Font=new Font("Segoe UI",10);
        BackColor=ink;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScroll=true;
        ClientSize=new Size(930,586);
        var title=new Label();
        Place(title,24,16,680,44,"Gear Lab   /   "+build.Name);
        title.Font=new Font("Segoe UI Semibold",18);
        Place(sample,746,18,158,34,"Load example");
        Caption(24,75,"01    PASTE A COMPLETE ITEM");
        Place(raw,24,105,338,242,"");
        raw.Font=new Font("Consolas",10);
        Caption(24,368,"VISIBLE FIT   /   ICE SHOT PRIORITIES");
        Place(score,24,397,340,38,"");
        score.Font=new Font("Segoe UI Semibold",15);
        score.ForeColor=PanelView.Gold;
        Place(parts,24,440,342,125,"");
        Caption(392,75,"02    SIMULATE A SWAP IN A SAVED BUILD");
        Place(choose,392,105,136,34,"Choose XML…");
        Place(file,540,111,365,24,"No build selected");
        Place(slot,392,156,155,32,"");
        Place(context,560,156,120,32,"");
        foreach(var box in new[]{slot,context})box.DropDownStyle=ComboBoxStyle.DropDownList;
        slot.Items.AddRange(new[]{"Weapon 1","Weapon 2","Helmet","Body Armour","Gloves","Boots","Belt","Amulet","Ring 1","Ring 2"});
        context.Items.AddRange(new[]{"MAP","BOSS"});
        context.SelectedIndex=slot.SelectedIndex=0;
        Place(run,696,151,208,36,"Compare in PoB");
        run.BackColor=PanelView.Ice;run.ForeColor=ink;
        Place(output,392,208,512,265,"");
        output.Font=new Font("Consolas",11);
        var note=new Label();
        Place(note,392,492,510,80,"High fit can still mean lower DPS. PoB uses the saved build’s active weapon set and skill. Check requirements and lost stats before equipping.");
        note.ForeColor=PanelView.Muted;
        raw.TextChanged+=(s,e)=>RefreshItem();
        context.SelectedIndexChanged+=(s,e)=>ClearResult();
        slot.SelectedIndexChanged+=(s,e)=>ClearResult();
        choose.Click+=(s,e)=>{
            using(var dialog=new OpenFileDialog{Filter="PoB 2 build (*.xml)|*.xml",RestoreDirectory=true}){
                if(dialog.ShowDialog(this)==DialogResult.OK)SelectBuild(dialog.FileName);
            }
        };
        sample.Click+=(s,e)=>{
            if(raw.TextLength>0 && raw.Text!=Example &&
                MessageBox.Show(this,"Replace the pasted item and build selection with the example?",
                    "Load example",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,PobSwap.Release,"fixtures");
            try{
                string examplePath=Path.Combine(dir,"builds","public_corpus","core04_bow_quiver.xml");
                if(!File.Exists(examplePath))throw new FileNotFoundException();
                SelectBuild(examplePath);
                raw.Text=Example;
                slot.SelectedItem="Weapon 1";context.SelectedItem="MAP";
            }catch(IOException){output.Text="Run bash setup-pob.sh for the example and local PoB engine.";}
        };
        run.Click+=(s,e)=>Compare();
        FormClosing+=(s,e)=>{if(active!=null)active.Cancel();};
        RefreshItem();
    }
    void SelectBuild(string name){
        path=name;file.Text=Path.GetFileName(name);ClearResult();
    }
    void ClearResult(){
        output.Text=(path==null?" Choose a saved XML build and paste an item.":" Check the slot, then select Compare in PoB.")+"\r\n\r\n Weapon 1 = bow    /    Weapon 2 = quiver\r\n Choose the ring slot you want to replace.";
    }
    void RefreshItem(){
        ClearResult();
        var item=Read(model,build,raw.Text);
        var fit=GearScore.Rate(item,build);
        score.Text=fit==null?"Fit unavailable":fit.Points+" / 100    "+fit.Grade+"    ·    "+Reference.Label(item.Slot);
        parts.Text=fit==null?"Use identified item text with a known base and clear rolls. Custom builds and penalties are not scored.":string.Join("\r\n",fit.Breakdown);
        if(item!=null){
            string target=item.Slot=="bows"?"Weapon 1":item.Slot=="quivers"?"Weapon 2":
                item.Slot=="rings"?(slot.Text=="Ring 2"?"Ring 2":"Ring 1"):Reference.Label(item.Slot);
            int index=slot.FindStringExact(target);
            if(index>=0)slot.SelectedIndex=index;
        }
    }
    public static Item Read(Model model,Build build,string text){
        var lines=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(text.Length>8192 || lines.Length>100 || lines.Any(x=>x.Length>256) || lines.Count(x=>x.StartsWith("Rarity:",StringComparison.OrdinalIgnoreCase))!=1)return null;
        if(lines.Any(x=>x.Trim().Equals("Unidentified",StringComparison.OrdinalIgnoreCase)))return null;
        var item=model.Read(lines.Where(x=>!x.StartsWith("Item Class:",StringComparison.OrdinalIgnoreCase)),build);
        return item!=null && model.KnownBase(item.Base,item.Slot) &&
            lines.Any(x=>x.Trim().Equals(item.Base,StringComparison.OrdinalIgnoreCase))?item:null;
    }
    async void Compare(){
        if(active!=null){active.Cancel();return;}
        if(path==null || Read(model,build,raw.Text)==null){
            output.Text="Choose a build and paste one complete, identified item.";return;
        }
        if(!File.Exists(path)){
            output.Text="This build is no longer available. Choose XML again.";return;
        }
        string request=string.Join("\n",path,context.Text,slot.Text,raw.Text);
        active=new CancellationTokenSource();
        var token=active.Token;
        raw.Enabled=slot.Enabled=context.Enabled=choose.Enabled=sample.Enabled=false;
        run.Text="Cancel";
        output.Text="Loading the saved build and checking the swap…";
        string result;
        try{result=await Task.Run(()=>PobSwap.Run(request,token));}
        catch(Exception){result="Could not run PoB. Check Python and run bash setup-pob.sh.";}
        active.Dispose();active=null;
        if(IsDisposed || Disposing)return;
        output.Text=token.IsCancellationRequested?"Comparison cancelled.":Environment.NewLine+"  "+result.Replace(((char)10).ToString(),Environment.NewLine+"  ");
        run.Text="Compare in PoB";
        raw.Enabled=slot.Enabled=context.Enabled=choose.Enabled=sample.Enabled=true;
    }
}
