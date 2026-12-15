using System;
using System.Drawing;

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
    public static void Run(Action<bool,string> expect){
        // Independent rectangles from the 2560 x 1369 layout. The bottom
        // padding crosses the icon even when the visible text ends above it.
        var boxes=new[]{new Rectangle(1909,447,123,122),new Rectangle(2241,447,122,122),
            new Rectangle(2075,516,123,52),new Rectangle(1977,363,56,56),new Rectangle(2241,363,56,56),
            new Rectangle(2241,279,56,56)};
        Cropped(expect,boxes);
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
            expect(new Inventory().Read(frame,p,card,false).Result==null,"no centered slot without previous scan "+keys[j]);
            using(var g=Graphics.FromImage(frame))Paint(g,box,29,22);
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"ignore changed "+keys[j]);
            using(var g=Graphics.FromImage(frame))Paint(g,box,0,0);
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"ignore empty "+keys[j]);
            using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Gold,box.Left,p.Y-4,box.Width,8);
            expect(inv.Snapshot().Read(frame,p,card,false).Result==null,"ignore a bright rule over "+keys[j]);
        }
    }
}
