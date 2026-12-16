using System;
using System.Drawing;
using System.IO;

static class CenteredSlotChecks {
    static void Paint(Graphics g,Rectangle box,int start,int count){
        g.FillRectangle(Brushes.Black,box);
        for(int i=0;i<64;i++){
            int bit=(i*17)%64;
            if(bit<start || bit>=start+count)continue;
            int x=box.Left+(2*(i%8)+1)*box.Width/16;
            int y=box.Top+(2*(i/8)+1)*box.Height/16;
            g.FillRectangle(Brushes.Silver,x-2,y-2,5,5);
        }
    }
    static Bitmap Panel(){
        var frame=new Bitmap(2560,1369);
        using(var g=Graphics.FromImage(frame))
        using(var font=new Font("Georgia",24,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.Clear(Color.Black);
            g.FillRectangle(Brushes.Wheat,1980,67,315,44);
            g.DrawString("INVENTORY",font,Brushes.Black,2138,89,fmt);
            g.FillEllipse(Brushes.DarkRed,2498,70,34,34);
        }
        return frame;
    }
    static void DimPair(Graphics g,Rectangle box,int bit,int level){
        using(var dim=new SolidBrush(Color.FromArgb(level,level,level))){
            for(int i=0;i<64;i++){
                int n=(i*17)%64;
                if(n!=bit && n!=bit+1)continue;
                g.FillRectangle(dim,box.Left+(2*(i%8)+1)*box.Width/16-2,
                    box.Top+(2*(i/8)+1)*box.Height/16-2,5,5);
            }
        }
    }
    // Reproduce a crop with one whole neighbor and an unreadable title.
    static void Cropped(Action<bool,string> expect,Rectangle[] boxes){
        int[] index={0,1,1,4,5};
        var cards=new[]{new Rectangle(1627,0,692,498),new Rectangle(1900,0,660,494),
            new Rectangle(1900,0,660,495),new Rectangle(1834,0,692,500),new Rectangle(1922,0,638,428)};
        var keys=new[]{"gloves","boots","boots","rings2","amulets"};
        for(int j=0;j<keys.Length;j++)using(var frame=Panel()){
            var box=boxes[index[j]];var card=cards[j];
            var p=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
            var inv=new Inventory();
            using(var g=Graphics.FromImage(frame)){
                for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,24);
                Paint(g,box,0,j==4?23:j==3?26:22);
                if(j==1 || j==2)Paint(g,new Rectangle(1811,163,125,256),7,20);
            }
            expect(inv.ScanPanel(frame).Result==10,"verify initial panel "+j);
            using(var g=Graphics.FromImage(frame)){
                g.FillRectangle(Brushes.Black,card.Left,0,card.Width,box.Top);
                if(j<3){
                    g.FillRectangle(Brushes.Wheat,1980,67,315,44);
                    g.FillEllipse(Brushes.DarkRed,2498,70,34,34);
                }
                if(j==1){Paint(g,box,3,24);DimPair(g,box,28,80);}
                if(j==2){Paint(g,box,2,22);DimPair(g,box,0,73);}
                if(j==4){Paint(g,box,4,25);DimPair(g,box,0,83);}
            }
            expect(inv.Snapshot().Read(frame,p,card,false).Result==keys[j],"visible portions support "+keys[j]+" "+j);
            using(var hidden=(Bitmap)frame.Clone()){
                using(var g=Graphics.FromImage(hidden))g.FillRectangle(Brushes.Black,boxes[2]);
                expect(inv.Snapshot().Read(hidden,p,card,false).Result==null,"insufficient remaining panel evidence "+j);
            }
            using(var g=Graphics.FromImage(frame)){
                if(j>=3)g.FillRectangle(Brushes.Black,boxes[0]);
                g.FillRectangle(Brushes.Black,boxes[j==1 || j==2?0:1]);
                g.FillRectangle(Brushes.Black,1811,163,125,256);
            }
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"reject one neighbor alone "+j);
        }
    }
    // Owner, 15 Dec 2026: the last seen worn icons are kept on disk, so the
    // first Alt after a restart can prove the inventory from three unchanged
    // neighbours even when the amulet's card covers the heading.
    static void Remembered(Action<bool,string> expect,Rectangle[] boxes){
        string file=Path.Combine(Path.GetTempPath(),"frostlens-panel-"+Guid.NewGuid().ToString("N")+".tsv");
        string saved=Inventory.MemoryFile;
        try{
            Inventory.MemoryFile=file;Inventory.ForgetMemory();
            var box=boxes[5];var card=new Rectangle(1922,0,638,286);
            var p=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
            using(var frame=Panel()){
                using(var g=Graphics.FromImage(frame)){
                    for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,18+n);
                    Paint(g,box,0,25);
                }
                expect(new Inventory().ScanPanel(frame).Result==10,"memory: verified inventory");
                expect(File.Exists(file),"memory: worn icons kept on disk");
                using(var g=Graphics.FromImage(frame)){
                    Paint(g,box,29,22);
                    g.FillRectangle(Brushes.Black,card.Left,card.Top,card.Width,box.Top-card.Top);
                    g.FillRectangle(Brushes.Black,2490,60,60,60);
                }
                // A restart: nothing seen this session, a new amulet worn.
                Inventory.ForgetMemory();
                var restarted=new Inventory();
                expect(restarted.Read(frame,p,card,false).Result=="amulets","memory: first Alt after a restart names a new amulet");
                expect(restarted.Pending.Count==0,"memory never flags a slot");
                Inventory.MemoryFile=null;Inventory.ForgetMemory();
                expect(new Inventory().Read(frame,p,card,false).Result==null,"no memory and a covered heading: retry, never a guess");
                File.WriteAllText(file,"amulets\tzz\tnot a number\n");
                Inventory.MemoryFile=file;Inventory.ForgetMemory();
                expect(new Inventory().Read(frame,p,card,false).Result==null,"an unreadable memory file is ignored");
                using(var g=Graphics.FromImage(frame))for(int n=0;n<3;n++)Paint(g,boxes[n],40+n,12);
                File.Delete(file);Inventory.ForgetMemory();
                using(var clean=Panel()){
                    using(var g=Graphics.FromImage(clean)){for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,18+n);Paint(g,box,0,25);}
                    new Inventory().ScanPanel(clean).Wait();
                }
                Inventory.ForgetMemory();
                expect(new Inventory().Read(frame,p,card,false).Result==null,"memory: changed neighbours prove nothing");
            }
        }finally{
            Inventory.MemoryFile=saved;Inventory.ForgetMemory();
            try{File.Delete(file);File.Delete(file+".tmp");}catch(Exception){}
        }
    }
    // Owner, 16 Dec 2026: new Nemesis Track Cinched Boots never saved. With
    // advanced mods the boots card is about 920 px wide at 2560 x 1369; the
    // game pushes it left to end at the window edge, and it hides the
    // heading, the close button, the rings and the amulet. Detect's 692 px
    // box sits on the title centre, far left of the boots.
    static void PushedLeft(Action<bool,string> expect,Rectangle[] boxes){
        var box=boxes[1];
        var p=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
        Func<int,int,Bitmap> covered=(left,right)=>{
            var frame=Panel();
            using(var g=Graphics.FromImage(frame)){
                for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,24);
                Paint(g,box,30,24);
                // Lit inventory art beside the card: its edge is measurable.
                using(var art=new SolidBrush(Color.FromArgb(90,90,90))){
                    g.FillRectangle(art,left-240,65,240,380);
                    if(right<frame.Width)g.FillRectangle(art,right,65,frame.Width-right,380);
                }
                g.FillRectangle(Brushes.Black,left,65,right-left,380);
            }
            return frame;
        };
        Func<int,int,Rectangle> card=(left,right)=>new Rectangle((left+right)/2-346,65,692,380);
        var inv=new Inventory();
        using(var old=Panel()){
            using(var g=Graphics.FromImage(old)){for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,24);Paint(g,box,0,22);}
            expect(inv.ScanPanel(old).Result==10,"pushed card: old boots seen");
            using(var frame=covered(1640,2560))
                expect(inv.Snapshot().Read(frame,p,card(1640,2560),false).Result==null,
                    "pushed card: new boots before an I stay unclear");
        }
        using(var swapped=Panel()){
            using(var g=Graphics.FromImage(swapped)){for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,24);Paint(g,box,30,24);}
            expect(inv.ScanPanel(swapped).Result==10 && inv.Pending.Contains("boots"),"pushed card: I sees the new boots");
        }
        using(var frame=covered(1640,2560))
            expect(inv.Snapshot().Read(frame,p,card(1640,2560),false).Result=="boots",
                "pushed card: wide boots card at the window edge names the boots");
        using(var frame=covered(1640,2400))
            expect(inv.Snapshot().Read(frame,p,card(1640,2400),false).Result==null,
                "pushed card: a card that stops short of the edge is not over the boots");
        using(var frame=covered(1640,2560)){
            using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Black,boxes[2]);
            expect(inv.Snapshot().Read(frame,p,card(1640,2560),false).Result==null,
                "pushed card: one neighbour and the boots are not enough");
        }
    }
    public static void Run(Action<bool,string> expect){
        // Independent rectangles from the 2560 x 1369 layout. The bottom
        // padding crosses the icon even when the visible text ends above it.
        var boxes=new[]{new Rectangle(1909,447,123,122),new Rectangle(2241,447,122,122),
            new Rectangle(2075,516,123,52),new Rectangle(1977,363,56,56),new Rectangle(2241,363,56,56),
            new Rectangle(2241,279,56,56)};
        Cropped(expect,boxes);
        Remembered(expect,boxes);
        PushedLeft(expect,boxes);
        var cards=new[]{new Rectangle(1627,120,692,378),new Rectangle(1902,120,658,375),
            new Rectangle(1793,120,692,553),new Rectangle(1660,0,692,426),new Rectangle(1834,0,692,428),
            new Rectangle(1922,0,638,286)};
        var keys=new[]{"gloves","boots","belts","rings","rings2","amulets"};
        int[] before={22,23,24,27,26,25},after={22,24,24,28,26,25},shared={22,20,24,12,26,25};
        for(int j=0;j<keys.Length;j++)using(var frame=Panel()){
            var box=boxes[j];var card=cards[j];
            var p=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
            var inv=new Inventory();
            using(var g=Graphics.FromImage(frame)){
                if(j>=3)for(int n=0;n<3;n++)Paint(g,boxes[n],n*4,18+n);
                Paint(g,box,0,before[j]);
            }
            expect(inv.ScanPanel(frame).Result==10,"establish inventory before "+keys[j]);
            using(var g=Graphics.FromImage(frame)){
                Paint(g,box,before[j]-shared[j],after[j]);
                // A single additional dim sample in the left ring gives
                // the measured 31 normal and 30 dim disagreements.
                if(j==3)using(var dim=new SolidBrush(Color.FromArgb(90,90,90))){
                    int i=46; // Sample 46 maps to bit 14, just before the bright range.
                    g.FillRectangle(dim,box.Left+(2*(i%8)+1)*box.Width/16-2,
                        box.Top+(2*(i/8)+1)*box.Height/16-2,5,5);
                }
                g.FillRectangle(Brushes.Black,card.Left,card.Top,card.Width,box.Top-card.Top);
                if(j>=4)g.FillRectangle(Brushes.Black,2490,60,60,60);
            }
            expect(inv.Snapshot().Read(frame,p,card,false).Result==keys[j],"centered tooltip confirms "+keys[j]);
            expect(inv.Snapshot().Read(frame,new Point(p.X,820),card,false).Result==null,"ignore backpack below "+keys[j]);
            expect(inv.Snapshot().Read(frame,new Point(355,p.Y),card,false).Result==null,"ignore stash beside "+keys[j]);
            using(var hidden=(Bitmap)frame.Clone()){
                using(var g=Graphics.FromImage(hidden)){
                    g.FillRectangle(Brushes.Black,1960,60,600,60);
                    if(j>=3)g.FillRectangle(Brushes.Black,boxes[0]);
                }
                expect(inv.Snapshot().Read(hidden,p,card,false).Result==null,"insufficient panel evidence for "+keys[j]);
            }
            // Owner, 15 Dec 2026: with the inventory proven (heading, or three
            // neighbours seen before) the item's own old icon is not needed.
            // A belt keeps its icon rule. The rings' heading is dimmed under
            // the card, so only the slot named is checked there.
            var fresh=new Inventory().Read(frame,p,card,false).Result;
            if(keys[j]=="belts" || j>=4)expect(fresh==null,"no centered "+keys[j]+" without a heading or previous scan");
            else if(j==3)expect(fresh==null || fresh==keys[j],"a fresh centered "+keys[j]+" names no other slot");
            else expect(fresh==keys[j],"heading alone confirms a centered "+keys[j]);
            using(var g=Graphics.FromImage(frame))Paint(g,box,29,22);
            var changed=inv.Snapshot().Read(frame,p,card,false).Result;
            if(keys[j]=="belts")expect(changed==null,"ignore changed belts");
            else expect(changed==keys[j],"a newly worn "+keys[j]+" is recognised on its first Alt");
            using(var g=Graphics.FromImage(frame))Paint(g,box,0,0);
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"ignore empty "+keys[j]);
            using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Gold,box.Left,p.Y-4,box.Width,8);
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"ignore a bright rule over "+keys[j]);
        }
    }
}
