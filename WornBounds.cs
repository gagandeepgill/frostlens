using System;
using System.Drawing;

// The OCR crop is always half a screen height wide. Only two complete,
// aligned title rules can override apparent overlap with the hovered slot.
static class WornBounds {
    static bool Edge(Color c){
        return c.G>91 && Math.Abs(c.R-c.B)>19;
    }
    static Rectangle Rule(Bitmap frame,Rectangle card,int y){
        int h=frame.Height,mid=card.Left+card.Width/2;
        if(!Edge(frame.GetPixel(mid,y)))return Rectangle.Empty;
        int left=mid,right=mid;
        while(left>=card.Left && Edge(frame.GetPixel(left,y)))left--;
        while(right<card.Right && Edge(frame.GetPixel(right,y)))right++;
        // Reject clipped endpoints, separators and off-centre panels.
        if(left<card.Left || right>=card.Right || right-left-1<h/3 ||
            Math.Abs(left+1+right-2*mid)>h/25)return Rectangle.Empty;
        return new Rectangle(left+1,y,right-left-1,1);
    }
    public static bool Beside(Bitmap frame,Rectangle card,Rectangle slot){
        int h=frame.Height,pad=h/200;
        Rectangle screen=new Rectangle(Point.Empty,frame.Size);
        if(h<720 || card.Height<h/10 || card.Width<h*49/100 || slot.Width<=0 || slot.Height<=0 ||
            !screen.Contains(card) || !screen.Contains(slot))return false;
        int middle=card.Left+card.Width/2;
        if(slot.Left<middle+h/7 && slot.Right>middle-h/7)return false;
        // A card pushed against the top of the window can show a wider frame
        // line above its title rule. Try each candidate row, but still pair
        // the first lower rule with it and require both ends to agree.
        for(int y=card.Top;y<=card.Top+h/90;y++){
            var top=Rule(frame,card,y);
            if(top.IsEmpty)continue;
            for(int z=top.Top+h/25;z<=top.Top+h/16;z++){
                var bottom=Rule(frame,card,z);
                if(bottom.IsEmpty)continue;
                if(Math.Abs(top.Left-bottom.Left)>h/400 || Math.Abs(top.Right-bottom.Right)>h/400)break;
                return Math.Min(top.Left,bottom.Left)>=slot.Right+pad ||
                    Math.Max(top.Right,bottom.Right)<=slot.Left-pad;
            }
        }
        return false;
    }
}
