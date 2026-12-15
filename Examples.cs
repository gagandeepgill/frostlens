using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

static class Examples {
    public static readonly string[] Names={"Quiver","Helmet","Boots","Amulet","Body armour","Bow","Gloves","Ring","Belt","Wand"};
    public static readonly string[][] Items={
        new[]{"Frostflight","Broadhead Quiver","Quiver","Adds 5 to 10 Cold Damage to Attacks","18% increased Projectile Speed","21% increased Critical Hit Chance for Attacks","+23 to Dexterity"},
        new[]{"Winter Crown","Ancestral Tiara","Helmet","Energy Shield: 212","+48 to maximum Energy Shield","+22 to Intelligence","+34% to Fire Resistance","12% increased Rarity of Items found"},
        new[]{"North Stride","Bound Boots","Boots","30% increased Movement Speed","+85 to maximum Life","+30% to Lightning Resistance","+29 to Dexterity"},
        new[]{"Rime Heart","Amber Amulet","Amulet","+32 to Spirit","+2 to Level of all Projectile Skills","23% increased Critical Hit Chance","+16 to Intelligence"},
        new[]{"Skull Wrap","Monastic Garb","Body Armour","Evasion Rating: 279","Energy Shield: 87","+56 to Evasion Rating","+18 to maximum Energy Shield","+16 to maximum Life","35% reduced Attribute Requirements","17.5 Life Regeneration per second","+34 to Stun Threshold"},
        new[]{"Gale Wing","Adherent Bow","Bow","Physical Damage: 65-122","Attacks per Second: 1.4","80% increased Physical Damage","Adds 10 to 20 Cold Damage","11% increased Attack Speed","+3% to Critical Hit Chance"},
        new[]{"Frost Grip","Bound Cuffs","Gloves","Armour: 89","Energy Shield: 25","+95 to maximum Life","+84 to maximum Mana","8% increased Attack Speed","Adds 5 to 10 Cold Damage to Attacks"},
        new[]{"Winter Sign","Iron Ring","Ring","+28% to Cold Resistance","+49 to maximum Life","Adds 3 to 7 Cold Damage to Attacks","12% increased Cast Speed"},
        new[]{"Iron Knot","Double Belt","Belt","+24 to Strength","+90 to maximum Life","+31% to Fire Resistance","16% increased Flask Charges gained"},
        new[]{"Ember Branch","Bone Wand","Wand","56% increased Spell Damage","12% increased Cast Speed","+22 to Intelligence"}
    };
    public static Item Regrade(Item seen,Build b){
        var i=new Item{RecognizedBase=seen.RecognizedBase,ExactBase=seen.ExactBase,GreatbowQuality=seen.GreatbowQuality,Needs=seen.Needs,Name=seen.Name,TitleTop=seen.TitleTop,TitleBox=seen.TitleBox,BaseBox=seen.BaseBox,TextBoxes=seen.TextBoxes,Base=seen.Base,Slot=seen.Slot,Summary=seen.Summary,Properties=seen.Properties.ToList(),
            Stats=seen.Stats.Select(s=>new Stat{Text=s.Text,Detail=s.Detail,Box=s.Box,RollMin=s.RollMin,RollMax=s.RollMax,ExactRange=s.ExactRange,PhysicalRoll=s.PhysicalRoll}).ToList()};
        Targets.Rate(i,b);return i;
    }
}
class CardPreview:Control {
    public Item Gear;
    public Build Profile;
    public bool Last;
    public CardPreview(){DoubleBuffered=true;AccessibleRole=AccessibleRole.StaticText;}
    public void Render(Item gear,Build build,bool last){
        Gear=gear;Profile=build;Last=last;
        AccessibleName=build.Name+", "+gear.Name+", "+gear.State+". "+gear.Focus+". "+gear.Why+" "+string.Join(", ",gear.Stats.Select(x=>(x.Matches?"Target ":"")+x.Text));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Gear==null)return;
        int h=PanelView.CardHeight(Gear,false);
        var g=e.Graphics;float f=Math.Min(Width/(float)PanelView.W,Height/(float)h);
        g.TranslateTransform((Width-f*PanelView.W)/2,0);
        g.ScaleTransform(f,f);PanelView.PaintCard(g,Gear,Profile,!Last,false);
    }
}
