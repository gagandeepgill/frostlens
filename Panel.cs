using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;

class PanelView : Glass {
    static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
    public static readonly Color Bg=C("10171D"),Muted=C("B1BECA"),Gold=C("FFDB88"),White=C("F4F2E9"),Ice=C("9CD7F2");
    public static readonly Color[] colors={C("73F5A6"),C("65D9FF"),C("E2A0FF"),C("FFDA72"),C("F7A7A3"),Muted};
    static string[] labels={"Attack","Defense","Utility","Optional","Low fit","Other"};
    Item item;
    bool demo;
    Build profile;
    float scale;
    public bool Compact;
    public PanelView(){
        Text="FrostLens • Gear details";
        BackColor=Bg;DoubleBuffered=true;
    }
    [DllImport("user32.dll")]static extern bool SetLayeredWindowAttributes(IntPtr hwnd,uint key,byte alpha,uint flags);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);SetLayeredWindowAttributes(Handle,0,252,2);
    }
    public const int W=490;
    static bool HasSummary(Item i){return !string.IsNullOrEmpty(i.Summary);}
    static int BodyStart(Item i){return 141+(HasSummary(i)?25:0);}
    public static int CardHeight(Item i,bool compact){
        return BodyStart(i)+(compact?0:28+Math.Min(12,i.Stats.Count)*34+32)+50;
    }
    public void Present(Item value,Rectangle screen,Rectangle card,Point mouse,bool sample,Build build){
        item=value;demo=sample;profile=build;
        int h=CardHeight(value,Compact);
        int room=Math.Max(card.Left-screen.Left,screen.Right-card.Right)-14;
        double target=Math.Max(.85,Math.Min(1.4,screen.Height/1160.0));
        if(!sample && room<W*target && room>=W*.78)target=room/(double)W;
        scale=(float)Math.Min(Math.Min(screen.Width/(W+16.0),(screen.Height-18.0)/h),target);
        var size=new Size((int)Math.Ceiling(W*scale),(int)Math.Ceiling(h*scale));
        var pos=sample?new Rectangle(screen.Left+(screen.Width-size.Width)/2,screen.Top+(screen.Height-size.Height)/2,size.Width,size.Height)
            :Detect.Place(screen,card,size,mouse);
        if(!sample && (pos.Contains(mouse)||pos.IntersectsWith(card))){Hide();return;}
        if(!Visible||Math.Abs(Bounds.Left-pos.Left)>10||Math.Abs(Bounds.Top-pos.Top)>10||Bounds.Size!=pos.Size||Bounds.IntersectsWith(card)||Bounds.Contains(mouse))Bounds=pos;
        if(!Visible)Show();
        Invalidate();
    }
    public static void Label(Graphics g,string s,float x,float y,float max,float sz,Color color,bool bold=false,bool right=false,bool serif=false){
        using(var brush=new SolidBrush(color))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.Trimming=StringTrimming.EllipsisCharacter;
            fmt.FormatFlags=StringFormatFlags.NoWrap;
            if(right)fmt.Alignment=StringAlignment.Far;
            for(float f=sz;f>=13;f--){
                using(var font=new Font(serif?"Cambria":"Segoe UI",f,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){
                    if(f>13 && g.MeasureString(s,font,2000,fmt).Width>max)continue;
                    g.DrawString(s,font,brush,new RectangleF(x,y+(sz-f)*.6f,max,sz+12),fmt);break;
                }
            }
        }
    }
    public static void PaintCard(Graphics g,Item v,Build b,bool sample,bool compact){
        int h=CardHeight(v,compact);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var bg=new SolidBrush(Bg))g.FillRectangle(bg,0,0,W,h);
        using(var grad=new LinearGradientBrush(new Rectangle(1,1,W-2,70),C("1D303B"),Bg,90f))
            g.FillRectangle(grad,1,1,W-2,70);
        using(var border=new Pen(C("716044"))){
            g.DrawRectangle(border,1,1,W-2,h-2);
            g.DrawLine(border,17,BodyStart(v)-1,W-17,BodyStart(v)-1);
        }
        Label(g,b.Name.ToUpperInvariant(),18,12,335,14,Ice,true);
        Label(g,sample?"SAMPLE":"FROSTLENS",357,12,114,13,Muted,true,true);
        Label(g,v.Name,17,35,280,24,White,true,false,true);
        Label(g,v.Name==v.Base?v.Slot.ToUpperInvariant():v.Base,292,42,180,16,Muted,false,true,true);
        if(HasSummary(v))Label(g,v.Summary,18,68,454,16,Muted,false,false,true);
        int y=BodyStart(v)-65;
        bool off=v.State=="Off build";
        Color signal=v.State=="Strong fit"?C("8FE3BE"):v.Matched>0?Gold:Muted;
        Label(g,v.State,18,y,175,20,signal,true);
        if(!off)Label(g,v.Matched+" of "+v.Targets.Length+" priorities seen",205,y+3,266,16,White,false,true);
        var missing=v.Targets.Where(t=>!t.Hit).Select(t=>t.Name).ToList();
        string summary=off?"Outside the selected gear types":missing.Count>0?"Check for   "+string.Join("  ·  ",missing):"All listed priorities found. Compare the rolls.";
        Label(g,summary,18,y+32,455,16,White);
        y=BodyStart(v);
        if(!compact){
            Label(g,"BUILD FIT",18,y+7,82,13,Muted,true);
            Label(g,"MODIFIER",107,y+7,220,13,Muted,true);
            Label(g,"EST. TIER / RANGE",335,y+7,136,13,Muted,true,true);
            y+=28;
            foreach(var s in v.Stats.Take(12)){
                int k=(int)s.Kind;
                var color=colors[k];
                if(s.Matches){
                    using(var brush=new SolidBrush(C("29251F")))g.FillRectangle(brush,9,y,W-18,33);
                    Marks.Diamond(g,23,y+17,5,color);
                }
                Label(g,s.Matches?"Target":labels[k],s.Matches?36:18,y+7,80,14,color,s.Matches);
                Label(g,s.Text,107,y+7,s.Detail==""?363:245,17,s.Matches?color:White,false,false,true);
                Label(g,s.Detail,353,y+8,118,14,Muted,false,true);
                y+=34;
            }
            Label(g,v.Stats.Count>12?"More modifiers visible in game":"Estimated from visible rolls   ·   T1 is strongest",18,y+7,455,14,Muted);
            y+=32;
        }
        using(var focus=new SolidBrush(C("192830")))g.FillRectangle(focus,1,y+1,W-2,47);
        Label(g,v.Focus,18,y+13,455,16,Ice,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(item==null)return;
        e.Graphics.ScaleTransform(scale,scale);
        PaintCard(e.Graphics,item,profile,demo,Compact);
    }
}
