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
    public string GreatbowQuality;
    // Printed quality of a non-bow exact base, for matching the saved worn item.
    public string Quality;
    // card-v1 proof for a new rare, or the reason it has none. See docs/pob-new-candidates.md.
    public string[] CardProof;
    public string CardRefusal;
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
    // "Adds 19(17-25) to 35(28-41) Physical Damage": each number with its own
    // range. A side whose range is one number may print without one (PoB has
    // "Adds (1-2) to 3"), but at least one side must show a range.
    static readonly Regex twoNumber=new Regex(
        @"^Adds (?<a>[1-9]\d{0,3})(?:\s*\((?<a1>[1-9]\d{0,3})[-–](?<a2>[1-9]\d{0,3})\))? to (?<b>[1-9]\d{0,3})(?:\s*\((?<b1>[1-9]\d{0,3})[-–](?<b2>[1-9]\d{0,3})\))? (?<label>[a-zA-Z ]+)$");
    static bool CardModifier(string text){return advanced.IsMatch(text)||twoNumber.IsMatch(text);}
    // The proof tag of a two-number row, or null. rolls.tsv stores, for these
    // rows, the sum of the two low ends and the sum of the two high ends
    // (pinned Exile-UI has no inner endpoints; the worker checks those in PoB).
    string TwoNumberTag(string tag,string text,Match m,int itemLevel){
        if(!m.Groups["a1"].Success && !m.Groups["b1"].Success)return null;
        Func<string,int> at=g=>int.Parse(m.Groups[g].Value);
        int a=at("a"),b=at("b");
        int a1=m.Groups["a1"].Success?at("a1"):a,a2=m.Groups["a1"].Success?at("a2"):a;
        int b1=m.Groups["b1"].Success?at("b1"):b,b2=m.Groups["b1"].Success?at("b2"):b;
        if(a<a1 || a>a2 || b<b1 || b>b2 || a1>a2 || b1>b2 || a1>b1 || a2>b2 || (a1==a2 && b1==b2))return null;
        List<string[]> pool;
        if(!rolls.TryGetValue(tag+"/"+Key(text),out pool))return null;
        // A tier with one fixed side ("Adds 1 to (4-6)") is stored with one range.
        string ranges=a1==a2 || b1==b2?"1":"2";
        int tiers=pool.Count(r=>r[8]==ranges && r[4]==(a1+b1).ToString() && r[5]==(a2+b2).ToString() && int.Parse(r[6])<=itemLevel);
        return tiers==1?a1+"-"+a2+"/"+b1+"-"+b2+":t":null;
    }
    // Step 1 slots and the class caption the card may show under the base.
    static readonly Dictionary<string,string> cardSlots=new Dictionary<string,string>{
        {"rings","Ring"},{"amulets","Amulet"},{"belts","Belt"},{"helmets","Helmet"},
        {"body armours","Body Armour"},{"gloves","Gloves"},{"boots","Boots"},
        {"bows","Bow"},{"quivers","Quiver"}};
    static readonly Regex cardQuality=new Regex(@"^Quality: \+([1-9]|1[0-9]|20)%$");
    // card-v2 (step 2, PR C): bows and quivers. Printed weapon properties become
    // proof fields; PoB must compute the same numbers for the item built from the card.
    static readonly Regex weaponQuality=new Regex(@"^Quality: \+([1-9]|[1-3][0-9]|40)%$");
    static readonly Regex weaponPhysical=new Regex(@"^Physical Damage: ([1-9][0-9]{0,3})[-–]([1-9][0-9]{0,3})$");
    static readonly Regex weaponElemental=new Regex(@"^Elemental Damage: ([1-9][0-9]{0,3}[-–][1-9][0-9]{0,3}(?:, [1-9][0-9]{0,3}[-–][1-9][0-9]{0,3}){0,2})$");
    static readonly Regex weaponChaos=new Regex(@"^Chaos Damage: ([1-9][0-9]{0,3})[-–]([1-9][0-9]{0,3})$");
    static readonly Regex weaponCrit=new Regex(@"^Critical Hit Chance: ([1-9]?[0-9])\.([0-9]{2})%$");
    static readonly Regex weaponSpeed=new Regex(@"^Attacks per Second: ([0-4])\.([0-9]{2})$");
    // A base implicit without a range ("50% reduced Projectile Range"). The worker
    // proves it by exact equality with PoB's base implicits and nothing else.
    static readonly Regex fixedRow=new Regex(@"^(?:[+]?[1-9][0-9]{0,2}%? [a-zA-Z ]+|Adds [1-9][0-9]{0,3} to [1-9][0-9]{0,3} [a-zA-Z ]+)$");
    static readonly Regex cardDefence=new Regex(@"^(Armour|Evasion Rating|Energy Shield): ([1-9][0-9]{0,4})$");
    static readonly Regex cardItemLevel=new Regex(@"^Item Level: ([1-9][0-9]?|100)$",RegexOptions.IgnoreCase);
    static readonly Regex cardNeeds=new Regex(@"^Requires:? Level ([1-9][0-9]?|100)((?:, [1-9][0-9]{0,2} (?:Str|Dex|Int))*)$",RegexOptions.IgnoreCase);
    // card-v1: prove a named rare from the one capture. Every row must be the
    // title, base, class caption, a property, the item level, the requirement
    // or a modifier with its advanced range. Explicit rolls must match exactly
    // one tier in rolls.tsv. A leading row without a tier is the claimed implicit
    // (at most one); the worker checks it against the pinned PoB base. Nothing is filled in.
    // card-plain (plain Shift, owner's "A: my character judges every Shift"):
    // the card prints no roll ranges and no item level. Every modifier row is
    // then plain text ("+110 to maximum Life") tagged "p"; the worker proves
    // the implicits against PoB's base, each other row against a tier that can
    // roll on the base, and the printed numbers against PoB's own. The same
    // misread risk as plain Shift has today on rows with no printed total.
    public void VerifyPlain(Item item,Fragment[] rows,Bitmap frame,Rectangle crop){VerifyCandidate(item,rows,frame,crop,true);}
    public void VerifyCandidate(Item item,Fragment[] rows,Bitmap frame,Rectangle crop,bool plain=false){
        if(item==null)return;
        item.CardProof=null;
        item.CardRefusal="unsupported item";
        string caption;
        string[] data;
        if(rows==null || !cardSlots.TryGetValue(item.Slot ?? "",out caption) || item.Name==item.Base ||
            !item.ExactBase || !bases.TryGetValue(Key(item.Base),out data))return;
        item.CardRefusal="card not fully read";
        if(item.Needs==null || rows.Length<4 || rows.Length>20)return;
        int n=0;
        if(!Same(rows[n++].Text,item.Name) || !Same(rows[n++].Text,item.Base))return;
        if(Same(rows[n].Text,caption))n++;
        bool weapon=item.Slot=="bows" || item.Slot=="quivers";
        bool armour=!weapon && item.Slot!="rings" && item.Slot!="amulets" && item.Slot!="belts";
        int quality=-1,itemLevel=-1,level=-1;
        var needs=new int[3];
        var defences=new int[3];
        // Bow properties: physical low and high, elemental pairs, crit and attack rate in hundredths.
        int physLow=0,physHigh=0,crit=0,speed=0;
        string elemental="0",chaos="0";
        var head=rows.Skip(n).TakeWhile(r=>plain?!fixedRow.IsMatch(r.Text.Trim()):
            !CardModifier(r.Text) && !(weapon && fixedRow.IsMatch(r.Text.Trim()))).ToArray();
        var mods=rows.Skip(n+head.Length).ToArray();
        int bad=0;
        foreach(var row in head){
            var t=row.Text.Trim();
            Match m;
            if((m=cardQuality.Match(t)).Success && armour && quality<0)quality=int.Parse(m.Groups[1].Value);
            else if((m=weaponQuality.Match(t)).Success && weapon && quality<0)quality=int.Parse(m.Groups[1].Value);
            else if((m=weaponPhysical.Match(t)).Success && item.Slot=="bows" && physHigh==0){
                physLow=int.Parse(m.Groups[1].Value);physHigh=int.Parse(m.Groups[2].Value);
                if(physLow>physHigh)bad++;
            }
            else if((m=weaponElemental.Match(t)).Success && item.Slot=="bows" && elemental=="0")
                elemental=m.Groups[1].Value.Replace("–","-").Replace(" ","");
            else if((m=weaponChaos.Match(t)).Success && item.Slot=="bows" && chaos=="0")
            {
                chaos=m.Groups[1].Value+"-"+m.Groups[2].Value;
                if(int.Parse(m.Groups[1].Value)>int.Parse(m.Groups[2].Value))bad++;
            }
            else if((m=weaponCrit.Match(t)).Success && item.Slot=="bows" && crit==0)
                crit=int.Parse(m.Groups[1].Value)*100+int.Parse(m.Groups[2].Value);
            else if((m=weaponSpeed.Match(t)).Success && item.Slot=="bows" && speed==0)
                speed=int.Parse(m.Groups[1].Value)*100+int.Parse(m.Groups[2].Value);
            else if((m=cardDefence.Match(t)).Success && armour){
                int i=Array.IndexOf(new[]{"Armour","Evasion Rating","Energy Shield"},m.Groups[1].Value);
                if(defences[i]!=0)bad++;
                else defences[i]=int.Parse(m.Groups[2].Value);
            }
            else if((m=cardItemLevel.Match(t)).Success && itemLevel<0)itemLevel=int.Parse(m.Groups[1].Value);
            else if((m=cardNeeds.Match(t)).Success && level<0){
                level=int.Parse(m.Groups[1].Value);
                foreach(var part in m.Groups[2].Value.Split(new[]{", "},StringSplitOptions.RemoveEmptyEntries)){
                    var pair=part.Split(' ');
                    int i=Array.IndexOf(new[]{"str","dex","int"},pair[1].ToLowerInvariant());
                    if(needs[i]!=0)bad++;
                    else needs[i]=int.Parse(pair[0]);
                }
            }
            else bad++;
        }
        if(level<0)return;
        // Every bow prints physical damage, critical hit chance and attack rate.
        if(item.Slot=="bows" && (physHigh==0 || crit==0 || speed==0))return;
        string summary=string.Join(", ",new[]{"Level "+level}.Concat(
            new[]{"Str","Dex","Int"}.Select((label,i)=>needs[i]==0?null:label+" "+needs[i]).Where(s=>s!=null)));
        if(item.Needs.Summary!=summary)return;
        // No item level row: only tiers that roll at any level can prove a roll.
        if(itemLevel<0)itemLevel=100;
        var tags=new List<string>();
        int claimed=0,matched=0,fixedRows=0;
        bool proven=false;
        foreach(var row in mods){
            var match=advanced.Match(row.Text);
            var stat=item.Stats.FirstOrDefault(s=>s.Box==row.Box && !row.Box.IsEmpty);
            if(stat!=null)matched++;
            if(plain){
                // No ranges on a plain card: a row with one is a misread, not a proof.
                if(stat==null || row.Text.Contains("(") || !fixedRow.IsMatch(row.Text.Trim()) || !Same(row.Text,stat.Text)){bad++;continue;}
                tags.Add("p");
                continue;
            }
            if(weapon && !row.Text.Contains("(") && fixedRow.IsMatch(row.Text.Trim())){
                // Fixed base implicits lead the modifiers, before any claimed or tiered row.
                if(stat==null || !Same(row.Text,stat.Text) || proven || claimed>0){bad++;continue;}
                fixedRows++;
                tags.Add("=");
                continue;
            }
            var two=twoNumber.Match(row.Text);
            if(two.Success){
                // Never the claimed implicit: a two-number row must be exactly one tier.
                string pair=stat==null || !Same(StatText(row.Text),stat.Text)?null:TwoNumberTag(data[3],stat.Text,two,itemLevel);
                if(pair==null){bad++;continue;}
                proven=true;
                tags.Add(pair);
                continue;
            }
            if(!match.Success || stat==null || !Same(StatText(row.Text),stat.Text) ||
                match.Groups["pct"].Value+match.Groups["tail"].Value=="%%"){bad++;continue;}
            int lo=int.Parse(match.Groups["low"].Value),hi=int.Parse(match.Groups["high"].Value);
            int value=int.Parse(match.Groups["value"].Value);
            if(value<lo || value>hi || lo>=hi){bad++;continue;}
            List<string[]> pool;
            bool tier=rolls.TryGetValue(data[3]+"/"+Key(stat.Text),out pool) &&
                pool.Count(r=>r[4]==lo.ToString() && r[5]==hi.ToString() && r[8]=="1" && int.Parse(r[6])<=itemLevel)==1;
            if(tier)proven=true;
            else if(proven || claimed>0){bad++;continue;}
            else claimed++;
            tags.Add(lo+"-"+hi+(tier?":t":":?"));
        }
        if(bad>0){
            item.CardRefusal=bad>9?"card not fully read":bad+(bad==1?" row":" rows")+" not proven";
            return;
        }
        // One stat per modifier row: a row Read() dropped or merged is unproven.
        if(matched!=item.Stats.Count || item.Stats.Count!=mods.Length || !(proven || plain && mods.Length>0) ||
            mods.Length-claimed-fixedRows>(plain?9:6) || !PobSwap.Covered(frame,crop,rows,n+head.Length+mods.Length))return;
        var fields=new[]{plain?"card-plain":weapon?"card-v2":"card-v1",item.Slot,level.ToString(),needs[0].ToString(),needs[1].ToString(),needs[2].ToString(),
            Math.Max(0,quality).ToString(),defences[0].ToString(),defences[1].ToString(),defences[2].ToString()};
        if(weapon)fields=fields.Concat(new[]{physLow.ToString(),physHigh.ToString(),elemental,chaos,crit.ToString(),speed.ToString()}).ToArray();
        item.CardProof=fields.Concat(tags).ToArray();
        item.CardRefusal=null;
    }
    static string Clean(string s){
        s=s.Trim(' ','|','—','_','•',':').Replace("％","%").Replace("’","'").Replace("°/o","%").Replace("°/O","%");
        // Windows OCR can drop the dash of a weapon's damage range ("Physical Damage: 65 122").
        s=Regex.Replace(s,@"(?i)^((?:physical|fire|cold|lightning|chaos) damage:\s*)(\d{1,4})\s+(\d{1,4})$","$1$2-$3");
        // Windows OCR can add a stray quote after a row's last word ("DEXTERITY'").
        s=Regex.Replace(s,@"(?<=[A-Za-z])[""'`]+$","");
        s=Regex.Replace(s,@"(?i)^(a[h]|at)t?acks per second","attacks per second");
        s=Regex.Replace(s,@"(?<=\d)\s+(?=%)|(?<=\+)\s+(?=\d)","");
        s=Regex.Replace(s,@"(?i)\bma[xk][il1]mu[mn]\b","maximum");
        s=Regex.Replace(s,@"(?i)\bl[il1]fe\b","life");
        s=Regex.Replace(s,@"(?i)\b[eé]vas[i1l]on\b","evasion");
        s=Regex.Replace(s,@"(?i)\bres[i1l]stance","resistance");
        // Windows OCR reads a serif "TT" as "IT", sometimes with a stray quote ("AITACKS", "A\"ITACKS").
        s=Regex.Replace(s,@"(?i)\ba[""']?(?:[il1]t|t[il1])acks\b","attacks");
        // ... and its "A" as "X" ("Damage to Xitacks").
        s=Regex.Replace(s,@"(?i)\bdamage to x[""']?(?:[il1]t|t[il1])acks\b","damage to attacks");
        s=Regex.Replace(s,@"(?i)^(\d+)[,–-](\d+) (life regeneration|mana regeneration|attacks per second)", "$1.$2 $3");
        return Regex.Replace(s,@"\s+"," ");
    }
    // Why rows gave no item (Read returned null): an unidentified item has
    // nothing to compare; otherwise no item type line was found.
    public const string Unidentified="unidentified",NoType="no item type";
    public static string Unread(IEnumerable<Fragment> lines){
        return lines.Any(l=>l.Text!=null && Regex.IsMatch(Key(Clean(l.Text)),"unidentified|unldentified"))?Unidentified:NoType;
    }
    internal const int HeaderLines=16;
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
        // The type sits near the top of the card, but a Shift crop near the top
        // of the screen can start with map labels, a stash heading or a
        // notification (15 Dec 2026: minimap names above a Greatbow). Look past
        // them; a requirements line still ends the search.
        for(int i=0;i<Math.Min(HeaderLines,a.Length);i++){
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
        if(item.ExactBase && slot!="bows"){
            var quality=a.Skip(index+1).Where(x=>Regex.IsMatch(x,@"^quality\b",RegexOptions.IgnoreCase)).ToArray();
            if(quality.Length==1){
                var roll=Regex.Match(quality[0],@"^quality:? [+]?([1-9]|[12][0-9]|30)%$",RegexOptions.IgnoreCase);
                if(roll.Success)item.Quality=roll.Groups[1].Value;
            }
        }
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
            if(Has(k,"^(evasionrating|energyshield|armour|physicaldamage|elementaldamage|chaosdamage|attackspersecond|criticalhitchance|spirit)$") && !Regex.IsMatch(s,@"^[+\d]")){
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
