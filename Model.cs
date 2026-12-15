using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

enum Kind { Attack, Defense, Key, Flex, Low, Other }
class Stat {
    public string Text, Detail;
    public Kind Kind;
    public bool Matches;
    public int RollMin,RollMax;
    public bool ExactRange;
    public string PhysicalRoll;
    public System.Drawing.Rectangle Box;
}
class Item {
    public string Name, Slot, Base, Summary, Focus, Why, Comparison;
    public Requirements Needs;
    public bool ExactBase,RecognizedBase,ReadyToCompare;
    public string SaveTitle,SaveDetail;
    public bool SaveConfirmed;
    public string VerifiedRingLevel,GreatbowQuality;
    public string State;
    public string[] Changes=new string[0];
    public int Matched,TitleTop;
    public System.Drawing.Rectangle TitleBox,BaseBox;
    public System.Drawing.Rectangle[] TextBoxes=new System.Drawing.Rectangle[0];
    public Target[] Targets;
    public List<string> Properties=new List<string>();
    public List<Stat> Stats=new List<Stat>();
}
class Model {
    static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US");
    readonly Dictionary<string,string[]> bases=new Dictionary<string,string[]>();
    readonly Dictionary<string,List<string[]>> rolls=new Dictionary<string,List<string[]>>();
    static readonly string[] classes={"body armour","quiver","amulet","helmet","boots","gloves","ring","belt","bow"};
    public Model(){
        using(var f=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("rolls"))){
            string line;
            while((line=f.ReadLine())!=null){
                var r=line.Split('\t');
                if(r[0]=="B")bases[Key(r[1])]=r;
                else{
                    string k=r[1]+"/"+r[2];
                    if(!rolls.ContainsKey(k))rolls.Add(k,new List<string[]>());
                    rolls[k].Add(r);
                }
            }
        }
    }
    public bool KnownBase(string name,string slot){
        string[] row;
        return bases.TryGetValue(Key(name),out row) && row[2]==slot;
    }
    static string Key(string s){return Regex.Replace(s.ToLowerInvariant(),"[^a-z]","");}
    static string Title(string s){return Regex.Replace(En.TextInfo.ToTitleCase(s.ToLowerInvariant()),@"\b(To|Of|The|With|For|And|Per)\b",m=>m.Value.ToLowerInvariant());}
    static bool Has(string k,string exp){return Regex.IsMatch(k,exp,RegexOptions.CultureInvariant);}
    public static Kind Grade(string s,bool crit){
        string k=Key(s);
        if(Targets.Penalty(s))return Kind.Low;
        if(k=="increasedattackandcastspeed" && Regex.IsMatch(s,@"^[+]?[0-9]{1,3}(?:[.,][0-9]{1,2})?% increased attack and cast speed$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return Kind.Attack;
        if(Has(k,"minion|spell|castspeed|melee|totem|thorns|crossbow|damagewith(maces|spears|axes)|alliesinyourpresence"))return Kind.Low;
        if(Has(k,"reducedmovementspeed|reducedattackspeed|reducedmaximumlife|lessmaximumlife|loselife|reducedresist")||s.TrimStart().StartsWith("-"))return Kind.Low;
        if(Has(k,"movementspeed|tospirit|additionalarrow|additionalprojectile|levelofallprojectile"))return Kind.Key;
        if(Has(k,"reducedattributerequirements|stunthreshold|chaosresistance|regenerat|strength|dexterity|intelligence|attributes|rarity|leech|accuracy|manaper|manareg|maximumma[nm]a"))return Kind.Flex;
        if(k.Contains("energyshield")&&!k.Contains("evasion"))return Kind.Flex;
        if(Has(k,"resist|maximumlife|evasion|deflection"))return Kind.Defense;
        if(k.Contains("critical"))return crit?Kind.Attack:Kind.Flex;
        if(Has(k,"attackspeed|projectilespeed|damagewithbow|bowdamage|projectiledamage|attackdamage|physicaldamage|colddamage|elementaldamagewithattacks|damagetoattacks|adds.*(lightning|fire)damage|damageasextra|quiver"))return Kind.Attack;
        return Kind.Other;
    }
    string MatchRoll(string profile,string s){
        List<string[]> pool;
        if(s.StartsWith("-"))return "";
        if(!rolls.TryGetValue(profile+"/"+Key(s),out pool))return "";
        var nums=Regex.Matches(s,@"\d+(?:\.\d+)?").Cast<Match>().Select(m=>double.Parse(m.Value,En)).ToArray();
        if(nums.Length<1||nums.Length>2||nums.Any(v=>v>9999))return "";
        var matches=pool.Where(r=>Math.Max(1,int.Parse(r[8]))==nums.Length && double.Parse(r[4],En)<=nums.Sum() && nums.Sum()<=double.Parse(r[5],En)).ToList();
        if(matches.Count!=1)return "";
        var a=matches[0];
        string range=(nums.Length>1?"sum ":"")+a[4]+(a[4]==a[5]?"":"–"+a[5]);
        return "≈ T"+a[3]+"   "+range;
    }
    static int Distance(string a,string b){
        int[] row=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=0;i<a.Length;i++){
            int prev=row[0];row[0]=i+1;
            for(int j=1;j<row.Length;j++){
                int old=row[j];row[j]=Math.Min(Math.Min(row[j]+1,row[j-1]+1),prev+(a[i]==b[j-1]?0:1));prev=old;
            }
        }
        return row[b.Length];
    }
    // Keep the OCR box intact for the tint. Only remove a displayed roll range
    // if the actual value is present and lies inside both bounds.
    static readonly Regex rangeHint=new Regex(
        @"(?<![\d.,])(?<roll>\d{1,4}(?:[.,]\d{1,2})?)(?<unit>%?)\s*\(\s*(?<min>\d{1,4}(?:[.,]\d{1,2})?)\s*[-–]\s*(?<max>\d{1,4}(?:[.,]\d{1,2})?)\s*\)(?<tail>%?)(?![\d.,])");
    static decimal Number(string text){
        return decimal.Parse(text.Replace(',','.'),CultureInfo.InvariantCulture);
    }
    static string StatText(string text){
        var row=Regex.Replace(text,@"(?i)^T[0-9]{1,2}(?:\s+|$)|\s+T[0-9]{1,2}$","");
        if(!row.Contains("("))return row;
        return rangeHint.Replace(row,m=>{
            var actual=m.Groups["roll"].Value;
            decimal value=Number(actual);
            if(value<Number(m.Groups["min"].Value)||value>Number(m.Groups["max"].Value))return m.Value;
            return actual+(m.Groups["unit"].Length+m.Groups["tail"].Length==0?"":"%");
        });
    }
    // The ordinary checklist accepts fuzzy OCR. Never use those repairs to
    // construct an item that wasn't already saved in the linked PoB build.
    static bool Same(string a,string b){
        return a.Trim().Equals(b,StringComparison.OrdinalIgnoreCase);
    }
    static readonly Regex advanced=new Regex(
        @"^(?<sign>\+?)(?<value>[1-9]\d{0,2})(?<pct>%?)\s*\((?<low>\d{1,3})[-–](?<high>\d{1,3})\)(?<tail>%?) (?<label>[a-zA-Z ]+)$");
    public void VerifyRing(Item item,Fragment[] rows,Bitmap frame,Rectangle crop){
        if(item==null)return;
        item.VerifiedRingLevel=null;
        if(item.Slot!="rings" || item.Name==item.Base || !item.ExactBase ||
            item.Stats.Count!=7 || item.Needs==null || rows.Length<10 || rows.Length>12)return;
        int n=0;
        if(!Same(rows[n++].Text,item.Name) || !Same(rows[n++].Text,item.Base))return;
        if(Same(rows[n].Text,"Ring"))n++;
        var ilvl=Regex.Match(rows[n].Text,@"^Item Level: ([1-9]\d?|100)$",RegexOptions.IgnoreCase);
        int itemLevel=ilvl.Success?int.Parse(ilvl.Groups[1].Value):100;
        if(ilvl.Success)n++;
        var level=Regex.Match(rows[n++].Text,@"^Requires:? Level ([1-9]\d?|100)$",RegexOptions.IgnoreCase);
        if(!level.Success || n+7!=rows.Length || item.Needs.Summary!="Level "+level.Groups[1].Value)return;
        for(int i=0;i<7;i++){
            var row=rows[n+i];
            var stat=item.Stats[i];
            var match=advanced.Match(row.Text);
            if(!match.Success || stat.Box!=row.Box || !Same(StatText(row.Text),stat.Text) ||
                match.Groups["pct"].Value+match.Groups["tail"].Value=="%%")return;
            int lo=int.Parse(match.Groups["low"].Value),hi=int.Parse(match.Groups["high"].Value);
            int value=int.Parse(match.Groups["value"].Value);
            if(value<lo || value>hi)return;
            if(i==0){
                bool chaos=Same(item.Base,"Amethyst Ring");
                if(lo!=(chaos?7:20) || hi!=(chaos?13:30))return;
            }else{
                List<string[]> pool;
                if(!rolls.TryGetValue("180/"+Key(stat.Text),out pool) ||
                    pool.Count(r=>r[4]==lo.ToString() && r[5]==hi.ToString() && r[8]=="1" && int.Parse(r[6])<=itemLevel)!=1)return;
            }
        }
        if(PobSwap.Covered(frame,crop,rows))item.VerifiedRingLevel=level.Groups[1].Value;
    }
    static string Clean(string s){
        s=s.Trim(' ','|','—','_','•',':').Replace("％","%").Replace("’","'").Replace("°/o","%").Replace("°/O","%");
        s=Regex.Replace(s,@"(?i)^(a[h]|at)t?acks per second","attacks per second");
        s=Regex.Replace(s,@"(?<=\d)\s+(?=%)|(?<=\+)\s+(?=\d)","");
        s=Regex.Replace(s,@"(?i)\bma[xk][il1]mu[mn]\b","maximum");
        s=Regex.Replace(s,@"(?i)\bl[il1]fe\b","life");
        s=Regex.Replace(s,@"(?i)\b[eé]vas[i1l]on\b","evasion");
        s=Regex.Replace(s,@"(?i)\bres[i1l]stance","resistance");
        s=Regex.Replace(s,@"(?i)^(\d+)[,–-](\d+) (life regeneration|mana regeneration|attacks per second)", "$1.$2 $3");
        return Regex.Replace(s,@"\s+"," ");
    }
    public Item Read(IEnumerable<string> lines,bool crit){return Read(lines,new Build("Ice Shot"){Crit=crit});}
    public Item Read(IEnumerable<string> lines,Build build){
        return Read(lines.Select(s=>new Fragment{Text=s}),build);
    }
    public Item Read(IEnumerable<Fragment> lines,Build build){
        var raw=lines.ToArray();
        var parts=raw.Select(l=>new Fragment{Text=Clean(l.Text),Box=l.Box}).Where(t=>t.Text.Length>=3).ToArray();
        var a=parts.Select(t=>t.Text).ToArray();
        string[] data=null; string slot=null;
        string utility=null;
        int index=-1;
        for(int i=0;i<Math.Min(8,a.Length);i++){
            string k=Key(a[i]);
            if(k.Length<3)continue;
            if(k.StartsWith("requires")||k.StartsWith("itemlevel"))return null;
            var name=Utility.Base(a[i]);
            if(name.Length>0){
                utility=Title(name);
                slot=utility.EndsWith("Charm")?"charms":utility.EndsWith("Life Flask")?"life flasks":"mana flasks";
                index=i;break;
            }
            if(bases.TryGetValue(k,out data)){slot=data[2];index=i;break;}
            if(k.Length>=8 && !Regex.IsMatch(a[i],@"\d")){
                var embedded=bases.Where(p=>p.Key.Length>=7&&k.Contains(p.Key)).OrderByDescending(p=>p.Key.Length).FirstOrDefault();
                if(embedded.Value!=null){
                    data=embedded.Value;slot=data[2];index=i;break;
                }
            }
            string c=classes.FirstOrDefault(v=>Key(v)==k);
            if(c!=null){slot=c=="boots"||c=="gloves"?c:c+"s"; index=i;break;}
            if(k.Length<7||k.Length>34||Regex.IsMatch(a[i],@"\d"))continue;
            var near=bases.Where(p=>Math.Abs(p.Key.Length-k.Length)<=1&&Distance(p.Key,k)<=1).Take(2).ToArray();
            if(near.Length==1){data=near[0].Value;slot=data[2];index=i;break;}
        }
        if(slot==null || a.Any(t=>Key(t).Contains("unidentified")))return null;

        var item=new Item{Slot=slot,Base=utility ?? (data==null?Title(slot):Title(data[1]))};
        item.RecognizedBase=data!=null && !classes.Contains(data[1]);
        item.ExactBase=data!=null && !classes.Contains(data[1]) && Same(parts[index].Text,item.Base);
        item.Needs=Requirements.Tooltip(a.Skip(index+1));
        if(item.Base=="Greatbow" && item.ExactBase){
            var quality=a.Skip(index+1).Where(x=>Regex.IsMatch(x,@"^quality\b",RegexOptions.IgnoreCase)).ToArray();
            if(quality.Length==1){
                var roll=Regex.Match(quality[0],@"^quality:? [+]?([1-9]|[1-3][0-9]|40)%$",RegexOptions.IgnoreCase);
                if(roll.Success)item.GreatbowQuality=roll.Groups[1].Value;
            }
        }
        item.BaseBox=parts[index].Box;
        item.TextBoxes=raw.Select(l=>l.Box).Where(box=>!box.IsEmpty).ToArray();
        item.Name=utility==null?item.Base:Title(a[index]);
        if(data!=null && index>0 && Regex.IsMatch(a[index-1],@"^[A-Za-z '’-]{4,30}$") && a[index-1].Contains(" ")) item.Name=Title(a[index-1]);
        var first=parts[utility==null && item.Name!=item.Base?index-1:index].Box;
        if(first.Height>0 && first.Height<64){
            item.TitleBox=first;
            item.TitleTop=first.Top;
            // Reserve a missed rare name above a lone base or class.
            if(item.Name==item.Base && (data==null || Key(a[index])==Key(item.Base)))item.TitleTop-=first.Height*(data==null?5:2);
        }
        var summary=item.Properties;
        foreach(var part in parts.Skip(index+1)){
            var s=StatText(part.Text);
            string k=Key(s);
            if(Has(k,"unidentified|unldentified"))return null;
            // Windows OCR can return the small stash shortcut in a separate
            // column before the modifiers. A centered footer still ends the card.
            if(slot=="bows" && k=="pricecheck" && part.Box.Height>0 &&
                part.Box.Height*4<item.BaseBox.Height*3 &&
                (part.Box.Right<item.BaseBox.Left || part.Box.Left>item.BaseBox.Right))continue;
            if(Has(k,"inspect|pricecheck|compare|merchant|inventory|equipped|^corrupted$|sellvalue"))break;
            if(k.Length<3)continue;
            if(utility!=null){
                if(Utility.Base(s).Length>0 || slot=="life flasks" && k.StartsWith("recoversmana") ||
                    slot=="mana flasks" && k.StartsWith("recoverslife"))return null;
                if(Utility.Read(slot,s)==null)continue;
            }
            // Keep a cost label even when OCR dropped the number.
            bool cost=slot=="bows" && Has(k,"projectilerange|accuracyrating") ||
                slot=="quivers" && Has(k,"accuracy|level.*projectile");
            if(!cost && !Regex.IsMatch(s,"[0-9]") && !Has(k,"reducedattributerequirements|additionalarrow|resistance|maximumlife|increasedmovement|increasedattack|increasedarrowspeed|increasedphys|increaseddamage|increasedprojectile|tos[p]irit|toevasionrating|criticalhit|levelofallprojectile|maximumenergyshield|stunthreshold|reducedrequirements"))continue;
            if(Has(k,"^(requires|requirement|level[0-9]|quality|itemlevel|sockets|durability|prefix|suffix)"))continue;
            if(Has(k,"^(evasionrating|energyshield|armour|physicaldamage|elementaldamage|attackspersecond|criticalhitchance|spirit)$") && !Regex.IsMatch(s,@"^[+\d]")){
                summary.Add(Title(s));continue;
            }
            if(k.Length<5||s.Length>108)continue;
            string match=!Regex.IsMatch(s,"[0-9]")?(Has(k,"fire(s)?anadditional(arrow|projectile)$")?"":"value unclear"):data==null?"":MatchRoll(data[3],s);
            var stat=new Stat{Text=Title(s),Box=part.Box,Detail=match};
            // Keep the evidence for flat lines that Shift may display as one total.
            if(item.ExactBase && part.Box.Height>0 && part.Text.StartsWith("+") && part.Text.Contains("(")){
                var evidence=advanced.Match(part.Text);
                if(evidence.Success && evidence.Groups["pct"].Length+evidence.Groups["tail"].Length<=1){
                    int lo=int.Parse(evidence.Groups["low"].Value),hi=int.Parse(evidence.Groups["high"].Value);
                    int value=int.Parse(evidence.Groups["value"].Value);
                    if(lo>0 && lo<=value && value<=hi && lo<hi){
                        stat.RollMin=lo;stat.RollMax=hi;
                        List<string[]> pool;
                        stat.ExactRange=rolls.TryGetValue(data[3]+"/"+k,out pool) &&
                            pool.Any(r=>r[4]==lo.ToString() && r[5]==hi.ToString() && r[8]=="1");
                    }
                }
            }
            if(slot=="rings" && k=="addstophysicaldamagetoattacks")stat.PhysicalRoll=part.Text;
            item.Stats.Add(stat);
        }
        if(item.Stats.Count==0||item.Stats.Count>16)return null;
        item.Summary=string.Join("    ·    ",summary.Take(3));
        Targets.Rate(item,build);
        return item;
    }
}
