using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Globalization;

sealed class PreviewCanvas : Control {
    public const int W=1040,H=560;
    static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
    static readonly Color paper=C("F6F0DE"),sub=C("C4CCC9"),dim=C("A6B6B8"),gold=C("E8C486"),
        edge=C("7F6847"),line=C("334249"),green=C("88EDBC"),red=C("FFA997"),blue=C("A2DFFA"),amber=C("FFCD79");
    Graphics g;
    Comparison card;
    int mode;
    Gear found{get{return card.Found;}}
    Gear worn{get{return card.Worn;}}
    Color signal{get{return card.Result==Advice.Better?green:card.Result==Advice.Check?amber:card.Result==Advice.Keep?red:blue;}}
    Color diff(int i){return worn==null||card.Delta[i]==0?sub:card.Delta[i]>0?green:red;}
    public PreviewCanvas(){
        DoubleBuffered=true;AccessibleRole=AccessibleRole.StaticText;
        BackColor=C("101619");SetStyle(ControlStyles.ResizeRedraw,true);
    }
    public void Set(int style,Comparison value){
        card=value;mode=style;AccessibleName=card.Readout();Invalidate();
    }
    public int Cropped;
    void TextAt(string s,int x,int y,int w,int h,float size,Color ink,bool bold=false,bool serif=false,int align=0){
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.LineAlignment=StringAlignment.Center;fmt.Alignment=(StringAlignment)align;
            fmt.Trimming=StringTrimming.EllipsisWord;fmt.FormatFlags=StringFormatFlags.LineLimit;
            using(var brush=new SolidBrush(ink))
            for(float pt=size;pt>=13;pt-=.5f){
                using(var font=new Font(serif?"Cambria":"Segoe UI",pt,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){
                    var measure=g.MeasureString(s,font,w,fmt);
                    if(measure.Height>h+1 && pt>13)continue;
                    if(measure.Height>h+1){Cropped++;Console.WriteLine("Does not fit: "+s);}
                    g.DrawString(s,font,brush,new RectangleF(x,y,w,h),fmt);return;
                }
            }
        }
    }
    void Rule(int x,int y,int end,Color c){
        using(var p=new Pen(c,1))g.DrawLine(p,x,y,end,y);
    }
    void Block(int x,int y,int w,int h,Color c){
        using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);
    }
    void Frame(int x,int y,int w,int h,bool accent){
        var rect=new Rectangle(x,y,w,h);
        using(var fill=new LinearGradientBrush(rect,accent?C("1A292D"):C("171C20"),C("0D1317"),90f))
        using(var stroke=new Pen(accent?edge:C("536168"))){
            g.FillRectangle(fill,rect);g.DrawRectangle(stroke,rect);
        }
        foreach(int left in new[]{x,x+w})foreach(int top in new[]{y,y+h}){
            int sx=left==x?1:-1,sy=top==y?1:-1;
            using(var pen=new Pen(accent?gold:dim,1.5f)){
                g.DrawLines(pen,new[]{new Point(left+sx*16,top+sy*4),new Point(left+sx*4,top+sy*4),new Point(left+sx*4,top+sy*16)});
            }
        }
    }
    void Motif(int x,int y,float scale){
        var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        using(var pen=new Pen(gold,1.7f))
        using(var fill=new SolidBrush(C("274249"))){
            var outline=new[]{new Point(0,-23),new Point(16,-8),new Point(12,9),new Point(0,23),new Point(-12,9),new Point(-16,-8)};
            g.FillPolygon(fill,outline);g.DrawPolygon(pen,outline);
            g.DrawLines(pen,new[]{new Point(-16,-8),new Point(0,-3),new Point(16,-8)});
            g.DrawLines(pen,new[]{new Point(-9,0),new Point(0,8),new Point(9,0)});
            g.DrawLine(pen,0,-23,0,23);
        }
        g.Restore(save);
    }
    void Verdict(int x,int y,int w,bool full){
        using(var pen=new Pen(signal,3){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            g.DrawEllipse(pen,x+1,y+6,35,35);
            if(card.Result==Advice.Better)g.DrawLines(pen,new[]{new Point(x+10,y+23),new Point(x+16,y+29),new Point(x+27,y+17)});
            else if(card.Result==Advice.Check){g.DrawLine(pen,x+18,y+15,x+18,y+25);g.DrawLine(pen,x+18,y+31,x+18,y+31.5f);}
            else if(card.Result==Advice.Compare)TextAt("?",x+1,y+4,35,36,24,signal,true,true,1);
            else g.DrawLine(pen,x+11,y+23,x+26,y+23);
        }
        TextAt(card.Verdict,x+52,y-2,w-52,50,full?38:33,signal,false,true);
    }
    void Heading(string title){
        Motif(45,35,.7f);TextAt("F R O S T L E N S",68,20,155,30,16,gold,true);
        TextAt("Ice Shot   /   "+title,227,20,520,30,17,paper);
        TextAt("SAMPLE COMPARISON",769,20,238,30,14,dim,true,false,2);
    }
    string[] Mods(){
        return found.Boots?new[]{found.Value(0)+" increased movement speed","+"+found.Value(1)+" to maximum life","+"+found.Value(2)+" to fire resistance"}:
            new[]{"+"+found.Value(1)+" to projectile skill levels",found.Stats[2]>0?"Bow attacks fire an additional arrow":"No extra arrow","50% reduced projectile range"};
    }
    void Inline(){
        Heading("On hover");
        Frame(190,68,660,134,true);
        TextAt(worn==null?"NO EQUIPPED ITEM SAVED":"COMPARED WITH   /   "+worn.Name.ToUpperInvariant(),216,78,606,22,14,gold,true);
        Verdict(216,100,606,false);
        string reason=worn==null?card.Tip:card.Reason;
        if(!found.Boots && worn!=null && card.Delta[0]!=0 && card.Delta[1]==0 && card.Delta[2]==0)
            reason="Physical damage per second goes from "+worn.Value(0)+" to "+found.Value(0)+" ("+card.Change(0)+").\nSkill levels and arrow count stay the same.";
        if(card.Result==Advice.Check)reason=reason.Replace(", but ",",\nbut ");
        TextAt(reason,218,145,608,49,18,paper);
        Frame(190,210,660,327,false);
        var banner=new Rectangle(196,216,648,83);
        using(var b=new LinearGradientBrush(banner,C("453625"),C("211D18"),90f))g.FillRectangle(b,banner);
        Rule(197,299,842,edge);
        Motif(233,257,.78f);Motif(807,257,.78f);
        TextAt(found.Name,248,222,544,38,31,C("FFE493"),false,true,1);
        TextAt(found.Type,248,260,544,30,22,gold,false,true,1);
        if(found.Boots){
            TextAt("Evasion rating    279",213,314,614,51,22,paper,false,true,1);
        }else{
            TextAt("Physical damage    "+found.Low+" – "+found.High,213,313,614,30,21,paper,false,true,1);
            TextAt("Attacks per second    "+found.Speed.ToString("0.00",CultureInfo.InvariantCulture),213,343,614,30,21,paper,false,true,1);
        }
        Rule(314,390,504,edge);Rule(536,390,726,edge);Motif(520,390,.4f);
        var mods=Mods();
        for(int n=0;n<3;n++){
            int row=found.Boots?n:(n+1)%3;
            int y=408+38*n;
            TextAt(mods[n],228,y,584,32,22,C("C2CAFF"),false,true,1);
            if(worn!=null && (found.Boots||row!=0) && card.Delta[row]!=0)
                TextAt(card.Change(row),733,y,88,32,16,diff(row),true,false,2);
        }
    }
    void Item(){
        Frame(32,73,385,455,false);
        int center=225;
        var head=new Rectangle(38,79,373,87);
        using(var b=new LinearGradientBrush(head,C("413424"),C("211F1B"),90f))g.FillRectangle(b,head);
        TextAt(found.Name,42,88,365,38,31,C("FFE394"),false,true,1);
        TextAt(found.Type,42,124,365,32,22,gold,false,true,1);
        Rule(40,166,408,edge);
        TextAt(found.Boots?"BOOTS":"BOW",45,179,360,25,14,dim,true,false,1);
        if(!found.Boots){
            TextAt("Physical damage   "+found.Low+" – "+found.High,43,211,362,27,20,paper,false,true,1);
            TextAt("Attacks per second   "+found.Speed.ToString("0.00",CultureInfo.InvariantCulture),43,240,362,27,20,paper,false,true,1);
        }else TextAt("Evasion rating   279",43,217,362,42,21,paper,false,true,1);
        Rule(83,291,205,edge);Rule(245,291,367,edge);Motif(center,291,.55f);
        var mods=Mods();
        for(int i=0;i<3;i++)TextAt(mods[i],42,318+i*33,364,30,20,C("C2CAFF"),false,true,1);
        Rule(64,447,386,line);
        TextAt("ITEM UNDER YOUR CURSOR",46,466,357,36,14,dim,true,false,1);
    }
    void Quick(){
        Heading("Quick answer");
        Item();
        Frame(437,73,570,455,true);
        TextAt(worn==null?"NO EQUIPPED ITEM SAVED":"EQUIPPED    /    "+worn.Name.ToUpperInvariant(),470,95,504,25,15,gold,true);
        Verdict(470,130,505,false);
        TextAt(card.Reason,471,181,500,66,20,paper);
        Rule(470,263,974,line);
        for(int i=0;i<3;i++){
            int y=279+i*40;
            TextAt(found.Label(i),470,y,265,34,18,sub);
            TextAt(worn==null?found.Value(i):worn.Value(i)+"   →   "+found.Value(i),733,y,128,34,18,paper,true,false,2);
            TextAt(worn==null?"":card.Change(i),868,y,105,34,17,diff(i),true,false,2);
        }
        Rule(470,412,974,line);
        TextAt(card.Tip,470,428,502,78,17,sub);
    }
    void Table(){
        Heading("Side by side");
        Frame(32,73,975,455,true);
        Verdict(69,93,900,true);
        TextAt(card.Reason,70,145,897,48,19,paper);
        int[] cols={70,400,610,826};
        string[] labels={"WHAT CHANGES","EQUIPPED","HOVERED","DIFFERENCE"};
        string[] names={found.Boots?"Boots":"Bow",worn==null?"Not saved":worn.Name,found.Name,""};
        for(int i=0;i<4;i++){
            TextAt(labels[i],cols[i],210,190,24,14,i==2?gold:dim,true);
            TextAt(names[i],cols[i],235,190,32,24,i==2?gold:paper,false,true);
        }
        for(int i=0;i<3;i++){
            int y=277+i*49;
            Rule(70,y,968,line);
            TextAt(found.Label(i),70,y+4,315,40,19,paper);
            TextAt(worn==null?"—":worn.Value(i),400,y+4,175,40,21,sub);
            TextAt(found.Value(i),610,y+4,175,40,21,paper,true);
            TextAt(card.Change(i),826,y+4,140,40,19,diff(i),true);
        }
        Rule(70,424,968,line);
        TextAt(card.Tip,70,438,891,70,19,sub);
    }
    void Guide(){
        Heading("Explain the stats");
        Frame(32,73,975,455,true);
        Verdict(66,90,900,true);
        TextAt(worn==null?card.Reason:worn.Name+"  (equipped)    →    "+found.Name+"  (hovered)",68,144,890,33,19,paper);
        for(int row=0;row<3;row++){
            int y=195+row*78;
            int i=found.Boots?(row+2)%3:row;
            Rule(67,y,968,line);
            Block(68,y+18,3,43,diff(i));
            TextAt(found.Label(i),90,y+7,582,33,21,paper,true);
            TextAt(card.Explain(i),90,y+39,635,31,17,sub);
            TextAt(worn==null?found.Value(i):worn.Value(i)+"  →  "+found.Value(i),730,y+10,233,31,22,paper,true,false,2);
            TextAt(card.Change(i),735,y+40,228,26,17,diff(i),true,false,2);
        }
        Block(51,438,934,72,C("202B2E"));
        TextAt(card.Tip,69,443,900,62,18,gold,true);
    }
    public void Draw(Graphics target,float scale){
        var state=target.Save();
        g=target;g.ScaleTransform(scale,scale);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var bg=new LinearGradientBrush(new Rectangle(0,0,W,H),C("1B2429"),C("080D11"),65f))g.FillRectangle(bg,0,0,W,H);
        if(mode==0)Quick();else if(mode==1)Table();else if(mode==2)Guide();else Inline();
        g.Restore(state);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(card!=null)Draw(e.Graphics,Math.Min(Width/(float)W,Height/(float)H));
    }
}
