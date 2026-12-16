using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Collections.Generic;

// Locate groups of periwinkle glyphs arranged about a common center on a dark card.
static class Detect {
    class Band {
        public int X,Y,Score;
        public Band(int x,int y,int score){X=x;Y=y;Score=score;}
    }
    public static Rectangle Crop(Rectangle game,Point mouse,bool pair=false){
        // Two wide comparison cards can extend well past the opposite half of the screen.
        int r=game.Height*(pair?16:11)/10;
        return Rectangle.Intersect(game,new Rectangle(mouse.X-r,mouse.Y-game.Height,2*r,2*game.Height));
    }
    public static Rectangle Single(Bitmap bmp,Point mouse,int h){
        return Locate(bmp,mouse,h,true);
    }
    public static Rectangle Find(Bitmap bmp,Point mouse,int h,params Rectangle[] exclude){
        return Locate(bmp,mouse,h,false,exclude);
    }
    static unsafe Rectangle Locate(Bitmap bmp,Point mouse,int h,bool single,params Rectangle[] exclude){
        var bits=bmp.LockBits(new Rectangle(Point.Empty,bmp.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            int w=bmp.Width, height=bmp.Height;
            int stride=bits.Stride;
            byte* first=(byte*)bits.Scan0;
            int step=Math.Max(2,h/440), gap=h/32, unit=Math.Max(3,h/130);
            var bands=new List<Band>();
            for(int y=1;y<height;y+=step){
                byte* row=first+y*stride;
                int left=0,last=-gap,count=0;
                for(int x=0;x<w;x+=2){
                    byte* px=row+x*4;
                    int b=px[0],g=px[1],r=px[2];
                    if(b>=126 && b-g>30 && b-r>26 && Math.Abs(g-r)<27 && g>60){
                        if(count==0)left=x;
                        last=x;
                        count++;
                    }
                    if(count!=0 && (x-last>=gap || x>=w-2)){
                        if(count>=unit/2 && last-left>h/21 && last-left<h*0.68 && count*4<last-left+10){
                            int mid=(left+last)/2,dark=0;
                            for(int t=mid-h/8;t<mid+h/8;t+=step)
                                if(t>=0&&t<w&&row[4*t+1]<68)dark++;
                            if(dark>h/(step*9))bands.Add(new Band(mid,y,count));
                        }
                        count=0;
                    }
                }
            }
            if(bands.Count<2||bands.Count>1100)return Rectangle.Empty;
            int best=0,strongest=0;
            Band seed=null;
            double reach=exclude.Length==0 ? .83 : 1.1;
            foreach(var b in bands){
                if(Math.Abs(b.X-mouse.X)>h*reach||Math.Abs(b.Y-mouse.Y)>h*.74)continue;
                int score=0;
                foreach(var c in bands)
                    if(Math.Abs(b.X-c.X)<h/30&&Math.Abs(b.Y-c.Y)<h*.18)score+=c.Score;
                score-=Math.Abs(b.X-mouse.X)/8+Math.Abs(b.Y-mouse.Y)/15;
                // The strongest place anywhere in reach is the first card.
                strongest=Math.Max(strongest,score);
                if(exclude.Any(r=>Math.Abs(b.X-(r.Left+r.Width/2))<h*.26))continue;
                if(score>best){best=score;seed=b;}
            }
            if(seed==null||best<h/55)return Rectangle.Empty;
            // A second or third card is an item of the same kind, so its blue
            // rows score in the same range as the first card's (lowest seen:
            // 0.31 of it, a short quiver beside a long one). Blue light on the
            // ground, such as the waypoint circle under the character, scores
            // far less: 37 against a worn ring's 1460 (16 Dec 2026, Shift on a
            // worn ring took it as a second card). Magic cards have no bright
            // title rule, so the score is what tells them apart.
            // A magic card with one short modifier scores lower still (16 Dec
            // 2026: Pious Leggings, one blue row, 177 against a six-row rare's
            // 1996, 0.089), but its row is text: blue on several sampled rows in
            // a row. The glow's dotted strips are never that tall.
            if(exclude.Length>0 && best*8<strongest && !TextRow(bands,seed,h,step))return Rectangle.Empty;
            var group=bands.Where(b=>Math.Abs(b.X-seed.X)<h/27&&Math.Abs(b.Y-seed.Y)<h*.34).ToList();
            int center=group.OrderBy(p=>p.X).ElementAt(group.Count/2).X;
            int top=seed.Y,bottom=seed.Y;
            for(int i=0;i<2;i++){
                foreach(var b in group)if(b.Y-bottom<h/17 && top-b.Y<h/17){bottom=Math.Max(bottom,b.Y);top=Math.Min(top,b.Y);}
                group.Reverse();
            }
            // A magic item's name is blue like its modifiers, and its grey base,
            // properties and requirements leave a gap wider than h/17. A lone blue
            // line with blue rows below it on the same card is that name: join
            // them, or the box ends at the name and misses the card (15 Dec 2026:
            // a magic amulet and quiver read only the screen above the card).
            if(bottom-top<h/30){
                var below=group.Where(b=>b.Y>bottom && b.Y-bottom<h*.17).OrderBy(b=>b.Y).ToList();
                if(below.Count>0){
                    foreach(var b in below)if(b.Y-bottom<h/17 || b==below[0])bottom=Math.Max(bottom,b.Y);
                }
            }
            // Extend the blue anchor across nearby cyan and gold modifier rows.
            // A cluster of gold lines can separate two sections by more than h/17.
            for(int dir=-1;dir<=1;dir+=2){
                int at=dir<0?top:bottom;
                int last=at;
                for(int y=at;y>0&&y<height&&Math.Abs(y-last)<h/22;y+=dir){
                    byte* row=first+y*stride;
                    int left=-1,right=-1,n=0;
                    for(int x=Math.Max(0,center-h/5);x<Math.Min(w,center+h/5);x+=2){
                        byte* p=row+4*x;
                        if(Math.Max(p[0],p[2])<145 || !Marks.Glyph(Color.FromArgb(p[2],p[1],p[0])))continue;
                        if(left<0)left=x;
                        right=x;n++;
                    }
                    if(n<h/75||right-left<h/14||Math.Abs((left+right)/2-center)>h/35||n*3>right-left)continue;
                    last=y;
                }
                if(dir<0)top=last;else bottom=last;
            }
            int yStart=Math.Max(0,top-h*31/100);
            // Find the colored horizontal edge of the title banner.
            int edge=0,lower=0,upper=0;
            for(int y=top-h/16;y>=yStart;y--){
                int bright=0;
                byte* row=first+y*stride;
                for(int x=Math.Max(0,center-h/6);x<Math.Min(w,center+h/6);x+=3){
                    byte* p=row+4*x;
                    if(p[1]>91 && (p[2]>p[0]+19||p[0]>p[2]+20))bright++;
                }
                if(bright<=h/12)continue;
                edge=y;
                // The nearest pair of title rules is stronger evidence than an
                // inventory heading or another panel above it. Keep the full
                // comparison crop for captions above the equipped item.
                if(!single)continue;
                if(lower==0 || lower-y>h/16)lower=y;
                else if(lower-y>=h/25){upper=y;break;}
            }
            if(upper>0)yStart=Math.Max(0,upper-h/130);
            else if(edge>0)yStart=Math.Max(0,edge-h/18);
            int half=(int)(h*.253);
            int end=Math.Min(height,bottom+h/65);
            // Gold and tinted final rolls can outlast the last blue glyph.
            // Stop at a bright edge or a change of background below the item.
            if(single && center>=h/6 && center+h/6<w){
                int limit=Math.Min(height,bottom+h/17);
                for(;end<limit;end++){
                    byte* row=first+end*stride;
                    int dark=0;
                    for(int i=-8;i<=8;i++)if(row[4*(center+i*h/48)+1]<42)dark++;
                    if(dark<5)break;
                }
            }
            return Rectangle.Intersect(new Rectangle(0,0,w,height),Rectangle.FromLTRB(center-half,yStart,center+half,end));
        }finally{bmp.UnlockBits(bits);}
    }
    // A row of text near the seed: blue bands on three sampled rows one after
    // another, centred within h/30 of each other. Glyphs are at least h/90
    // tall, so a row of text spans three or more sampled rows at any size.
    static bool TextRow(List<Band> bands,Band seed,int h,int step){
        var near=bands.Where(c=>Math.Abs(seed.X-c.X)<h/30&&Math.Abs(seed.Y-c.Y)<h*.18).ToList();
        return near.Any(c=>Enumerable.Range(1,2).All(i=>near.Any(d=>d.Y==c.Y+i*step&&Math.Abs(d.X-c.X)<h/30)));
    }
    // The card's top: the coloured title rule Locate found, h/18 below the
    // box it returns, or anywhere in that room when the box was clamped at
    // the window top. -1 when no rule is there.
    public static unsafe int Top(Bitmap frame,Rectangle card){
        int h=frame.Height,w=frame.Width;
        if(card.IsEmpty)return -1;
        int center=card.Left+card.Width/2,at=card.Top+h/18;
        var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            byte* first=(byte*)bits.Scan0;
            int from=card.Top==0?0:at-1;
            for(int y=from;y<=at+1;y++){
                if(y<0 || y>=h)continue;
                byte* row=first+y*bits.Stride;
                int bright=0;
                for(int x=Math.Max(0,center-h/6);x<Math.Min(w,center+h/6);x+=3){
                    byte* p=row+4*x;
                    if(p[1]>91 && (p[2]>p[0]+19||p[0]>p[2]+20))bright++;
                }
                if(bright>h/12)return y;
            }
            return -1;
        }finally{frame.UnlockBits(bits);}
    }
    // The game sizes a card to its longest line, but Locate gives every card
    // the same width about its center. Measure the real left and right edges
    // of the card's dark background on the same capture: walk outward column
    // by column until the card's border line, or until the share of dark
    // pixels falls well below the share just inside the detected box. Only ever widens, never past 0.80 h, and
    // keeps the input edge when the inside is not dark enough to compare.
    // Two cards side by side are both dark: never cross into the other card.
    public static unsafe Rectangle Body(Bitmap frame,Rectangle card,Rectangle other=default(Rectangle)){
        int h=frame.Height,w=frame.Width;
        if(card.IsEmpty || card.Width<h/10)return card;
        int top=card.Top+h/22,bottom=card.Bottom-h/60;
        if(bottom-top<h/20)return card;
        var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            int rowStep=Math.Max(2,h/300),reach=Math.Max(0,(int)(h*.80)-card.Width);
            byte* scan=(byte*)bits.Scan0;
            int stride=bits.Stride;
            Func<int,int,bool> dark=(x,y)=>{
                byte* p=scan+y*stride+4*x;
                return p[1]<42 && p[0]<60 && p[2]<60;
            };
            int left=card.Left,right=card.Right;
            var rows=new List<int>();
            Func<int,int> share=x=>{
                int n=0;
                foreach(int y in rows)if(dark(x,y))n++;
                return rows.Count==0?0:n*100/rows.Count;
            };
            for(int dir=-1;dir<=1;dir+=2){
                int edge=dir<0?card.Left:card.Right-1;
                // Measure only on rows where the card is dark just inside this
                // edge: Detect's box can run past the card's top or bottom.
                rows.Clear();
                for(int y=top;y<bottom;y+=rowStep){
                    int n=0;
                    for(int i=1;i<=4;i++)if(dark(edge-dir*i*h/120,y))n++;
                    if(n>=3)rows.Add(y);
                }
                if(rows.Count*rowStep<h/20)continue;
                // The inside reference: a few columns just inside the edge.
                int inside=0;
                for(int i=1;i<=4;i++)inside+=share(edge-dir*i*h/120);
                inside/=4;
                if(inside<70)continue;
                int limit=dir<0?Math.Max(0,card.Left-reach):Math.Min(w-1,card.Right-1+reach);
                int open=limit;
                if(!other.IsEmpty && dir<0 && other.Right<=card.Left)limit=Math.Max(limit,other.Right);
                if(!other.IsEmpty && dir>0 && other.Left>=card.Right)limit=Math.Min(limit,other.Left-1);
                bool clamped=limit!=open;
                // A column that is almost never dark down the card is its
                // border line; elsewhere four columns in a row must drop.
                int last=edge,low=0;
                bool ended=false;
                for(int x=edge+dir;dir<0?x>=limit:x<=limit;x+=dir){
                    int column=share(x);
                    if(column>=inside-15){last=x;low=0;}
                    else if(column<=15 || ++low>=4){ended=true;break;}
                }
                // A drop in the last few columns of the frame is the frame, not the card.
                if(ended && (last<=h/100 || last>=w-1-h/100))ended=false;
                // Dark all the way to the reach limit (an empty backpack grid
                // behind the card) is no edge: keep Detect's. The other card
                // and a frame edge close by are real ends.
                if(!ended && !clamped && Math.Abs(last-edge)>h/40)continue;
                if(dir<0)left=Math.Min(left,last);else right=Math.Max(right,last+1);
            }
            if(right-left>h*.80)return card;
            return Rectangle.FromLTRB(left,card.Top,right,card.Bottom);
        }finally{frame.UnlockBits(bits);}
    }
    public static Rectangle Place(Rectangle game,Rectangle card,Size size,Point p){
        int gap=12;
        int left=card.Left-size.Width-gap,right=card.Right+gap;
        bool preferLeft=card.Left-game.Left>game.Right-card.Right;
        int x=preferLeft?left:right;
        if(new Rectangle(x,game.Top,size.Width,game.Height).Contains(p)){
            if(preferLeft&&right+size.Width<=game.Right)x=right;
            else if(!preferLeft&&left>=game.Left)x=left;
            else x=preferLeft?p.X-size.Width-gap:p.X+gap;
        }
        return new Rectangle(Math.Max(game.Left,Math.Min(x,game.Right-size.Width)),Math.Max(game.Top,Math.Min(card.Top,game.Bottom-size.Height)),size.Width,size.Height);
    }
}
