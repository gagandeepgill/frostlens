using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;

// A controlled set of comparisons. Only the physical bow damage rate is modeled.
// Keep build fit and market value out of the comparison.
enum Advice { Compare, Better, Keep, Check, Same }

sealed class Gear {
    public readonly string Name;
    public readonly bool Boots;
    public readonly int[] Stats;
    public readonly int Low,High;
    public readonly decimal Speed;
    public Gear(string name,int low,int high,decimal speed,int levels,int arrows){
        Name=name;Low=low;High=high;Speed=speed;
        Stats=new[]{(int)Math.Round((low+high)*speed/2,MidpointRounding.AwayFromZero),levels,arrows};
    }
    public Gear(string name,int movement,int life,int fire){
        Name=name;Boots=true;Stats=new[]{movement,life,fire};
    }
    public string Slot{get{return Boots?"boots":"bow";}}
    public string Type{get{return Boots?"Evasion Boots":"Greatbow";}}
    public string Label(int i){
        return Boots?new[]{"Movement speed","Maximum life","Fire resistance"}[i]:
            new[]{"Physical damage per second","Projectile skill levels","Extra arrows"}[i];
    }
    public string Format(int i,int value,bool change=false){
        string suffix=Boots && i!=1?(change?" pts":"%"):"";
        return (change && value>0?"+":"")+value.ToString(CultureInfo.InvariantCulture)+suffix;
    }
    public string Value(int i){return Format(i,Stats[i]);}
    public override string ToString(){return Name+"  ·  "+(Boots?"Boots":"Bow");}
}

sealed class Comparison {
    public readonly Gear Worn,Found;
    public readonly int[] Delta;
    public readonly Advice Result;
    public readonly string Verdict,Reason,Tip;
    public static readonly Gear[] Samples={
        new Gear("Dire Bane",177,350,1.27m,3,1),
        new Gear("Viper Arc",200,384,1.25m,3,0),
        new Gear("Briar Song",180,240,1.2m,2,1),
        new Gear("North Stride",30,112,12),
        new Gear("Ash Branch",190,310,1.16m,3,1),
        new Gear("Dusk Step",20,82,32)
    };
    public Comparison(Gear worn,Gear found){
        Found=found;
        Worn=worn!=null && worn.Boots==found.Boots?worn:null;
        bool boots=found.Boots;
        if(Worn==null){
            Result=Advice.Compare;Verdict="Compare your "+found.Slot+" first";
            Reason="I need the stats on your current "+found.Slot+" to tell which is better.";
            Tip="Select your current "+found.Slot+" in the Equipped menu.";
            return;
        }
        Delta=found.Stats.Zip(Worn.Stats,(n,w)=>n-w).ToArray();
        bool gain=Delta.Any(x=>x>0),loss=Delta.Any(x=>x<0);
        Result=gain&&loss?Advice.Check:gain?Advice.Better:loss?Advice.Keep:Advice.Same;
        Verdict=Result==Advice.Better?"Likely upgrade":Result==Advice.Keep?"Keep your "+found.Slot:
                Result==Advice.Same?"No clear upgrade":boots&&Delta[2]<0?"Check fire resistance":"Check before swapping";
        if(Result==Advice.Same)Reason="The three stats checked here are the same.";
        else if(Result==Advice.Check)Reason=Phrase(Array.FindIndex(Delta,x=>x>0))+", but "+Lower(Phrase(Array.FindIndex(Delta,x=>x<0)))+".";
        else {
            int i=Array.FindIndex(Delta,x=>x!=0);
            Reason=Phrase(i)+".";
            if(!boots&&i==0&&Delta[1]==0&&Delta[2]==0)Reason+=" Skill levels and arrow count stay the same.";
        }
        if(boots)Tip=Delta[2]<0?"Check your character’s fire resistance. If it drops below 75%, keep your old boots for now.":"Check that your fire, cold and lightning resistances stay at 75% after the swap.";
        else if(Delta[2]<0)Tip="One fewer arrow can make it harder to hit groups. Try both bows on a pack of enemies.";
        else if(Delta[2]>0&&Delta[0]<0)Tip="The extra arrow can help against groups. Try both bows before giving up damage.";
        else if(Delta[1]<0)Tip="Lower skill levels can weaken Ice Shot. Check its damage before you switch.";
        else Tip="This compares physical damage on the bow. Skills and other gear also affect Ice Shot.";
    }
    static string Lower(string s){return char.ToLowerInvariant(s[0])+s.Substring(1);}
    public string Phrase(int i){
        int n=Delta[i],v=Math.Abs(n);
        string more=n>0?"more":"less";
        if(Found.Boots){
            if(i==0)return n>0?"You move faster":"You move slower";
            if(i==1)return "You get "+v+" "+more+" life";
            return "You "+(n>0?"gain ":"lose ")+v+" points of fire resistance";
        }
        if(i==0)return "The bow deals "+v+" "+more+" physical damage per second";
        return "You "+(n>0?"gain ":"lose ")+v+(i==1?" projectile skill level":" extra arrow")+(v==1?"":"s");
    }
    public string Change(int i){
        return Worn==null?"Unknown":Delta[i]==0?"Same":Found.Format(i,Delta[i],true);
    }
    public string Explain(int i){
        if(Found.Boots)return new[]{
            "Faster movement helps you dodge attacks.",
            "More life lets you survive bigger hits.",
            "Less fire resistance means fire hits can hurt more."}[i];
        return new[]{
            "The bow’s average physical hit multiplied by attacks per second.",
            "Higher levels can make Ice Shot stronger.",
            "Extra arrows help you hit more enemies at once."}[i];
    }
    public string Readout(){
        var rows=new List<string>{Found.Name,Verdict,Reason};
        if(Worn!=null)rows.Add("Equipped "+Worn.Name);
        for(int i=0;i<3;i++)rows.Add(Found.Label(i)+" "+(Worn==null?"":Worn.Value(i)+" to ")+Found.Value(i)+". "+Explain(i));
        rows.Add(Tip);return string.Join(". ",rows);
    }
}
