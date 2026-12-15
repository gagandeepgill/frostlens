using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
    public static Bitmap Sample(bool advanced=false){
        var b=new Bitmap(1800,1369);
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Georgia",21,GraphicsUnit.Pixel))
        using(var mod=new SolidBrush(Color.FromArgb(158,158,250)))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center}){
            g.Clear(Color.FromArgb(65,56,56));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.FillRectangle(Brushes.Black,847,352,686,400);
            g.DrawRectangle(Pens.Gold,848,352,684,71);
            int y=360;
            string[] rows={"SKULL WRAP","MONASTIC GARB","BODY ARMOUR","EVASION RATING: 279","ENERGY SHIELD: 87","REQUIRES: LEVEL 58, 33 DEX, 33 INT","+56 TO EVASION RATING","+18 TO MAXIMUM ENERGY SHIELD","+16 TO MAXIMUM LIFE","35% REDUCED ATTRIBUTE REQUIREMENTS","17.5 LIFE REGENERATION PER SECOND","+34 TO STUN THRESHOLD"};
            if(advanced)rows[8]="+16 (13-19) TO MAXIMUM LIFE";
            for(int i=0;i<rows.Length;i++){
                if(i==2)y+=22;
                if(i==5||i==6)y+=12;
                g.DrawString(rows[i],font,i<2?Brushes.Gold:i<6?Brushes.LightGray:mod,1190,y,fmt);
                y+=28;
            }
        }
        return b;
    }
    internal static Bitmap Pair(bool marker=true,int gap=20){return Boots(marker,gap,false);}
    static Bitmap Boots(bool marker,int gap,bool trade,bool wornRight=false,int captionY=264,bool advanced=false,string utility=null){
        var scene=new Bitmap(1920,1080);
        using(var g=Graphics.FromImage(scene))
        using(var f=new Font("Georgia",18,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center})
        using(var gold=new SolidBrush(Color.FromArgb(244,211,127)))
        using(var blue=new SolidBrush(Color.FromArgb(163,163,255)))
        using(var edge=new Pen(Color.FromArgb(165,129,73)))
        using(var header=new SolidBrush(Color.FromArgb(54,42,28))){
            g.Clear(Color.FromArgb(29,27,26));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for(int n=0;n<2;n++){
                bool left=n==0;
                int x=left?680:1220+gap;
                g.FillRectangle(Brushes.Black,x-270,294,540,326);
                g.FillRectangle(header,x-270,294,540,58);
                g.DrawRectangle(edge,x-270,294,540,326);
                g.DrawLine(edge,x-270,352,x+270,352);
                g.DrawLine(edge,x-170,460,x+170,460);
                if(marker && left!=wornRight)g.DrawString("EQUIPPED",f,Brushes.White,x,captionY,fmt);
                string[] lines={left?"DUSK STRIDE":"FROST MARCH","BOUND BOOTS","BOOTS",
                    left?"EVASION RATING: 279":"EVASION RATING: 345","REQUIRES: LEVEL 58, 33 DEX",
                    left?"20% INCREASED MOVEMENT SPEED":"30% INCREASED MOVEMENT SPEED",
                    left?"+63 TO MAXIMUM LIFE":"+105 TO MAXIMUM LIFE",
                    left?"+38% TO FIRE RESISTANCE":"+26% TO FIRE RESISTANCE",
                    left?"+24 TO DEXTERITY":"+21 TO DEXTERITY"};
                if(utility!=null){
                    bool charm=utility.Contains("CHARM");
                    lines=new[]{utility,"","",charm?"LASTS 3 SECONDS":"RECOVERS 410 "+
                        (utility.Contains("MANA")?"MANA":"LIFE")+" OVER 3 SECONDS",
                        "CONSUMES 10 OF 40 CHARGES ON USE",charm?"20% INCREASED DURATION":"25% INCREASED RECOVERY RATE",
                        left?"20% INCREASED CHARGES GAINED":"30% INCREASED CHARGES GAINED","",""};
                }
                if(advanced)lines[6]=left?"+63 (60-69) TO MAXIMUM LIFE":"+105 (100-109) TO MAXIMUM LIFE";
                if(trade){
                    if(left)lines[3]="EVASION RATING: 285";
                    if(left)lines[5]="+25 TO MAXIMUM MANA";
                    else lines[7]="+18 TO STRENGTH";
                }
                int[] ys={300,324,367,392,425,477,507,537,567};
                for(int i=0;i<lines.Length;i++)g.DrawString(lines[i],f,i<2?gold:i<5?Brushes.LightGray:blue,x,ys[i],fmt);
            }
        }
        return scene;
    }
}
