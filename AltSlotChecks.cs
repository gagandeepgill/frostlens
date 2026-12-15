using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

static class AltSlotChecks{
    // Independent inventory positions at a 2560 x 1369 client size.
    static readonly string[] Keys={"quivers","helmets","boots","amulets","body armours","bows","gloves","rings","belts","rings2"};
    static readonly Rectangle[] Slots={
        new Rectangle(2338,163,124,256),new Rectangle(2074,145,127,125),new Rectangle(2241,447,122,122),
        new Rectangle(2241,280,56,56),new Rectangle(2074,295,127,194),new Rectangle(1811,163,125,256),
        new Rectangle(1909,447,124,122),new Rectangle(1976,363,56,56),new Rectangle(2075,516,124,52),new Rectangle(2241,363,56,56)
    };
    static Bitmap Frame(int n,int width,bool bag=false,bool above=false){
        var scene=new Bitmap(2560,1369);
        using(var g=Graphics.FromImage(scene))
        using(var h=new Font("Georgia",24,GraphicsUnit.Pixel))
        using(var f=new Font("Georgia",21,GraphicsUnit.Pixel))
        using(var blue=new SolidBrush(Color.FromArgb(158,158,250)))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.Clear(Color.FromArgb(28,26,24));
            g.FillRectangle(Brushes.Wheat,1980,67,315,44);
            g.DrawString("INVENTORY",h,Brushes.Black,2138,89,fmt);
            g.FillEllipse(Brushes.DarkRed,2498,70,34,34);
            foreach(var slot in Slots){
                g.FillRectangle(Brushes.Black,slot);
                g.FillRectangle(Brushes.Silver,slot.X,slot.Y,slot.Width/2,slot.Height);
            }
            if(above){
                g.FillRectangle(Brushes.Black,Slots[2]);g.FillRectangle(Brushes.White,2241,447,122,64);
                g.FillRectangle(Brushes.Black,Slots[6]);g.FillRectangle(Brushes.White,1969,447,64,122);
                if(n<0)return scene;
            }
            int x=above?Slots[n].Left+Slots[n].Width/2+1:Slots[n].Left-width/2-18,top=bag?690:above?75:145;
            var input=n==9 ? new[]{"SECOND SIGN","IRON RING","RING"} : Examples.Items[n];
            string[] rows={input[0],input[1],input[2],n==5?"PHYSICAL DAMAGE: 65-122":"REQUIRES: LEVEL 58",
                n==5?"Attacks Per Second: 1.40":"",bag?"+102 TO MAXIMUM LIFE":n==9?"+75 TO MAXIMUM LIFE":"+63 (60-69) TO MAXIMUM LIFE",
                "+38% TO FIRE RESISTANCE","+24 TO DEXTERITY"};
            int[] y={23,52,105,135,165,205,235,265};
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.FillRectangle(Brushes.Black,x-width/2,top,width,290);
            g.DrawRectangle(Pens.Gold,x-width/2,top,width,71);
            for(int j=0;j<rows.Length;j++)g.DrawString(j==4?rows[j]:rows[j].ToUpperInvariant(),f,j<2?Brushes.Gold:j<5?Brushes.LightGray:blue,x,top+y[j],fmt);
        }
        return scene;
    }
    static void Hold(Lens lens,Bitmap scene,Point mouse){
        Game.Fixture=scene;Game.Pointer=mouse;
        Game.AltDown=false;lens.TestTick();
        Game.AltDown=true;lens.TestTick();Thread.Sleep(165);lens.TestTick();
        var sw=Stopwatch.StartNew();
        while(lens.Reading && sw.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
    }
    static void TitleEdges(Action<bool,string> expect){
        using(var scene=new Bitmap(1920,1080))
        using(var g=Graphics.FromImage(scene)){
            var area=new Rectangle(688,135,546,285);
            var right=new Rectangle(1190,155,98,97);
            var left=new Rectangle(635,155,98,97);
            g.Clear(Color.Black);
            g.DrawLine(Pens.Gold,750,143,1172,143);
            expect(!WornBounds.Beside(scene,area,right),"one title edge cannot establish a narrow tooltip");
            g.DrawLine(Pens.Gold,750,199,1172,199);
            expect(WornBounds.Beside(scene,area,left) && WornBounds.Beside(scene,area,right),
                "paired title edges support either side");
            expect(!WornBounds.Beside(scene,area,new Rectangle(1168,155,98,97)) &&
                !WornBounds.Beside(scene,area,new Rectangle(656,155,98,97)),"actual four-pixel overlap stays blocked");
            g.DrawLine(Pens.Gold,1172,199,1182,199);
            expect(!WornBounds.Beside(scene,area,right),"mismatched endpoints stay blocked");
            g.DrawLine(Pens.Gold,1172,143,1250,143);
            g.DrawLine(Pens.Gold,1172,199,1250,199);
            expect(!WornBounds.Beside(scene,area,right),"clipped pair of title lines stays blocked");
        }
    }
    public static void Run(Action<bool,string> expect,int width=545){
        TitleEdges(expect);
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        Game.ShiftDown=Game.AltDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
        Game.Shots=0;
        try{
            using(var lens=new Lens(false,true,path)){
                for(int j=0;j<Slots.Length;j++){
                    var slot=Slots[j];string key=Keys[j];
                    using(var scene=Frame(j,j==5?690:width)){
                        Hold(lens,scene,new Point(slot.X+slot.Width/2,slot.Y+slot.Height/2));
                        var live=lens.TestBuild;
                        var saved=key=="rings2"?live.ForRing(2).Saved("rings"):live.Saved(key);
                        expect(!lens.Reading && Game.Shots==j+1 && lens.Showing && saved!=null &&
                            live.Inventory.Inspected.Contains(key) && saved.Get("Life")==(j==9?"75":"63"),"one Alt stores "+key);
                        expect(lens.TestItem.SaveConfirmed && lens.TestItem.SaveTitle=="Saved "+(j+1)+"/10","on-card save count for "+key);
                        Game.AltDown=false;lens.TestTick();
                    }
                }
                using(var bag=Frame(2,width,true)){
                    Hold(lens,bag,new Point(2292,844));
                    var boots=lens.TestBuild.Saved("boots");
                    var spare=Reference.Read(lens.TestItem,true);
                    expect(Game.Shots==11 && lens.Showing && !lens.Reading && boots!=null && boots.Get("Life")=="63" &&
                        lens.TestItem.SaveTitle==null && spare!=null && spare.Get("Life")=="102","spare stays separate");
                }
            }
            using(var lens=new Lens(false,true)){
                using(var panel=Frame(-1,690,false,true))
                    expect(lens.TestBuild.Inventory.ScanPanel(panel).Result==10,"I verifies occupied slots before centered cards");
                foreach(int j in new[]{7,9}){
                    using(var frame=Frame(j,690,false,true)){
                        var box=Slots[j];
                        Hold(lens,frame,new Point(box.Left+box.Width/2,box.Top+box.Height/2));
                        var saved=lens.TestBuild.AtPosition(Keys[j]);
                        expect(saved!=null && saved.Get("Life")==(j==9?"75":"63"),"centered card over "+Keys[j]+" after opening inventory");
                        Game.AltDown=false;lens.TestTick();
                        // Reproduce the two mask distances seen on the centered
                        // ring. Of the original 32 bright samples, 15 stay
                        // bright and one more passes only the dim threshold.
                        using(var g=Graphics.FromImage(frame))
                        using(var dim=new SolidBrush(Color.FromArgb(66,66,66))){
                            g.FillRectangle(Brushes.Black,box);
                            g.FillRectangle(Brushes.White,box.Left,box.Top,28,28);
                            g.FillRectangle(dim,box.Left+21,box.Top+21,7,7);
                        }
                        var pointer=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
                        var card=new Rectangle(pointer.X-345,65,Math.Min(692,2560-pointer.X+345),361);
                        expect(lens.TestBuild.Inventory.Snapshot().Read(frame,pointer,card,false).Result==Keys[j],
                            "partially shaded centered ring "+Keys[j]);
                        using(var g=Graphics.FromImage(frame)){
                            g.FillRectangle(Brushes.Black,box);
                            g.FillRectangle(Brushes.Blue,box.Left,390,box.Width,4);
                        }
                        var inv=lens.TestBuild.Inventory.Snapshot();
                        expect(inv.Read(frame,pointer,card,false).Result==null,
                            "a horizontal rule cannot stand in for an occupied "+Keys[j]);
                    }
                }
                using(var panel=Frame(-1,690,false,true)){
                    var inv=lens.TestBuild.Inventory;
                    expect(inv.ScanPanel(panel).Result==10 && !inv.Pending.Contains("rings") && !inv.Pending.Contains("rings2"),
                        "covered tooltip pixels never become a saved ring icon");
                }
            }
            var restored=new Profiles(path).Selected;
            expect(restored.SavedCount==10 && restored.ForRing(1).Saved("rings").Get("Life")=="63" &&
                restored.ForRing(2).Saved("rings").Get("Life")=="75","reload all ten positions");
        }finally{
            Game.AltDown=Game.Mock=false;Game.Fixture=null;
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
        }
    }
}
