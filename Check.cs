using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

class Check {
    static void UtilityChecks(Model model){
        var b=Build.Defaults()[0];
        Func<string[],Item> read=lines=>model.Read(lines,b);
        foreach(var title in new[]{"ULTIMATE LIFE FLASK","ULTIMATE MANA FLASK","THAWING CHARM"}){
            using(var frame=Boots(false,20,false,utility:title)){
                var mouse=new Point(1530,526);
                var area=Detect.Single(frame,mouse,frame.Height);
                var item=area.IsEmpty?null:Lens.Read(frame,area,model,b).Result;
                var key=title.Contains("CHARM")?"Duration (s)":title.Contains("LIFE")?"Life recovered":"Mana recovered";
                Expect(item!=null && Utility.Supports(item.Slot) && item.Matched>=2,"utility OCR "+title);
                var pair=Comparison.Read(frame,mouse,model,b,true,true).Result;
                Expect(pair!=null && pair.Keys.Contains(key) && pair.Verdict==null,"utility comparison OCR "+title);
            }
        }
        var life=read(new[]{"Dense Ultimate Life Flask of the Constant","Recovers 920 Life over 2.00 Seconds",
            "Consumes 10 of 75 Charges on use","Currently has 30 Charges","41% increased Recovery rate","25% increased Charges gained"});
        Expect(life!=null && life.Slot=="life flasks" && life.Base=="Ultimate Life Flask" &&
            life.Matched==3 && life.Focus.Contains("life"),"Alt life flask checklist and magic title");
        var mana=read(new[]{"Ultimate Mana Flask","Recovers 310 Mana over 3 Seconds","Consumes 10 of 75 Charges on use"});
        var charm=read(new[]{"Thawing Charm","Lasts 3 Seconds","Consumes 40 of 40 Charges on use",
            "Immune to Freeze","Used when you become Frozen","Gains 0.2 Charges per Second"});
        Expect(mana.Slot=="mana flasks" && mana.Matched==2,"Alt mana recovery");
        Expect(charm.Slot=="charms" && charm.Matched==3 && charm.Focus.Contains("trigger"),"Alt charm checklist");
        foreach(var item in new[]{life,mana,charm}){
            Expect(GearScore.Rate(item,b)==null && Reference.Read(item)==null,"no fit or saved utility reference");
            var metrics=Reference.Read(item,true);
            Expect(metrics.Get("Charges per use")!=null && metrics.Get("Max charges")!=null,"charge cost and capacity");
        }
        Expect(Reference.Read(life,true).Get("Life recovered")=="920" && Reference.Read(life,true).Get("Recovery (s)")=="2" &&
            Reference.Read(life,true).Get("Charges gained")=="25%","flask totals and modifier stay separate");
        Expect(Reference.Read(charm,true).Get("Charges/sec")=="0.2","charm passive charge gain");
        var other=read(new[]{"Staunching Charm","Lasts 3 Seconds","Consumes 30 of 40 Charges on use"});
        var second=read(new[]{"Thawing Charm of the Wide","Lasts 3.6 Seconds","Consumes 40 of 50 Charges on use",
            "20% increased Duration","25% increased maximum Charges"});
        var smaller=read(new[]{"Lesser Life Flask","Recovers 50 Life over 3 Seconds","Consumes 10 of 60 Charges on use"});
        var smallerMana=read(new[]{"Medium Mana Flask","Recovers 70 Mana over 3 Seconds","Consumes 10 of 65 Charges on use"});
        foreach(bool detailed in new[]{false,true}){
            Func<Item,Item,Comparison> pair=(x,y)=>Comparison.Match(x,y,true,false,b,Rectangle.Empty,true,detailed);
            Expect(pair(life,mana)==null && pair(other,charm)==null && pair(life,charm)==null,"never mix utility types");
            Expect(pair(life,smaller).Keys.Contains("Life recovered") && pair(smallerMana,mana).Keys.Contains("Mana recovered"),"flask totals compared");
            var view=pair(charm,second);
            Expect(view.Keys.Contains("Duration (s)") && view.Keys.Contains("Max charges") && view.Checklist.Pick==null &&
                view.Verdict==null && view.Checklist.SwapRequest==null && !view.TrackEquipped(b),"same charm values without swapping or tracking");
            Expect(!detailed || view.Checklist.Reasons.Count>0,"detailed utility tradeoffs");
            var neutral=Comparison.Match(life,smaller,false,false,b,Rectangle.Empty,true,detailed,true);
            Expect(!neutral.LeftConfirmed && neutral.Delta("Life recovered")=="" && neutral.Verdict==null,"no manual side for utilities");
            using(var frame=new Bitmap(1600,1000)){
                var box=view.Place(frame,new Point(1500,900));
                Expect(!box.IsEmpty,"utility comparison fits");
                using(var card=view.Render(box.Size))Expect(card.Width==box.Width,"utility renders offscreen");
            }
        }
        Expect(read(new[]{"Ultimate Life Flask","Recovers 200 Mana over 2 Seconds"})==null,"wrong resource rejected");
        Expect(read(new[]{"Ultimate Life Flask","Recovers 200 Mana over 2 Seconds","Consumes 10 of 75 Charges on use"})==null,
            "charge cost cannot rescue a contradictory flask");
        Expect(read(new[]{"Thawing Charm","Ruby Charm","Lasts 3 Seconds"})==null,"mixed charm cards");
        Expect(read(new[]{"Thawing Charm","Lasts ٢ Seconds"})==null,"unsupported digits rejected");
        Expect(read(new[]{"Charm","Lasts 3 Seconds"})==null,"no generic charm guess");
        Expect(read(new[]{"Thawing Charm","Currently has 20 Charges"})==null,"ignore transient charges");
        Expect(read(new[]{"Thawing Charm","Consumes 45 of 40 Charges on use"})==null,"reject impossible costs");
        var repeated=read(new[]{"Thawing Charm","Lasts 3 Seconds","Lasts 4 Seconds","Consumes 30 of 40 Charges on use"});
        Expect(Comparison.Match(repeated,second,true,false,b,Rectangle.Empty)==null,"no duplicate utility metrics");
        var belt=read(new[]{"Double Belt","Has 3 Charm Slots","+24 to Strength","+80 to maximum Life","+31% to Fire Resistance"});
        var fewer=read(new[]{"Fine Belt","Has 1 Charm Slot","+24 to Strength","+120 to maximum Life","+31% to Fire Resistance"});
        var belts=Comparison.Match(belt,fewer,true,false,b,Rectangle.Empty);
        Expect(belt.Matched==3 && belts.Keys.Contains("Charm slots") && belts.Delta("Charm slots")=="−2" &&
            belts.Verdict.Kind==GearVerdict.CheckFirst && belts.Verdict.Detail.Contains("3 → 1"),"more life cannot hide lost belt slots");
        var unseen=read(new[]{"Fine Belt","+24 to Strength","+120 to maximum Life","+31% to Fire Resistance"});
        Expect(Comparison.Match(belt,unseen,true,false,b,Rectangle.Empty).Verdict.Detail.Contains("check spare"),
            "missing belt slot count stays unknown");
    }
    static void EquipmentChecks(Model model){
        const string boot=@"{ 'inventoryId':'Boots','name':'Fleet','baseType':'Bound Boots',
            'explicitMods':['20% increased Movement Speed','+63 to maximum [Life]'] }";
        const string more=@",{ 'inventoryId':'Ring','baseType':'Iron Ring','explicitMods':['+30 to maximum Life'] },
            { 'inventoryId':'Ring2','baseType':'Iron Ring','implicitMods':['+50 to maximum Life'] },
            { 'inventoryId':'Weapon','baseType':'Greatbow','properties':[
                {'name':'[Physical Damage]','values':[['150-250',1]]},
                {'name':'Elemental Damage','values':[['10-20',4],['30-40',5]]},
                {'name':'Attacks per Second','values':[['1.50',0]]}] },
            { 'inventoryId':'Offhand','baseType':'Broadhead Quiver','explicitMods':['18% increased Projectile Speed'] },
            { 'inventoryId':'Weapon2','baseType':'Greatbow','properties':[] },
            { 'inventoryId':'Helm','baseType':'Ancestral Tiara','properties':[{'name':'Energy Shield','values':[['245',1]]}] },
            { 'inventoryId':'BodyArmour','baseType':'Monastic Garb','properties':[{'name':'[Evasion|Evasion Rating]','values':[['279',1]]}] },
            { 'inventoryId':'Belt','baseType':'Double Belt','explicitMods':['+25 to Strength'] },
            { 'inventoryId':'Amulet','baseType':'Amber Amulet','explicitMods':['+32 to Spirit'] },
            { 'inventoryId':'Gloves','baseType':'Bound Cuffs','runeMods':['+25% to Fire Resistance'],'explicitMods':['+72 to maximum Life'] }";
        const string payload="{'character':{'name':'Sample','league':'Test','realm':'poe2','equipment':["+boot+more+"]}}";
        Func<string,Equipment> read=json=>Equipment.Read(new System.IO.MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(json.Replace('\'','"'))),model);
        var all=read(payload);
        Expect(all.Count==10,"all equipment slots including both rings");
        foreach(var b in Build.Defaults()){
            Expect(all.Preview(b).Contains("10 of 10") && b.Saved("boots")==null,"preview never commits");
            all.Apply(b);
            Expect(b.Saved("rings").Get("Life")=="30" && b.ForRing(2).Saved("rings").Get("Life")=="50","ring IDs");
            Expect(b.Saved("bows").Get("Physical damage/sec")=="300" && b.Saved("bows").Get("Elemental damage/sec")=="75","first weapon set");
            Expect(b.Saved("body armours").Get("Evasion")=="279" && b.Saved("helmets").Get("Energy shield")=="245","displayed defense");
            Expect(b.Saved("boots").Get("Life")=="63" && b.Saved("gloves").Get("Fire resist")=="25%","linked text and runes");
            foreach(var row in Examples.Items.Take(9)){
                var i=model.Read(row,b);
                Expect(b.Saved(i.Slot)!=null && i.Changes.Length>0,"compared "+i.Slot+" for "+b.Name);
            }
            Expect(model.Read(Examples.Items[2],b).Comparison.Contains("20% → 30%"),"import to comparison");
            var partial=read(payload.Replace(more,""));
            Expect(partial.Preview(b).Contains("1 of 10") && b.Saved("rings")!=null,"cancel preserves previous set");
            partial.Apply(b);
            Expect(b.Saved("boots")!=null && b.Saved("bows")==null && b.Saved("rings")==null && b.ForRing(2).Saved("rings")==null,"confirmed replacement clears stale gear");
        }
        var second=read(payload.Replace(boot+more,"{'inventoryId':'Ring2','baseType':'Iron Ring','explicitMods':['+33 to maximum Life']}"));
        var only=Build.Defaults()[0];
        second.Apply(only);
        Expect(only.Ring==2 && only.Saved("rings").Get("Life")=="33" && only.ForRing(1).Saved("rings")==null,"only second ring present");
        var minimal=payload.Replace(more,"");
        foreach(var bad in new[]{"{}",new string('x',4194305),payload.Substring(0,payload.Length-5),payload.Replace("poe2","pc"),
            minimal.Replace("Bound Boots","Iron Ring"),minimal.Replace(boot,boot+","+boot),
            minimal.Replace("Boots','name","Weapon2','name"),minimal.Replace("'name':'Fleet'","'identified':false"),
            minimal.Replace("equipment","inventory"),minimal.Replace("Sample","") }){
            bool rejected=false;
            try{read(bad);}catch(System.IO.InvalidDataException){rejected=true;}
            catch(System.Runtime.Serialization.SerializationException){rejected=true;}
            catch(System.Xml.XmlException){rejected=true;}
            Expect(rejected,"reject wrong or incomplete response");
        }
        Expect(read(payload.Replace("'realm':'poe2'","'realm':'pc','skills':[]")).Count==10,"platform realm with PoE 2 skills");
    }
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
    static void PartialEquippedChecks(Model model){
        foreach(bool detailed in new[]{false,true})
        foreach(bool left in new[]{false,true}){
            var build=Build.Defaults()[0];
            var full=model.Read(new[]{"Dusk Stride","Bound Boots","30% increased Movement Speed",
                "+63 to maximum Life","+38% to Fire Resistance"},build);
            var partial=model.Read(new[]{"Dusk Stride","Bound Boots","+63 to maximum Life"},build);
            var other=model.Read(new[]{"Ash Stride","Bound Boots","15% increased Movement Speed","+63 to maximum Life"},build);
            Expect(build.Inspect("boots",full),"seed worn boots");
            Func<Item,Item,Comparison> compare=(worn,candidate)=>Comparison.Match(left?worn:candidate,left?candidate:worn,
                left,!left,build.Snapshot(),Rectangle.Empty,true,detailed);
            Expect(compare(full,other).Verdict.Title=="KEEP","complete 30 vs 15 speed");
            var uncertain=compare(partial,other);
            Expect(uncertain.Verdict.Title=="CHECK FIRST" && uncertain.Verdict.Detail.Contains("boots") &&
                uncertain.Checklist.Pick==null && uncertain.Checklist.Rows.Count==0 && uncertain.Keys.Length==0,
                "partial equipped boots cannot authorize a replacement, left="+left+" detailed="+detailed);
            var manual=Comparison.Match(partial,other,false,false,build.Snapshot(),Rectangle.Empty,true,detailed,true);
            Expect(!manual.LeftConfirmed && manual.Checklist.Pick==null && !manual.TrackEquipped(build),"manual left also rejects incomplete reading");
            var disabled=Comparison.Match(partial,other,true,false,build.Snapshot(),Rectangle.Empty,false,detailed);
            Expect(disabled.Checklist.Pick==null && !disabled.Verdict.Detail.Contains("Alt"),"no disabled Alt prompt");
            Expect(build.SeenOnAlt("boots") && build.Saved("boots").Get("Move speed")=="30%","cancel before writeback");
            Expect(!uncertain.TrackEquipped(build) && build.NeedsCheck("boots") && build.Saved("boots")==null,"hide rejected reference");
            Expect(compare(partial,other).Checklist.Pick==null && !build.Inspect("boots",partial),"pending keeps completeness guard");
            Expect(compare(other,full).TrackEquipped(build) && build.Saved("boots").Get("Move speed")=="15%","different named pair can replace");
            var ring=model.Read(new[]{"Sun Band","Iron Ring","+50 to maximum Life","+30% to Cold Resistance"},build);
            var spare=model.Read(new[]{"Moon Band","Iron Ring","+70 to maximum Life","+32% to Cold Resistance"},build);
            Expect(build.Inspect("rings",ring) && build.Inspect("rings2",spare),"both ring positions confirmed");
            build.Ring=left?1:2;
            var rings=compare(ring,spare);
            Expect(rings.Checklist.Pick!=null && !rings.TrackEquipped(build) && build.SeenOnAlt("rings"),"ring caption has no write position");
            var shortRing=model.Read(new[]{"Sun Band","Iron Ring","+50 to maximum Life"},build);
            Expect(compare(shortRing,spare).Checklist.Pick==null && build.ForRing(1).SeenOnAlt("rings") &&
                build.ForRing(2).SeenOnAlt("rings"),"partial ring checks both without assigning one");
        }
    }
    static void BowIdentityChecks(Model model){
        var build=Build.Defaults()[0];
        Func<string[],Item> bow=accuracy=>model.Read(new[]{"Winter Branch","Greatbow","Physical Damage: 177-350",
            "Attacks per Second: 1.27","50% reduced Projectile Range","+3 to Level of all Projectile Skills"}
            .Concat(accuracy).Select((s,i)=>new Fragment{Text=s,Box=new Rectangle(80,20+30*i,300,22)}),build);
        const string first="+74 to Accuracy Rating",second="+57 to Accuracy Rating",total="+131 to Accuracy Rating";
        var split=bow(new[]{first,second});
        var combined=bow(new[]{total});
        var spare=model.Read(new[]{"Ash Branch","Greatbow","Physical Damage: 150-250","Attacks per Second: 1.00",
            "+165 to Accuracy Rating","+2 to Level of all Projectile Skills"},build);
        Expect(build.Inspect("bows",split) && split.ReadyToCompare && build.Saved("bows").Get("Accuracy")=="131",
            "Alt identifies the two distinct flat bow Accuracy rows");
        foreach(bool reverse in new[]{false,true})
        foreach(bool detail in new[]{false,true}){
            Func<Item,Item,Comparison> match=(a,b)=>Comparison.Match(reverse?b:a,reverse?a:b,false,false,
                build.Snapshot(),Rectangle.Empty,true,detail);
            foreach(var shown in new[]{combined,split,bow(new[]{second,first})}){
                var result=match(shown,spare);
                Expect(result.Verdict.Title=="KEEP" && result.Verdict.Detail.Contains(reverse?"right":"left")
                    && result.Verdict.Condition.Contains("−34 Accuracy"),"same equipped bow across normal and detailed cards");
            }
            foreach(var partial in new[]{bow(new[]{first}),bow(new[]{second}),bow(new[]{"+130 to Accuracy Rating"}),
                bow(new[]{"+73 to Accuracy Rating","+58 to Accuracy Rating"})}){
                var miss=match(partial,spare);
                Expect(miss.Checklist.Pick==null && !miss.Verdict.Detail.Contains("Hold Alt") && !miss.Verdict.Next.Contains("Hold Alt"),
                    "a mismatched Shift read explains the failed match instead of repeating the first step");
            }
            var weak=Build.Defaults()[0];
            Expect(weak.Inspect("bows",spare),"save weaker bow");
            var upgrade=Comparison.Match(reverse?spare:split,reverse?split:spare,false,false,weak,Rectangle.Empty,true,detail);
            Expect(upgrade.Verdict.Title=="REPLACE" && upgrade.Verdict.Detail.Contains(reverse?"right":"left"),
                "the better bow also wins as a detailed spare");
        }
        var stashRows=new[]{"Ash Barrage","Tribal Bow","Physical Damage: 53-79","Elemental Damage: 23-36, 4-80",
            "Attacks per Second: 1.15","Targets can be affected by +1 of your poisons at the same time",
            "PRICE CHECK","43% increased Physical Damage","Adds 23 to 36 Cold Damage","Adds 4 to 80 Lightning Damage"}
            .Select((s,i)=>new Fragment{Text=s,Box=s=="PRICE CHECK"?new Rectangle(4,261,86,12):new Rectangle(180,30*i,320,22)}).ToArray();
        var stash=model.Read(stashRows,build);
        Expect(stash.Matched==2,"small Price Check label at the side cannot hide bow damage rows");
        stashRows[6].Box=new Rectangle(290,180,100,22);
        Expect(model.Read(stashRows,build).Matched==0,"a centered Price Check footer still ends the item");
        var worn=bow(new[]{total,"Bow Attacks fire an additional Arrow"});
        var stashBuild=Build.Defaults()[0];
        Expect(stashBuild.Inspect("bows",bow(new[]{first,second,"Bow Attacks fire an additional Arrow"})),"inspect the worn stash comparison bow");
        foreach(bool reverse in new[]{true,false}){
            var pair=Comparison.Match(reverse?stash:worn,reverse?worn:stash,false,false,stashBuild.Snapshot(),Rectangle.Empty);
            Expect(pair.Verdict.Title=="KEEP" && pair.Verdict.Detail.Contains(reverse?"right":"left") &&
                pair.Verdict.Condition.Contains("range"),"worn physical bow beats the mixed spare even counting its elemental damage");
        }
        Expect(Comparison.Match(combined,stash,true,false,build,Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
            "no mixed-damage decision without a confirmed extra arrow");
        Expect(Comparison.Match(stash,worn,true,false,Build.Defaults()[0],Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
            "never infer that a missing elemental damage row is zero to approve a swap");
        foreach(string element in new[]{"23-","300-400"}){
            var uncertain=Examples.Regrade(stash,build);
            uncertain.Properties[1]="Elemental Damage: "+element;
            Expect(Comparison.Match(worn,uncertain,true,false,stashBuild,Rectangle.Empty).Verdict.Kind==GearVerdict.CheckFirst,
                "malformed or stronger elemental damage blocks a mixed bow decision");
        }
        var overlap=bow(new[]{first,second});
        overlap.Stats.Last().Box=overlap.Stats[overlap.Stats.Count-2].Box;
        var noPosition=bow(new[]{first,second});
        noPosition.Stats.Last().Box=Rectangle.Empty;
        foreach(var bad in new[]{overlap,noPosition,bow(new[]{first,first}),bow(new[]{first,second,first}),
            bow(new[]{first,"+57% to Accuracy Rating"}),bow(new[]{first,"57% increased Accuracy Rating"}),
            bow(new[]{first,second,"10% increased Accuracy Rating"})}){
            var fresh=Build.Defaults()[0];
            Expect(!fresh.Inspect("bows",bad) && !fresh.SeenOnAlt("bows"),"duplicate or mixed Accuracy stays unconfirmed");
            var failed=Comparison.Match(bad,spare,false,false,fresh.Snapshot(),Rectangle.Empty);
            Expect(failed.Checklist.Pick==null && !failed.Verdict.Detail.Contains("Hold Alt"),"failed Alt avoids a repeated prompt");
        }
        Expect(build.Track(Reference.Read(combined)) && build.SeenOnAlt("bows"),"same caption keeps an existing Alt match");
        Expect(build.Inspect("bows",combined),"a reread of the total keeps the split evidence");
        Expect(!build.Inspect("bows",bow(new[]{first})) && !build.SeenOnAlt("bows"),"one fragment cannot overwrite the confirmed total");
        Expect(build.Inspect("bows",combined) && build.Track(Reference.Read(spare)) && !build.SeenOnAlt("bows"),
            "a different caption clears Alt evidence");
    }
    static void AltMatchChecks(Model model){
        var build=Build.Defaults()[0];
        var rows=new[]{"Dusk Stride","Bound Boots","Evasion Rating: 279","20% increased Movement Speed",
            "+63 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"};
        Func<string[],Item> read=lines=>model.Read(lines,build);
        Func<Item,Item,Comparison> pair=(a,b)=>Comparison.Match(a,b,false,false,build,Rectangle.Empty);
        Action<Item,Item,string> neutral=(a,b,reason)=>{
            var result=pair(a,b);
            Expect(result!=null && result.Checklist.Pick==null && result.Delta("Life")=="" &&
                result.Verdict.Title=="WORN ITEM UNKNOWN",reason);
        };
        var worn=read(rows);
        var faster=read(new[]{"Fleet March","Bound Boots","Evasion Rating: 345","30% increased Movement Speed",
            "+105 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        build.Remember(Reference.Read(worn));
        neutral(worn,faster,"a manual reference cannot establish the equipped side");
        using(var scene=Pair(false)){
            var manual=Comparison.Read(scene,new Point(1550,636),model,build,true,false,true).Result;
            Expect(manual.LeftConfirmed && manual.Delta("Life")=="+42" && !manual.TrackEquipped(build),"opted in backpack layout");
            var unknown=Comparison.Read(scene,new Point(1430,500),model,build,true,false,true).Result;
            Expect(unknown!=null && !unknown.LeftConfirmed && unknown.Checklist.Pick==null,"outside backpack stays neutral");
        }
        Expect(build.Inspect("boots",worn),"confirm the worn boots with Alt");
        var saved=build.Saved("boots");
        using(var frame=Pair(false)){
            var result=Comparison.Read(frame,new Point(1550,636),model,build.Snapshot()).Result;
            Expect(result!=null && result.Delta("Life")=="+42" && result.Delta("Fire resist")=="−12%",
                "two unmarked OCR cards use the confirmed Alt item");
            Expect(!result.TrackEquipped(build) && build.SeenOnAlt("boots") && build.Saved("boots")==saved,
                "an inferred side never writes back or replaces Alt confirmation");
        }
        var confirmed=Comparison.Match(faster,worn,false,false,build,Rectangle.Empty,true,false,true);
        Expect(!confirmed.LeftConfirmed && confirmed.Delta("Life")=="+42","Alt match overrides layout");
        var disabled=Comparison.Match(worn,faster,false,false,build,Rectangle.Empty,false);
        Expect(disabled.Checklist.Pick==null && !disabled.Verdict.Detail.Contains("Alt"),
            "disabled tracking gives no Alt prompt or inferred side");
        using(var misplaced=Boots(true,20,false,false,441)){
            var result=Comparison.Read(misplaced,new Point(1550,636),model,build).Result;
            Expect(result!=null && result.Checklist.Pick==null,"a misplaced caption blocks an Alt match");
        }
        var weaker=read(new[]{"Dust March","Bound Boots","Evasion Rating: 211","15% increased Movement Speed",
            "+45 to maximum Life","+38% to Fire Resistance","+24 to Dexterity"});
        Expect(pair(worn,weaker).Verdict.Title=="KEEP" && pair(weaker,worn).Verdict.Detail.Contains("right"),
            "a weaker alternative points back to the Alt match");
        var left=pair(read(rows),faster);
        var right=pair(faster,read(rows));
        Expect(left.Verdict.Title=="REPLACE" && left.Verdict.Detail.Contains("right") &&
            right.Verdict.Title=="REPLACE" && right.Verdict.Detail.Contains("left") &&
            left.Delta("Life")=="+42" && right.Delta("Life")=="+42","Alt matching follows the worn item across sides");
        Expect(Comparison.Match(worn,faster,false,true,build,Rectangle.Empty).Delta("Life")=="−42",
            "an explicit equipped caption overrides the previous Alt reading");
        neutral(worn,read(rows),"two matching cards cannot identify a side");
        neutral(read(new[]{"Other Stride"}.Concat(rows.Skip(1)).ToArray()),faster,"same rolls with a different name");
        neutral(read(rows.Select(x=>x=="Bound Boots"?"Rawhide Boots":x).ToArray()),faster,"same name and rolls with a different base");
        neutral(read(rows.Select(x=>x.Replace("+63","+64")).ToArray()),faster,"a changed roll breaks the match");
        neutral(read(rows.Take(rows.Length-1).ToArray()),faster,"a partial reread cannot identify a side");
        neutral(worn,read(rows.Select(x=>x.Replace("+63","+64")).ToArray()),"two cards with the same name are uncertain");
        var uncertain=read(new[]{"Fleet March","Bound Boots","30% increased Movement Speed",
            "+105 to maximum Life","+85 to maximum Life"});
        var conflict=Comparison.Match(worn,uncertain,false,true,build,Rectangle.Empty);
        Expect(conflict!=null && !conflict.TrackEquipped(build) && !build.SeenOnAlt("boots"),
            "a rejected captioned item revokes the previous Alt match");
        neutral(worn,faster,"a rejected equipped reading cannot reverse the next verdict");
        Expect(build.Inspect("boots",worn),"repeat a full inspection");
        var changed=read(rows.Take(rows.Length-1).Select(x=>x.Replace("+63","+64")).ToArray());
        Expect(!build.Inspect("boots",changed) && !build.SeenOnAlt("boots"),
            "a changed roll cannot excuse a missing roll on the same named item");
        neutral(worn,faster,"a rejected Alt inspection revokes the previous match");
        Expect(build.Inspect("boots",worn),"a full reread restores the match");
        build.Inventory.Pending.Add("boots");
        neutral(worn,faster,"a pending slot blocks a previous Alt match");
        var partial=read(rows.Take(rows.Length-1).ToArray());
        Expect(!build.Inspect("boots",partial) && !build.Track(Reference.Read(partial)) && build.NeedsCheck("boots"),
            "a pending change cannot bypass incomplete reread checks");
        Expect(build.Inspect("boots",worn) && !build.NeedsCheck("boots"),"a full inspection restores the reference");
        build.ClearTracked();
        neutral(worn,faster,"turning off tracking clears Alt evidence");
        var unnamed=read(rows.Skip(1).ToArray());
        Expect(build.Inspect("boots",unnamed),"stat comparison can use an unnamed item");
        neutral(unnamed,faster,"the base name alone is not an identity");
        var sparse=read(new[]{"Swift Stride","Bound Boots","20% increased Movement Speed"});
        Expect(build.Inspect("boots",sparse),"stat comparison can use one number");
        neutral(sparse,faster,"one matching number cannot establish direction");
        var ring=read(Examples.Items[7]);
        Expect(build.Inspect("rings",ring),"confirm a ring on Alt");
        neutral(ring,read(new[]{"Silver Band","Iron Ring","+79 to maximum Life","+30% to Cold Resistance"}),
            "one known ring does not establish the comparison position");
        var notManual=Comparison.Match(ring,read(new[]{"Silver Band","Iron Ring","+79 to maximum Life","+30% to Cold Resistance"}),
            false,false,build,Rectangle.Empty,true,false,true);
        Expect(!notManual.LeftConfirmed && notManual.Checklist.Pick==null,"never infer ring position from manual left");
        build.Inventory.Pending.UnionWith(new[]{"rings","rings2","belts"});
        build.FilterChanges();
        Expect(build.Inventory.Pending.SetEquals(new[]{"rings"}),"ring changes respect each position's own reference");
    }

    static void CompareChecks(Model model,string output){
        var build=Build.Defaults()[0];
        var pointer=new Point(1550,636);
        using(var frame=Pair()){
            var pair=Comparison.Read(frame,pointer,model,build).Result;
            Expect(pair!=null,"two distinct boot cards detected");
            Expect(build.Saved("boots")==null && pair.TrackEquipped(build) && build.Saved("boots").Get("Life")=="63","only commit a completed comparison");
            Console.WriteLine("Shift fixture "+pair.Cards+" "+string.Join(", ",pair.Keys.Select(k=>k+" "+pair.Delta(k))));
            var box=pair.Place(frame,pointer);
            Expect(pair.Checklist.Pick.Action=="Use candidate if your gear allows" && pair.Checklist.Pick.Reason=="−12% Fire resist  ·  −3 Dex",
                "show both conditions even when all targets match");
            using(var warning=pair.Render(box.Size)){
                CheckBanner(warning,GearVerdict.CheckFirst);
            }
            Expect(box.Top>=621 && box.Top<=628 && Math.Abs(box.Left+box.Right-2*960)<=5,
                "Shift hugs the last modifier, not OCR padding "+box);
            using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Gold,box.Left,box.Top+10,box.Width,20);
            Expect(pair.Place(frame,pointer)==box,"textured inventory below stays centered");
            Expect(box.Height>=320,"room for the build pick, its condition and all five readings");
            Expect(box.Height>200 && pair.Checklist.Total==3 && pair.Checklist.Left==3 && pair.Checklist.Right==3,"five shared rows and the Early boots checklist");
            Expect(!box.IsEmpty && !box.IntersectsWith(pair.Cards) && !box.Contains(pointer),"card placement");
            using(var layer=pair.Render(box.Size)){
                if(output!=null){
                    using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,box.Location);
                    using(var image=frame.Clone(new Rectangle(357,226,1206,box.Bottom-190),PixelFormat.Format32bppArgb))
                        image.Save(output,ImageFormat.Png);
                }
            }
            var alternate=pair.Place(frame,new Point(box.Left+5,box.Top+5));
            Expect(!alternate.IsEmpty && !alternate.IntersectsWith(pair.Cards) && alternate!=box,"move panel off cursor");
            Expect(pair.Delta("Move speed")=="+10%" && pair.Delta("Life")=="+42" && pair.Delta("Fire resist")=="−12%","OCR signed changes");
        }
        if(output!=null)return;
        using(var misplaced=Boots(true,20,false,false,441)){
            var bad=Comparison.Read(misplaced,pointer,model,build,true,false,true).Result;
            Expect(bad!=null && !bad.TrackEquipped(build) && bad.Checklist.Pick==null,"ignore an equipped word in the tooltip body");
        }
        foreach(bool lowerLeft in new[]{true,false}){
            using(var uneven=Pair()){
                int x=lowerLeft?400:960;
                using(var strip=uneven.Clone(new Rectangle(x,252,560,380),PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(uneven)){
                    g.FillRectangle(Brushes.Black,x,252,560,380);
                    g.DrawImageUnscaled(strip,x,340);
                }
                var result=Comparison.Read(uneven,pointer,model,build).Result;
                Expect(result!=null,"read offset tooltips on both sides");
                var anchored=result.Place(uneven,pointer);
                Expect(anchored.Top>=709 && anchored.Top<=716 && Math.Abs(anchored.Left+anchored.Right-1920)<=5,
                    "center under the lower tooltip "+lowerLeft+" "+anchored);
            }
        }
        using(var separated=Pair(true,235))
            Expect(Comparison.Read(separated,pointer,model,build).Result==null,"unrelated distant tooltips");
        using(var frame=Pair(false)){
            var neutral=Comparison.Read(frame,pointer,model,build).Result;
            Expect(neutral!=null&&neutral.Delta("Life")=="","missing label never establishes an equipped item");
            Expect(!neutral.TrackEquipped(build) && build.Saved("boots").Get("Life")=="63","no label cannot change tracked gear");
            using(var layer=neutral.Render(neutral.Place(frame,pointer).Size))
                Expect(layer.GetPixel(20,20).A>230,"unlabelled pair remains visible");
        }
        using(var frame=Pair())
        using(var wide=new Bitmap(2200,1080)){
            using(var g=Graphics.FromImage(wide)){
                g.DrawImageUnscaled(frame,0,0);
                g.DrawImage(frame,new Rectangle(1530,294,540,326),new Rectangle(410,294,540,326),GraphicsUnit.Pixel);
            }
            Expect(Comparison.Read(wide,new Point(1200,700),model,build).Result==null,"three cards are ambiguous");
        }
        Func<string[],Item> read=lines=>model.Read(lines,build);
        var a=read(new[]{"Bound Boots","+63 to maximum Life","+34 to Dexterity"});
        var b=read(new[]{"Bound Boots","+105 to maximum Life","+34 to Dexterity"});
        var c=read(new[]{"Bound Boots","+55 to Strength"});
        var ring=read(new[]{"Iron Ring","+63 to maximum Life"});
        var saved=Reference.Read(c);
        build.Remember(saved);
        var area=new Rectangle(20,130,720,310);
        var cold=read(new[]{"Iron Ring","Adds 12 to 35 Cold Damage to Attacks"});
        var other=read(new[]{"Iron Ring","Adds 9 to 40 Cold Damage to Attacks"});
        Expect(Comparison.Match(cold,other,true,false,build,area).Delta("Cold to attacks")=="","keep both endpoints of a damage range");
        var switched=Comparison.Match(a,b,false,true,build,area);
        Expect(switched.Delta("Life")=="−42" && switched.Delta("Dexterity")=="" && build.Saved("boots")==saved,"equipped on right, tie, saved gear untouched");
        Expect(Comparison.Match(a,b,true,true,build,area)==null && Comparison.Match(a,null,true,false,build,area)==null,"reject two equipped or missing");
        Expect(Comparison.Match(a,c,false,true,build,area).Keys.Length==0,"different rolls still allow target comparison");
        Expect(Comparison.Match(a,ring,true,false,build,area)==null,"reject mixed slots");
        using(var frame=new Bitmap(800,600)){
            var box=switched.Place(frame,Point.Empty);
            Expect(!box.IsEmpty && !box.IntersectsWith(area),"small frame");
            using(var layer=switched.Render(box.Size))Expect(layer.Width==360,"minimum size");
            using(var g=Graphics.FromImage(frame))g.Clear(Color.DarkGoldenrod);
            Expect(switched.Place(frame,Point.Empty)==box,"keep visible rows on a bright background");
            var low=new Rectangle(40,280,690,240);
            var compact=Comparison.Match(a,b,true,false,build,low);
            var under=compact.Place(frame,Point.Empty);
            Expect(under.Top==525 && under.Right<=800 && under.Bottom<=600 && under.Left+under.Right==low.Left+low.Right,
                "keep the verdict below a low pair even with room above");
            var moved=compact.Place(frame,new Point(385,530));
            Expect(!moved.IsEmpty && moved.Bottom<=low.Top && !moved.IntersectsWith(low),"blocked bottom uses safe fallback");
            Expect(Comparison.Match(a,b,true,false,build,new Rectangle(0,0,800,600)).Place(frame,Point.Empty).IsEmpty,"skip when no space");
        }
    }
    static void SimulationChecks(Model model){
        var build=Build.Defaults()[0];
        build.PobPath="linked.xml";
        var old=model.Read(new[]{"Winter Step","Bound Boots","20% increased Movement Speed","+63 to maximum Life","+38% to Fire Resistance"},build);
        var next=model.Read(new[]{"Light Step","Bound Boots","30% increased Movement Speed","+105 to maximum Life","+38% to Fire Resistance"},build);
        foreach(int h in new[]{720,1088,1369,1700})
        using(var frame=new Bitmap(h*16/9,h)){
            var cards=new Rectangle(0,0,frame.Width,h*84/100);
            var pair=Comparison.Match(old,next,true,false,build,cards,true,true);
            var box=pair.Place(frame,Point.Empty);
            Expect(pair.Checklist.Simulation!=null && !box.IsEmpty && box.Top>cards.Bottom,"pending PoB fits below cards");
            // The worker accepts up to 24 letters. Even the last digit of a loss must survive.
            string prefix="PoB map · "+new string('W',24)+" DPS +100.0% · EHP -10.";
            using(var pending=pair.Render(box.Size)){
                pair.Checklist.Simulation=prefix+"1%";
                using(var first=pair.Render(box.Size)){
                    pair.Checklist.Simulation=prefix+"9%";
                    Expect(pair.Place(frame,Point.Empty)==box,"PoB result keeps pending bounds");
                    using(var second=pair.Render(box.Size)){
                        int changed=0,above=0;
                        for(int y=0;y<box.Height;y++)for(int x=0;x<box.Width;x++){
                            if(first.GetPixel(x,y)!=second.GetPixel(x,y))changed++;
                            if(y<box.Width*pair.Verdict.Height/500 && pending.GetPixel(x,y)!=second.GetPixel(x,y))above++;
                        }
                        Expect(changed>0 && above==0,"visible EHP digit with unchanged verdict at "+box.Width);
                    }
                }
            }
        }
    }
    static void ChecklistChecks(Model model,string output){
        var builds=Build.Defaults();
        var hybrid=builds[2];
        var pointer=new Point(1550,636);
        using(var frame=Boots(true,20,true)){
            var pair=Comparison.Read(frame,pointer,model,hybrid).Result;
            Expect(pair!=null,"read both Hybrid boots");
            var list=pair.Checklist;
            Console.WriteLine("Hybrid changes "+string.Join(", ",pair.Keys.Select(k=>k+" "+pair.Delta(k))));
            Expect(list.Pick.Action=="Keep equipped for now" && list.Pick.Reason.Contains("38% Fire resist on equipped"),"hold when a resistance disappears");
            Expect(list.Profile==hybrid.Name && list.Left==2 && list.Right==2 && list.Total==4,"Hybrid counts");
            Expect(list.Summary=="Trade-off" && list.Rows.Count==4 &&
                list.Rows.Any(r=>r.Key=="Gain" && r.Value=="Move speed  ·  30%") &&
                list.Rows.Any(r=>r.Key=="Lose" && r.Value=="Elemental resist  ·  38% fire") &&
                list.Rows.Any(r=>r.Key=="Still need" && r.Value=="Energy shield") &&
                list.Rows.Any(r=>r.Key=="Both" && r.Value=="Evasion"),"all four states from one OCR pair");
            Expect(pair.Delta("Life")=="+42" && pair.Delta("Evasion")=="+60" &&
                pair.Delta("Move speed")=="" && pair.Delta("Fire resist")=="","never substitute zero for a missing roll");
            var box=pair.Place(frame,pointer);
            Expect(!box.IsEmpty && !box.IntersectsWith(pair.Cards) && !box.Contains(pointer),"checklist clears cards and cursor");
            using(var layer=pair.Render(box.Size)){
                if(output!=null){
                    using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,box.Location);
                    using(var image=frame.Clone(new Rectangle(357,226,1206,box.Bottom-190),PixelFormat.Format32bppArgb))
                        image.Save(output,ImageFormat.Png);
                }
            }
        }
        if(output!=null)return;

        var area=new Rectangle(20,130,720,310);
        var early=builds[0];
        var a=model.Read(new[]{"Bound Boots","+55 to maximum Life"},early);
        var b=model.Read(new[]{"Bound Boots","30% increased Movement Speed"},early);
        var offTarget=Comparison.Match(model.Read(new[]{"Bound Boots","+55 to Strength"},early),
            model.Read(new[]{"Bound Boots","+24 to Dexterity"},early),true,false,early,area);
        Expect(offTarget!=null && offTarget.Checklist.Rows.First().Key=="Still need" &&
            offTarget.Checklist.Left==0 && offTarget.Checklist.Right==0,"show missing priorities even with no hits or shared values");
        var disjoint=Comparison.Match(a,b,true,false,early,area);
        Expect(disjoint!=null && disjoint.Keys.Length==0 && disjoint.Checklist.Rows.Count==3,"target changes without a shared number");
        var reversed=Comparison.Match(b,a,false,true,early,area);
        Expect(disjoint.Checklist.Rows.SequenceEqual(reversed.Checklist.Rows),"equipped marker controls direction on either side");
        var neutral=Comparison.Match(a,b,false,false,early,area);
        Expect(neutral.Checklist.Summary=="Compare by side" && neutral.Checklist.Rows.Any(r=>r.Key=="Left only" && r.Value=="Life  ·  55")
            && neutral.Checklist.Rows.Any(r=>r.Key=="Right only" && r.Value=="Move speed  ·  30%")
            && !neutral.Checklist.Rows.Any(r=>r.Key=="Gain"||r.Key=="Lose"),"no equipped marker, no directional advice");
        var combined=model.Read(new[]{"Bound Boots","+22% to Fire and Cold Resistances"},early);
        Expect(Reference.Read(combined)==null && Comparison.Match(a,combined,true,false,early,area).Checklist.Right==1,
            "a combined resistance meets one target without creating a saved numeric reference");
        var bad=model.Read(new[]{"Bound Boots","to maximum Life","+19 to Dexterity"},early);
        Expect(Comparison.Match(a,bad,true,false,early,area)==null,"unclear life cannot imply a target loss");
        var malformed=model.Read(new[]{"Bound Boots","Evasion Rating: 2 - 9","+55 to maximum Life"},hybrid);
        var good=model.Read(new[]{"Bound Boots","Evasion Rating: 345","+65 to maximum Life"},hybrid);
        Expect(Comparison.Match(malformed,good,true,false,hybrid,area)==null,"no advice from malformed evasion property");
        var badSpeed=model.Read(new[]{"Bound Cuffs","+54 to maximum Life","1596 increased Attack Speed"},early);
        var gloves=model.Read(new[]{"Bound Cuffs","+66 to maximum Life"},early);
        Expect(Comparison.Match(gloves,badSpeed,true,false,early,area)==null,"unreadable attack speed cannot win a target");
        var repeated=model.Read(new[]{"Bound Boots","+14 to maximum Life","+29 to maximum Life"},early);
        Expect(Comparison.Match(a,repeated,true,false,early,area)==null,"duplicate-only values stay ambiguous");
        var richer=model.Read(new[]{"Bound Boots","+38 to maximum Life","+18% to Cold Resistance","+21% to Fire Resistance"},early);
        var more=Comparison.Match(a,richer,true,false,early,area);
        var less=Comparison.Match(a,richer,false,true,early,area);
        Expect(more.Checklist.Right==2 && more.Checklist.Left==1 && more.Checklist.Rows.Count==3 &&
            more.Checklist.Summary.Contains("Spare") && less.Checklist.Summary.Contains("Equipped") &&
            more.Delta("Life")=="−17","two resistances count once and lower life stays visible");
        var all=model.Read(new[]{"Bound Boots","+14% to all Elemental Resistances"},early);
        Expect(Comparison.Match(a,all,true,false,early,area).Checklist.Rows.Any(r=>r.Value.EndsWith("14% all")),"all elemental resists");
        Expect(more.Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value=="Elemental resist"),"never sum multiple elements");
        var below=model.Read(new[]{"Amber Amulet","+29 to Spirit"},early);
        var at=model.Read(new[]{"Amber Amulet","+30 to Spirit"},early);
        Expect(Comparison.Match(below,at,true,false,early,area).Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value=="30+ Spirit  ·  30"),"respect Spirit cutoff");
        foreach(var preset in builds){
            foreach(var sample in Examples.Items.Take(9)){
                var gear=model.Read(sample,preset);
                var pair=Comparison.Match(gear,gear,true,false,preset,area);
                Expect(pair.Checklist.Profile==preset.Name && pair.Checklist.Total==gear.Targets.Length &&
                    pair.Checklist.Right==gear.Matched && pair.Checklist.Left==gear.Matched &&
                    pair.Checklist.Summary=="Same targets","Alt and Shift agree for "+preset.Name+" "+gear.Slot);
            }
        }
        var custom=new Build("Cold gear"){Custom=true,Want="maximum life, Fire resistance, maximum life",Avoid="fire resistance",Gear="boots"};
        var item=model.Read(new[]{"Bound Boots","+55 to maximum Life","+13% to Fire Resistance"},custom);
        var customPair=Comparison.Match(item,item,true,false,custom,area);
        Expect(customPair.Checklist.Total==2 && customPair.Checklist.Left==1,"custom keyword deduplication and avoid list");
        var wrong=model.Read(new[]{"Iron Ring","+25 to maximum Life"},custom);
        Expect(Comparison.Match(wrong,wrong,true,false,custom,area).Checklist.Total==0,"no build advice outside custom slot");
        using(var frame=new Bitmap(800,600)){
            using(var layer=disjoint.Render(disjoint.Place(frame,Point.Empty).Size))
                Expect(layer.Width==360 && layer.Height>100,"target-only checklist fits at minimum width");
            var dense=Comparison.Match(a,richer,true,false,early,new Rectangle(0,0,800,514));
            var box=dense.Place(frame,Point.Empty);
            Expect(!box.IsEmpty && box.Height<85,"tight space retains the verdict");
            using(var layer=dense.Render(box.Size))Expect(layer.GetPixel(20,20).A>230,"verdict fallback paints");
        }
    }
    static void TrackingChecks(Model model){
        var presets=Build.Defaults();
        var build=presets[2];
        Func<string[],Item> read=lines=>model.Read(lines,build);
        Func<Item,Item,Comparison> pair=(worn,candidate)=>Comparison.Match(worn,candidate,true,false,build,Rectangle.Empty);
        var chest=read(Examples.Items[4]);
        var plain=read(new[]{"Heavy Coat","Monastic Garb","Armour: 220","+54 to maximum Life"});
        var manual=Reference.Read(plain);
        var life=read(new[]{"Stone Guard","Ancestral Tiara","Evasion Rating: 121","+90 to maximum Life","+22 to Intelligence"});
        var shield=read(new[]{"Frost Ward","Ancestral Tiara","Energy Shield: 212","+22 to Intelligence"});
        build.Remember(manual);
        Expect(pair(life,shield).Checklist.Pick.Action=="Keep equipped before Hybrid","no evasion on the original chest");
        build.StageConfirmed=true;
        var swap=pair(chest,plain);
        Expect(!build.IsTracked("body armours") && swap.TrackEquipped(build) && build.IsTracked("body armours"),"commit marked evasion chest");
        Expect(pair(life,shield).Checklist.Pick.Action=="Use candidate for Hybrid","tracking one slot changes the next recommendation in another");
        Expect(read(new[]{"Monastic Garb","Evasion Rating: 325","+71 to maximum Life"}).Changes.Any(t=>t.Contains("279 → 325")),"next Alt inspection uses the tracked reference");
        var snapshot=build.Snapshot();
        Expect(pair(plain,chest).TrackEquipped(build) && pair(life,shield).Checklist.Pick.Action=="Keep equipped before Hybrid","replacing tracked chest removes old evasion");
        Expect(snapshot.Saved("body armours").Get("Evasion")=="279" && presets[0].Saved("body armours")==null,"isolated in-flight snapshot and independent builds");
        swap.TrackEquipped(build);
        build.ClearTracked();
        Expect(build.Saved("body armours")==null && build.NeedsCheck("body armours"),"a different tracked chest leaves the old manual chest stale");
        Expect(pair(plain,chest).TrackEquipped(build),"reconfirm the original chest");
        build.ClearTracked();
        Expect(build.Saved("body armours")==manual,"disable restores a confirmed unchanged reference");
        swap.TrackEquipped(build);build.Remember(manual);
        Expect(build.Saved("body armours")==manual && !build.IsTracked("body armours"),"explicit save overrides tracked gear");
        swap.TrackEquipped(build);build.Forget("body armours");
        Expect(build.Saved("body armours")==null,"clear removes both layers");
        foreach(var lines in Examples.Items.Take(9)){
            var item=read(lines);
            if(item.Slot=="rings")continue;
            Expect(pair(item,item).TrackEquipped(build) && build.Saved(item.Slot).Same(Reference.Read(item)),"track "+item.Slot);
        }
        var ring=read(Examples.Items[7]);
        var first=Reference.Read(ring);
        var second=Reference.Read(read(new[]{"Iron Ring","+75 to maximum Life"}));
        build.ReplaceGear(new[]{manual},first,second);
        Expect(build.Saved("body armours")==manual && build.Saved("boots")==null,"import replaces all automatic observations");
        build.Ring=2;
        Expect(!pair(ring,ring).TrackEquipped(build) && build.Saved("rings")==second && build.ForRing(1).Saved("rings")==first,"no guessed ring assignment");
        var custom=new Build("Movement"){Custom=true,Want="movement speed"};
        Expect(!swap.TrackEquipped(custom) && custom.Saved("body armours")==null,"custom profiles stay independent");
        var old=read(new[]{"Old Pair","Bound Boots","+17 to maximum Life","25% increased Movement Speed"});
        var other=read(new[]{"New Pair","Bound Boots","+85 to maximum Life"});
        var prior=Reference.Read(old);
        build.Remember(prior);
        foreach(var bad in new[]{
            new[]{"Old Pair","Bound Boots","+17 to maximum Life"},
            new[]{"Bound Boots","+17 to maximum Life","+58 to maximum Life","25% increased Movement Speed"},
            new[]{"Bound Boots","+25% to Cold and Fire Resistances"}}){
            var comparison=pair(read(bad),other);
            Expect(comparison!=null && !comparison.TrackEquipped(build) && build.Saved("boots")==prior,"skip partial, duplicate or numberless readings");
        }
        Expect(pair(other,old).TrackEquipped(build) && build.Saved("boots").Get("Move speed")==null,"a different pair replaces the whole reference");
    }
    static void CheckBanner(Bitmap layer,GearVerdict verdict){
        int colored=0;
        int bottom=(int)(layer.Width*31/500.0);
        for(int y=5;y<bottom;y++)for(int x=layer.Width/4;x<layer.Width*3/4;x++){
            var c=layer.GetPixel(x,y);
            if(verdict==GearVerdict.Replace?c.G>150 && c.G>c.R+30 && c.G>c.B+20:
                verdict==GearVerdict.Keep?c.R>155 && c.R>c.G+50 && c.G<c.B+30:
                c.R>200 && c.G>150 && c.G>c.B+45)colored++;
        }
        Expect(colored>40,"visible verdict accent "+verdict);
        var bg=layer.GetPixel(layer.Width/12,bottom-2);
        Expect(Math.Max(bg.R,Math.Max(bg.G,bg.B))<65 && bg.A>230,"dark tooltip background "+verdict);
    }
    static void FlippedQuivers(Model model){
        var build=Build.Defaults()[0];
        Func<string,string,Item> equipped=(damage,crit)=>model.Read(new[]{"Storm Thread","Volant Quiver",
            "Adds 10 to 16 Cold Damage to Attacks",damage+"% increased Damage with Bow Skills",
            crit+"increased Critical Hit Chance for Attacks"},build);
        var worn=equipped("33","10% ");
        var missed=equipped("33","");
        var other=model.Read(new[]{"Tide String","Broadhead Quiver","Adds 1 to 3 Physical Damage to Attacks",
            "Adds 2 to 3 Physical Damage to Attacks","Adds 8 to 11 Fire Damage to Attacks",
            "10% increased Critical Hit Chance for Attacks"},build);
        Expect(!Lens.CompleteRetry(missed,equipped("34","10% ")) && Lens.CompleteRetry(missed,worn),
            "a complete quiver retry cannot replace an existing roll");
        var footer=new Fragment{Text="CAN ONLY BE EQUIPPED IF YOU ARE WIELDING A",Box=new Rectangle(15,330,240,20)};
        Expect(Comparison.Restriction(footer,worn),"quiver usage text is not an equipped caption");
        footer.Text="EQUIPPED";
        Expect(!Comparison.Restriction(footer,worn),"caption still counts");
        footer.Text="EQUIPPED IF YOU ARE WIELDING A";
        Expect(!Comparison.Restriction(footer,worn),"don't discard a partial marker");
        var frame=new Rectangle(0,0,2560,1369);
        foreach(int x in new[]{243,2317}){
            var mouse=new Point(x,380);
            var far=new Point(x==243?1991:568,380);
            Expect(!Detect.Crop(frame,mouse).Contains(far) && Detect.Crop(frame,mouse,true).Contains(far),
                "comparison includes far tooltip at either edge");
        }
        var before=Comparison.Match(worn,other,false,false,build,frame);
        Expect(before.Verdict.LeftFact=="33% bow damage" && before.Verdict.RightFact=="8–11 fire damage" &&
            before.Verdict.Next.Contains("spare quiver") && before.Checklist.Pick==null,"name both quivers before choosing");
        Expect(build.Inspect("quivers",worn) && worn.ReadyToCompare,"saved quiver has two readable values");
        foreach(bool flip in new[]{true,false})foreach(bool detailed in new[]{true,false}){
            var result=Comparison.Match(flip?other:worn,flip?worn:other,false,false,build,frame,true,detailed);
            Expect(result.Verdict.Kind==GearVerdict.CheckFirst && result.Verdict.Title=="KEEP FOR NOW" &&
                result.Verdict.Detail.Contains("physical damage") && result.Checklist.SwapRequest==null &&
                (flip?result.Verdict.RightFact:result.Verdict.LeftFact)=="33% bow damage" &&
                !result.TrackEquipped(build),"ambiguous spare never wins or overwrites the Alt match");
        }
        var explicitSide=Comparison.Match(other,worn,true,false,build,frame);
        Expect(explicitSide.Verdict.Kind==GearVerdict.CheckFirst && !explicitSide.TrackEquipped(build),
            "duplicated physical bonuses cannot save a captioned quiver");
        Expect(build.Inspect("quivers",worn),"refresh quiver after rejected caption");
        var changed=Comparison.Match(equipped("34","10% "),other,false,false,build,frame);
        Expect(changed.Checklist.Pick==null && changed.Verdict.Title=="WORN ITEM UNKNOWN","different numbers never use the saved side");
        var single=model.Read(new[]{"Swift Branch","Volant Quiver","10% increased attack speed"},build);
        Expect(build.Inspect("quivers",single) && !single.ReadyToCompare,"one number cannot promise an Alt match");
    }
    static void VerdictChecks(Model model,string output=null){
        var build=Build.Defaults()[0];
        Func<int,int,int,int,Item> boots=(speed,life,fire,dex)=>model.Read(new[]{"Bound Boots",
            speed+"% increased Movement Speed","+"+life+" to maximum Life","+"+fire+"% to Fire Resistance",
            "+"+dex+" to Dexterity"},build);
        var worn=boots(20,63,38,24);
        var faster=boots(30,105,38,24);
        var slower=boots(15,45,38,24);
        var risky=boots(30,105,26,21);
        var items=new[]{faster,slower,risky};
        var expected=new[]{GearVerdict.Replace,GearVerdict.Keep,GearVerdict.CheckFirst};
        var names=new[]{"REPLACE","KEEP","CHECK FIRST"};
        var area=new Rectangle(20,130,720,310);
        using(var frame=new Bitmap(1920,1080)){
            for(int i=0;i<items.Length;i++){
                var pair=Comparison.Match(worn,items[i],true,false,build,area);
                var flip=Comparison.Match(items[i],worn,false,true,build,area);
                Expect(pair.Verdict.Kind==expected[i] && pair.Verdict.Title==names[i] &&
                    flip.Verdict.Title==names[i],"verdict follows caption "+names[i]);
                if(i<2)Expect(pair.Verdict.Detail.Contains(i==0?"right":"left") &&
                    flip.Verdict.Detail.Contains(i==0?"left":"right"),"name the correct side "+names[i]);
                else Expect(pair.Verdict.Detail.Contains("−12%") && pair.Verdict.Detail.Contains("−3 Dex"),"both swap costs");
                var box=pair.Place(frame,Point.Empty);
                using(var layer=pair.Render(box.Size)){
                    if(i<2)Expect(pair.Verdict.Height<=56,"compact single-line verdict");
                    else Expect(pair.Verdict.Benefit.Contains("+10%") && pair.Verdict.Benefit.Contains("+42") &&
                        pair.Verdict.Benefit==flip.Verdict.Benefit,"both boot gains accompany the losses in either order");
                    CheckBanner(layer,expected[i]);
                    if(output!=null)layer.Save(output+"-"+names[i].ToLowerInvariant().Replace(' ','-')+".png",ImageFormat.Png);
                }
            }
        }
        var unknown=Comparison.Match(worn,faster,false,false,build,area);
        var penalty=model.Read(new[]{"Bound Boots","30% increased Movement Speed","+105 to maximum Life",
            "+38% to Fire Resistance","+24 to Dexterity","20% reduced Attack Speed"},build);
        Expect(Comparison.Match(worn,penalty,true,false,build,area).Verdict.Title=="CHECK FIRST",
            "a penalty prevents a green banner even with better rolls");
        Expect(Comparison.Match(worn,boots(30,45,38,24),true,false,build,area).Verdict.Title=="CHECK FIRST",
            "a life loss and speed gain need a check");
        Expect(unknown.Verdict.Title=="WORN ITEM UNKNOWN" && unknown.Checklist.Pick==null &&
            unknown.Verdict.Detail.Contains("Hold Alt") && unknown.Verdict.Detail.Contains("release") && unknown.Verdict.Detail.Contains("Saved") &&
            unknown.Verdict.Next.Contains("spare") && unknown.Verdict.Next.Contains("Shift"),"name both items and release between keys");
        Expect(Comparison.Match(worn,worn,true,false,build,area).Verdict.Title=="CHECK FIRST","tie cannot imply a downgrade");
        var custom=new Build("Test"){Custom=true,Want="movement speed"};
        Expect(Comparison.Match(Examples.Regrade(worn,custom),Examples.Regrade(faster,custom),true,false,custom,area).Verdict==null,
            "no automatic verdict from custom keywords");
        using(var frame=new Bitmap(800,600)){
            foreach(int available in new[]{60,130,220}){
                var pair=Comparison.Match(worn,faster,true,false,build,new Rectangle(0,0,800,600-available));
                var box=pair.Place(frame,Point.Empty);
                Expect(box.Width==360 && box.Height<available && !box.IntersectsWith(pair.Cards),"compact verdict fits "+available);
                Expect(available==60?box.Height<60:available==130?box.Height>110:box.Height>160,
                    "retain as much detail as fits "+available);
                using(var layer=pair.Render(box.Size)){
                    CheckBanner(layer,GearVerdict.Replace);
                    if(output!=null)layer.Save(output+"-"+available+".png",ImageFormat.Png);
                }
            }
        }
    }
    static void BowVerdicts(Model model,string output=null){
        var early=Build.Defaults()[0];
        const string range="50% reduced Projectile Range";
        Func<int,int,string[],Item> bow=(dps,accuracy,extras)=>model.Read(new[]{"Greatbow","Bow",
            "Physical Damage: "+(dps-10)+"-"+(dps+10),"Attacks per Second: 1.00","30% increased Physical Damage"}
            .Concat(accuracy>0?new[]{"+"+accuracy+" to Accuracy Rating"}:new string[0]).Concat(extras),early);
        var weak=bow(200,165,new string[0]);
        var strong=bow(335,131,new[]{range});
        var levels=bow(200,131,new[]{"+3 to Level of all Projectile Skills",range});
        var area=new Rectangle(120,100,1440,490);
        Func<Item,Item,Comparison> pair=(x,y)=>Comparison.Match(x,y,true,false,early,area);
        const string level="+3 to Level of all Projectile Skills";
        var dexBow=bow(290,165,new[]{"+24 to Dexterity"});
        var big=bow(335,131,new[]{level,range,"Bow Attacks fire an additional Arrow"});
        var guarded=pair(dexBow,big);
        Expect(guarded.Verdict.Title=="REPLACE" && guarded.Verdict.Detail.Contains("right bow") &&
            pair(big,dexBow).Verdict.Title=="KEEP","bow DPS and levels upgrade with a Dexterity cost");
        Expect(guarded.Verdict.Requirement.Contains("24 less Dex") && guarded.Verdict.Condition.Contains("50%")
            && guarded.Verdict.Condition.Contains("−34 Accuracy"),"state every cost alongside the weapon gain");
        var moreDex=bow(335,165,new[]{level,"+15 to Dexterity"});
        var noRange=pair(dexBow,moreDex);
        Expect(noRange.Verdict.Requirement.Contains("9 less Dex") && noRange.Verdict.Condition==null,
            "warn about the difference rather than the whole Dexterity roll");
        foreach(var other in new[]{bow(318,131,new[]{level,range}),bow(335,100,new[]{level,range}),
            bow(335,131,new[]{level,"60% reduced Projectile Range"}),bow(335,131,new[]{level,"30% reduced Attack Speed"})})
            Expect(pair(dexBow,other).Verdict.Kind!=GearVerdict.Replace,"Dexterity warning cannot override another drawback");
        foreach(var extra in new[]{"+20% to Fire Resistance","+10 to Intelligence","+20 to Strength","+30 to Spirit"})
            Expect(pair(bow(290,165,new[]{"+24 to Dexterity",extra}),big).Verdict.Kind!=GearVerdict.Replace,
                "second resource cost blocks conditional upgrade "+extra);
        foreach(bool details in new[]{false,true}){
            var manual=Comparison.Match(dexBow,big,false,false,early,area,true,details,true);
            Expect(manual.LeftConfirmed && manual.Verdict.Kind==GearVerdict.Replace && !manual.TrackEquipped(early)
                && early.Saved("bows")==null,"session layout never saves a bow");
            var explicitRight=Comparison.Match(dexBow,big,false,true,early,area,true,details,true);
            Expect(!explicitRight.LeftConfirmed && explicitRight.Verdict.Kind==GearVerdict.Keep
                && explicitRight.Verdict.Detail.Contains("right bow"),"caption overrides manual left");
            using(var scene=new Bitmap(1920,1080)){
                var box=manual.Place(scene,Point.Empty);
                Expect(box.Top==596 && box.Right+box.Left==area.Right+area.Left,"lower edge and midpoint");
                using(var layer=manual.Render(box.Size)){
                    var stripe=layer.GetPixel(15,(int)(box.Width*62/500.0));
                    Expect(stripe.R>stripe.G && stripe.G>stripe.B,"visible amber requirement");
                    if(output!=null)layer.Save(output+(details?"-detail":"-dex")+".png",ImageFormat.Png);
                }
            }
        }
        var upgrade=pair(weak,strong);
        var keep=pair(strong,weak);
        var skill=pair(weak,levels);
        Expect(upgrade.Verdict.Title=="REPLACE" && upgrade.Verdict.Detail.Contains("right bow"),
            "equip the higher damage bow even with a known range cost");
        Expect(keep.Verdict.Title=="KEEP" && keep.Verdict.Detail.Contains("left bow"),
            "reversing the same bows recommends the same weapon");
        Expect(skill.Verdict.Kind==GearVerdict.Replace && skill.Verdict.Detail.Contains("+3 projectile") &&
            pair(levels,weak).Verdict.Kind==GearVerdict.Keep,"projectile levels can win at equal damage");
        foreach(var item in new[]{strong,levels}){
            var right=Comparison.Match(item,weak,false,true,early,area);
            var left=Comparison.Match(weak,item,false,true,early,area);
            Expect(right.Verdict.Kind==GearVerdict.Replace && right.Verdict.Detail.Contains("left bow") &&
                left.Verdict.Kind==GearVerdict.Keep && left.Verdict.Detail.Contains("right bow"),"bow choice follows the equipped marker");
            var unknown=Comparison.Match(weak,item,false,false,early,area);
            Expect(unknown.Verdict.Kind==GearVerdict.CheckFirst && unknown.Checklist.Pick==null &&
                unknown.Verdict.Condition==null,"unmarked bows without Alt evidence have no direction");
        }
        var baseBow=bow(1000,165,new string[0]);
        Func<Item,VerdictBanner> verdict=x=>pair(baseBow,x).Verdict;
        var modest=verdict(bow(1100,115,new[]{range}));
        Expect(modest.Kind==GearVerdict.Replace && modest.Condition.Contains("−50 Accuracy"),"10% weapon DPS and 50 Accuracy");
        var close=pair(baseBow,bow(1099,115,new[]{range}));
        Expect(close.Verdict.Kind==GearVerdict.CheckFirst && close.Verdict.Detail.Contains("Keep") &&
            close.Verdict.Condition.Contains("50%"),"9.9% is too close to trade range");
        foreach(var risky in new[]{
            bow(1200,114,new[]{range}),bow(1200,0,new[]{range}),bow(1200,130,new[]{"51% reduced Projectile Range"}),
            bow(1200,130,new[]{"500 reduced Projectile Range"}),bow(1200,130,new[]{range,range}),
            bow(1200,130,new[]{"20% reduced Attack Speed"}),bow(1200,130,new[]{range,"10% reduced Attack Speed"}),
            bow(1200,130,new[]{range,"20% reduced Accuracy Rating"}),bow(1200,130,new[]{range,"+25 to Accuracy Rating"}),
            bow(1200,130,new[]{range,"Elemental Damage: 20-30"}),bow(900,130,new[]{range,"+3 to Level of all Projectile Skills"})
        }){
            var result=verdict(risky);
            Expect(result.Kind==GearVerdict.CheckFirst && result.Detail.Contains("Keep") && result.Condition!=null,
                "an unsafe bow swap offers conservative guidance");
        }
        foreach(string unclear in new[]{"Reduced Projectile Range","to Accuracy Rating","50% Projectile Range"}){
            var result=pair(weak,bow(335,131,new[]{unclear}));
            Expect(result==null || result.Verdict.Kind==GearVerdict.CheckFirst,"do not skip an unclear cost: "+unclear);
        }
        var multi=bow(200,165,new[]{"Bow Attacks fire 2 additional Arrows"});
        var single=bow(335,131,new[]{"Bow Attacks fire an additional Arrow",range});
        Expect(pair(multi,single).Verdict.Kind==GearVerdict.CheckFirst,"a lower arrow count blocks a swap");
        var losingElement=pair(bow(200,165,new[]{"Elemental Damage: 20-40"}),
            bow(335,131,new[]{"Elemental Damage: 15-35",range}));
        Expect(losingElement.Verdict.Kind==GearVerdict.CheckFirst,"physical gains cannot erase elemental losses");
        var livingCost=pair(weak,bow(335,131,new[]{range,"10% reduced Mana Recovery"}));
        Expect(livingCost.Verdict.Kind==GearVerdict.CheckFirst,"an unpriced second penalty blocks a swap");
        Expect(pair(bow(200,165,new[]{range}),strong).Verdict.Condition.Contains("on both"),
            "the same range modifier on both bows is not a new loss");
        Expect(keep.Verdict.Detail.Contains("135 more bow DPS"),"KEEP explains the worn advantage instead of a swap delta");
        var lowerSkill=bow(200,165,new[]{"+2 to Level of all Projectile Skills"});
        Expect(pair(lowerSkill,levels).Verdict.Detail.Contains("+1 projectile skill level"),"one skill level at equal DPS");
        var moreDamage=bow(200,131,new[]{range,"Elemental Damage: 100-140"});
        var smallGain=bow(200,165,new[]{"Elemental Damage: 90-130"});
        Expect(pair(smallGain,moreDamage).Verdict.Kind==GearVerdict.CheckFirst,"use combined weapon DPS for the 10% threshold");
        foreach(var extra in new[]{"Bow Attacks fire an additional Arrow","+2 to Level of all Projectile Skills",
            "+20 to Dexterity","+20% to Fire Resistance"}){
            var risk=pair(bow(200,165,new[]{extra}),strong);
            Expect(risk.Verdict.Kind==GearVerdict.CheckFirst && risk.Verdict.Condition!=null,"range exception respects "+extra);
        }
        using(var frame=new Bitmap(1920,1080)){
            foreach(var sample in new[]{upgrade,keep,skill,close}){
                var v=sample.Verdict;
                Expect(v.Condition!=null && v.Condition.Contains("50%") &&
                    (sample==close || v.Condition.Contains("−34 Accuracy")),"show the range and accuracy cost together");
                var box=sample.Place(frame,Point.Empty);
                Expect(!box.IsEmpty && !box.IntersectsWith(area),"bow advice fits beside the items");
                using(var layer=sample.Render(box.Size)){
                    string name=sample==upgrade?"replace":sample==keep?"keep":sample==skill?"levels":"caution";
                    if(output!=null)layer.Save(output+"-"+name+".png",ImageFormat.Png);
                }
            }
        }
        using(var small=new Bitmap(800,600)){
            var sample=Comparison.Match(weak,strong,true,false,early,new Rectangle(0,0,800,515));
            var box=sample.Place(small,Point.Empty);
            Expect(box.Width==360 && box.Height>=52 && box.Height<=56,"compact bow verdict retains both lines");
            using(var layer=sample.Render(box.Size)){
                if(output!=null)layer.Save(output+"-compact.png",ImageFormat.Png);
            }
        }
    }
    static void PickChecks(Model model,string output=null){
        var presets=Build.Defaults();
        var early=presets[0];var hybrid=presets[2];var crit=presets[3];
        var area=new Rectangle(20,130,720,310);
        Func<Build,string[],string[],GearPick> pick=(build,x,y)=>
            Comparison.Match(model.Read(x,build),model.Read(y,build),true,false,build,area).Checklist.Pick;
        var slow=new[]{"Bound Boots","+70 to maximum Life","15% increased Movement Speed"};
        var fast=new[]{"Bound Boots","+70 to maximum Life","30% increased Movement Speed"};
        var full=fast.Concat(new[]{"+28% to Fire Resistance"}).ToArray();
        var upgrade=pick(early,slow,fast);
        Expect(upgrade.Upgrade && upgrade.Action=="Use candidate for now" && upgrade.Reason.Contains("movement speed"),"temporary upgrade on equal target counts");
        Expect(pick(early,slow,full).Action=="Use candidate","candidate fills all priorities");
        Expect(pick(early,fast,slow).Action=="Keep equipped","do not downgrade a shared roll");
        Expect(pick(early,fast,fast).Action=="No clear pick","ties have no winner");
        var a=model.Read(slow,early);var b=model.Read(fast,early);
        Expect(Comparison.Match(b,a,false,true,early,area).Checklist.Pick.Action==upgrade.Action,"equipped on right");
        Expect(Comparison.Match(b,a,false,false,early,area).Checklist.Pick==null,"no recommendation without equipped marker");
        Expect(pick(early,slow,new[]{"Bound Boots","+10 to maximum Life","30% increased Movement Speed"}).Action=="Trade-off","life versus speed");
        Expect(pick(early,full,new[]{"Bound Boots","+80 to maximum Life","+35% to Cold Resistance","30% increased Movement Speed"}).Action=="No clear pick","different elements");
        Expect(pick(early,slow,new[]{"Bound Boots","30% increased Movement Speed","+20 to maximum Life","+60 to maximum Life"}).Action=="Check both items","mixed duplicate and readable");
        Expect(pick(early,slow,new[]{"Bound Boots","+70 to maximum Life","+18% to Cold and Fire Resistances"}).Action=="Check both items","combined resistances");
        Expect(pick(early,slow,fast.Concat(new[]{"20% reduced Attack Speed"}).ToArray()).Action=="Check before swapping","unpriced penalty");
        Expect(!pick(early,new[]{"Iron Ring","Adds 2 to 14 Cold Damage to Attacks"},new[]{"Iron Ring","Adds 5 to 10 Cold Damage to Attacks"}).Upgrade,"crossing damage ranges");
        Expect(pick(early,new[]{"Iron Ring","Adds 2 to 9 Cold Damage to Attacks"},new[]{"Iron Ring","Adds 5 to 10 Cold Damage to Attacks"}).Upgrade,"both endpoints improve");
        Expect(pick(early,new[]{"Amber Amulet","+29 to Spirit"},new[]{"Amber Amulet","+30 to Spirit"}).Upgrade,"cross the Spirit target");
        var life=new[]{"Stone Guard","Ancestral Tiara","Evasion Rating: 121","+90 to maximum Life","+22 to Intelligence"};
        var shield=new[]{"Frost Ward","Ancestral Tiara","Energy Shield: 212","+22 to Intelligence"};
        Expect(pick(early,shield,life).Upgrade,"life and evasion for Early");
        var later=pick(hybrid,life,shield);
        Expect(later.Action=="Keep equipped before Hybrid" && later.Reason.Contains("Save candidate"),"save for transition with unknown chest");
        var withDex=life.Concat(new[]{"+27 to Dexterity"}).ToArray();
        var lessDex=shield.Concat(new[]{"+19 to Dexterity"}).ToArray();
        Expect(pick(hybrid,withDex,lessDex).Action==later.Action,"losing Dex cannot turn a future pick into an immediate swap");
        Expect(pick(hybrid,shield,life).Action=="Use candidate before Hybrid","temporary life piece");
        hybrid.Remember(Reference.Read(model.Read(new[]{"Monastic Garb","Armour: 220","+54 to maximum Life"},hybrid)));
        Expect(pick(hybrid,life,shield).Action==later.Action,"saved chest without evasion cannot confirm pairing");
        hybrid.Remember(Reference.Read(model.Read(Examples.Items[4],hybrid)));
        var frozen=hybrid.Snapshot();
        hybrid.Forget("body armours");
        Expect(pick(frozen,life,shield).Action==later.Action && pick(frozen,life,shield).Reason.Contains("Ghost Dance"),
            "an evasion chest cannot confirm Ghost Dance");
        frozen.StageConfirmed=true;
        var risk=pick(frozen,withDex,lessDex);
        Expect(!risk.Upgrade && risk.Reason=="−8 Dex" && risk.Before.Contains("Life"),"a saved chest cannot clear a Dexterity requirement");
        var now=pick(frozen,life,shield);
        Expect(now.Action=="Use candidate for Hybrid" && now.Reason.Contains("279") && now.Reason.Contains("Ghost Dance"),"check saved pairing and passive");
        Expect(pick(hybrid,life,shield).Action==later.Action && pick(frozen,shield,life).Action=="Keep equipped for Hybrid","snapshot and reverse direction");
        foreach(var build in new[]{hybrid,frozen}){
            var pair=Comparison.Match(model.Read(life,build),model.Read(shield,build),true,false,build,area);
            Expect(pair.Verdict.Title=="CHECK FIRST" && pair.Verdict.Condition==pair.Checklist.Pick.Action,"stage advice stays conditional");
            Expect(pair.Checklist.Rows.First().Value=="Equipped  ·  Life  90","show the interim advantage even when not a Hybrid target");
            using(var frame=new Bitmap(1920,1080)){
                var box=pair.Place(frame,Point.Empty);
                using(var layer=pair.Render(box.Size)){
                    if(output!=null)layer.Save(output+(build==hybrid?"-before.png":"-ready.png"),ImageFormat.Png);
                }
            }
        }
        var speed=new[]{"Broadhead Quiver","18% increased Projectile Speed"};
        var chance=new[]{"Broadhead Quiver","21% increased Critical Hit Chance for Attacks"};
        Expect(pick(presets[1],chance,speed).Upgrade,"Midgame projectile speed");
        crit.Remember(Reference.Read(model.Read(chance,crit)));
        Expect(pick(crit,speed,chance).Action=="Keep equipped before Critical","saved same slot cannot bootstrap crit");
        crit.Remember(Reference.Read(model.Read(Examples.Items[3],crit)));
        Expect(pick(crit,speed,chance).Action=="Keep equipped before Critical","saved amulet alone cannot confirm the crit swap");
        crit.StageConfirmed=true;
        Expect(pick(crit,speed,chance).Reason.Contains("saved amulet"),"saved crit complement");
        var custom=new Build("Speed"){Custom=true,Want="movement speed",Gear="boots"};
        Expect(pick(custom.ForRing(2),slow,fast)==null && custom.ForRing(2).Want==custom.Want,"custom rules snapshot and no guessed weights");
        var bow=new[]{"Greatbow","Physical Damage: 170-250","Attacks Per Second: 1.40","50% increased Physical Damage"};
        var weak=new[]{"Greatbow","Physical Damage: 70-110","Attacks Per Second: 1.55","40% increased Physical Damage","15% increased Attack Speed"};
        Expect(pick(early,weak,bow.Concat(new[]{"50% reduced Projectile Range"}).ToArray()).Drawback.Contains("50%"),"spell out the projectile penalty");
        Expect(pick(crit,new[]{"Broadhead Quiver","+15% to Critical Damage Bonus"},new[]{"Broadhead Quiver","+21% to Critical Damage Bonus"}).Upgrade,"compare crit damage");
        Expect(pick(early,new[]{"Broadhead Quiver","15% increased Bow Damage"},new[]{"Broadhead Quiver","25% increased Projectile Damage"}).Action=="No clear pick","distinct damage stats");
        Expect(pick(hybrid,new[]{"Bound Boots","+20 to maximum Energy Shield"},new[]{"Bound Boots","Energy Shield: 75","+20 to maximum Energy Shield"}).Action=="No clear pick","missing defense total");
        var ranged=pick(crit,weak.Concat(new[]{"+165 to Accuracy Rating"}).ToArray(),
            bow.Concat(new[]{"+131 to Accuracy Rating","50% reduced Projectile Range"}).ToArray());
        Expect(ranged.Upgrade && ranged.Drawback.Contains("−34 Accuracy") && ranged.Drawback.Contains("50%"),"surface both costs of higher bow damage");
        Expect(!pick(early,weak.Concat(new[]{"Bow Attacks fire an additional Arrow"}).ToArray(),bow).Upgrade,"no automatic recommendation when losing an arrow");
        Expect(!pick(early,weak.Concat(new[]{"Elemental Damage: 2-"}).ToArray(),bow).Upgrade,"malformed secondary damage cannot support a pick");
        Expect(pick(early,bow,weak).Action=="Keep equipped","more affixes cannot outvote physical damage per second");
        Expect(pick(early,bow,weak.Concat(new[]{"Elemental Damage: 45-60"}).ToArray()).Action=="No clear pick","one-sided damage channel");
    }
    static void AdvancedChecks(Model model){
        var build=Build.Defaults()[0];
        using(var frame=Sample(true)){
            var gameHeight=frame.Height;
            var card=Detect.Find(frame,new Point(1210,864),gameHeight);
            var seen=Lens.Read(frame,card,model,build).Result;
            var life=seen.Stats.Single(s=>s.Text.ToLowerInvariant().Contains("maximum life"));
            var read=Reference.Read(seen);
            Expect(read!=null && read.Get("Life")=="16","Windows OCR keeps the actual life roll in "+life.Text);
            using(var original=frame.Clone(card,PixelFormat.Format32bppArgb))
            using(var layer=Marks.Render(seen,original,gameHeight,build,false)){
                var band=Marks.Band(life,seen,card.Size,gameHeight);
                Expect(!band.IsEmpty && band.IntersectsWith(life.Box) &&
                    Enumerable.Range(band.Left,band.Width).Any(x=>layer.GetPixel(x,band.Top+band.Height/2).A>0),
                    "advanced modifier text receives a visible tint on its own line");
            }
        }
        using(var crowded=Sample(true)){
            // A bright panel above the rare banner must not push the item
            // beyond the parser's eight-line title window.
            using(var g=Graphics.FromImage(crowded))
            using(var font=new Font("Georgia",19,GraphicsUnit.Pixel)){
                g.FillRectangle(Brushes.Black,847,134,686,218);
                g.DrawLine(Pens.Gold,848,168,1532,168);
                g.DrawString("+99 TO MAXIMUM LIFE",font,Brushes.White,1080,768);
                for(int i=0;i<8;i++)g.DrawString("INVENTORY",font,Brushes.Wheat,1125,147+i*25);
            }
            var pointer=new Point(1210,864);
            var wide=Detect.Find(crowded,pointer,crowded.Height);
            var one=Detect.Single(crowded,pointer,crowded.Height);
            Expect(wide.Top<147 && one.Top>=340 && one.Top<=352 && one.Bottom>=750 && one.Bottom<768,
                "Alt isolates the nearest title without changing the comparison crop");
            var gear=Lens.Read(crowded,one,model,build).Result;
            Expect(gear!=null && gear.Name=="Skull Wrap" && gear.Stats.Count==6 &&
                Reference.Read(gear).Get("Life")=="16","read one crowded Alt tooltip through the last modifier");
        }
        using(var scene=Boots(true,20,true,advanced:true)){
            var pointer=new Point(1550,636);
            var regular=Comparison.Read(scene,pointer,model,build).Result;
            var detail=Comparison.Read(scene,pointer,model,build,true,true).Result;
            Expect(regular.Checklist.Reasons.Count==0 && detail.Checklist.Reasons.Count==3 &&
                detail.Verdict.Title==regular.Verdict.Title && detail.Keys.SequenceEqual(regular.Keys),"same Shift decision and rolls");
            Expect(detail.Checklist.Rows.Any(r=>r.Key=="Gain" && r.Value.Contains("Move speed") && r.Value.Contains("30%")) &&
                detail.Checklist.Rows.Any(r=>r.Key=="Lose" && r.Value.Contains("Elemental resist") && r.Value.Contains("38%")),"explain each gain and loss");
            Expect(detail.Delta("Life")=="+42","compare actual life on both advanced cards");
            var panel=detail.Place(scene,pointer);
            Expect(!panel.IsEmpty && !panel.IntersectsWith(detail.Cards) && !panel.Contains(pointer),"detail clears both cards and cursor");
            using(var layer=detail.Render(panel.Size))Expect(layer.GetPixel(10,10).A>0,"detail panel paints");
        }
        var box=new Rectangle(126,170,300,20);
        var advanced=model.Read(new[]{
            new Fragment{Text="Frost March"},new Fragment{Text="Bound Boots"},
            new Fragment{Text="T2  30(26-30)% increased Movement Speed",Box=box},
            new Fragment{Text="+105 (100–109) to maximum Life T3",Box=new Rectangle(150,202,256,20)},
            new Fragment{Text="+26% (25-29)% to Fire Resistance",Box=new Rectangle(134,234,286,20)},
            new Fragment{Text="T10",Box=new Rectangle(10,266,34,19)}},build);
        var values=Reference.Read(advanced);
        Expect(values!=null && values.Get("Move speed")=="30%" && values.Get("Life")=="105" &&
            values.Get("Fire resist")=="26%","advanced rows use actual values, never tier or range endpoints");
        Expect(advanced.Stats.Count==3 && advanced.Stats[0].Box==box && advanced.TextBoxes.Length==4,
            "keep original OCR geometry and reserve tier label space");
        var both=model.Read(new[]{"Iron Ring","Adds 5(4-6) to 9(8-10) Cold Damage to Attacks"},build);
        Expect(Reference.Read(both).Get("Cold to attacks")=="5–9","advanced damage keeps both actual values");
        foreach(string invalid in new[]{"35(20-30)% increased Movement Speed","25(30-20)% increased Movement Speed",
            "(20-30)% increased Movement Speed","25(20-30)% increased Movement Speed while moving"}){
            var suspect=model.Read(new[]{"Bound Boots",invalid},build);
            Expect(Reference.Read(suspect)==null,"no guessing about "+invalid);
        }
    }
    // Drive the actual timer path on synthetic frames without touching the system cursor.
    static void MotionChecks(){
        using(var frame=Sample())
        using(var lens=new Lens(false,true)){
            Game.Fixture=frame;
            Game.Pointer=new Point(1210,864);
            Game.Shots=0;
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading&&wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                Expect(!lens.Reading,"OCR finished");
            };
            lens.TestTick();Thread.Sleep(135);lens.TestTick();finish();
            Expect(Game.Shots==0,"no screen read without a manual keypress");
            Action<bool> alt=held=>{Game.AltDown=held;lens.TestTick();};
            Action settle=()=>{Thread.Sleep(155);lens.TestTick();};
            alt(true);alt(false);settle();
            Expect(Game.Shots==0,"a short Alt tap never captures");
            alt(true);
            Expect(Game.Shots==0,"wait for the advanced tooltip to draw");
            settle();finish();
            Expect(lens.Showing && Game.Shots==1,"Alt hold checks one item");
            for(int i=0;i<20;i++)alt(true);
            Expect(lens.Showing && Game.Shots==1,"no periodic reread while Alt is held");
            var first=lens.TestItem;
            alt(false);
            Expect(!lens.Showing && first!=null && first==lens.TestItem,"release clears marks but keeps last checked item");
            alt(true);settle();alt(false);finish();
            Expect(!lens.Showing && Game.Shots==2 && lens.TestItem==first,"release during recognition discards late result");
            alt(true);settle();finish();lens.TestExpire();settle();
            Expect(!lens.Showing && Game.Shots==3,"Alt timeout never rearms");
            alt(false);alt(true);settle();Game.Fixture=null;lens.TestTick();finish();
            Game.Fixture=frame;alt(true);settle();
            Expect(!lens.Showing && Game.Shots==4,"Alt held across focus loss");
            alt(false);alt(true);settle();Game.Pointer=new Point(1240,910);lens.TestTick();finish();settle();
            Expect(!lens.Showing && Game.Shots==5,"discard delayed result after motion");
            alt(false);alt(true);Game.Pointer=new Point(1210,864);settle();settle();
            Expect(!lens.Showing && Game.Shots==5,"motion cancels pending Alt check");
            alt(false);alt(true);Game.ShiftDown=true;lens.TestTick();Game.ShiftDown=false;settle();
            Expect(Game.Shots==5,"Alt and Shift cannot turn into a separate check");
            alt(false);Game.OtherKey=true;alt(true);Game.OtherKey=false;settle();
            Expect(Game.Shots==5,"ignore shortcut chords until release");
            alt(false);alt(true);lens.TestPause(true);settle();lens.TestPause(false);settle();settle();
            Expect(Game.Shots==5,"unpausing while held cannot capture");
            lens.TestAltEnabled(false);alt(false);alt(true);settle();
            Expect(Game.Shots==5,"Alt disabled");
            lens.TestAltEnabled(true);alt(false);
            using(var blank=new Bitmap(frame.Width,frame.Height)){
                Game.Fixture=blank;alt(true);settle();finish();
                Thread.Sleep(450);lens.TestTick();finish();
                Expect(!lens.Showing && Game.Shots==6,"blank screen never retries");
            }
            Game.Fixture=frame;alt(false);
            Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(180);lens.TestTick();finish();
            Expect(Game.Shots==7 && !lens.Showing,"one Shift press reads once, single tooltip is insufficient");
            Game.ShiftDown=false;lens.TestTick();
            var lastAlt=lens.TestItem;
            using(var pair=Pair()){
                Game.Fixture=pair;Game.Pointer=new Point(1550,636);
                Action<bool> shift=held=>{Game.ShiftDown=held;lens.TestTick();};
                shift(true);settle();
                Expect(Game.Shots==7,"ignore Shift already held when activated");
                shift(false);shift(true);shift(false);settle();
                Expect(Game.Shots==7,"short tap cancelled before capture");
                shift(true);Game.Pointer=new Point(1590,636);settle();settle();
                Expect(Game.Shots==7,"motion cancels pending capture without rearming");
                var totals=Requirements.Parse(new[]{"Level 80, 100 Dex, 90 Int, 70 Str"});
                lens.TestBuild.ConfirmedStats=totals;
                shift(false);shift(true);settle();finish();
                Expect(lens.TestBuild.ConfirmedStats==null,"Shift consumes entered totals");
                for(int i=0;i<15;i++)shift(true);
                Expect(lens.Showing && Game.Shots==8,"one hold reads both cards once");
                var boots=lens.TestBuild.Saved("boots");
                Expect(boots!=null && boots.Get("Life")=="63" && boots.Get("Move speed")=="20%","Shift remembers only the marked equipped boots");
                shift(false);
                Expect(!lens.Showing,"release hides comparison");
                lens.TestBuild.Forget("boots");
                shift(true);settle();shift(false);finish();
                Expect(!lens.Showing && Game.Shots==9,"release during OCR discards result");
                shift(true);settle();Game.Fixture=null;lens.TestTick();finish();
                Game.Fixture=pair;settle();settle();
                Expect(!lens.Showing && Game.Shots==10,"focus loss cancels without rearming");
                Expect(lens.TestBuild.Saved("boots")==null,"release and focus loss discard pending gear updates");
                shift(false);shift(true);settle();finish();lens.TestExpire();settle();
                Expect(!lens.Showing && Game.Shots==11,"timeout cannot repeat while held");
                lens.TestShiftEnabled(false);shift(false);shift(true);settle();
                Expect(!lens.Showing && Game.Shots==11,"Shift disabled");
                lens.TestShiftEnabled(true);
                using(var swapped=Boots(true,20,false,true)){
                    Game.Fixture=swapped;
                    shift(false);shift(true);settle();finish();
                    var current=lens.TestBuild.Saved("boots");
                    Expect(lens.Showing && Game.Shots==12 && current!=null && current.Get("Life")=="105" &&
                        current.Get("Move speed")=="30%" && lens.TestItem==lastAlt,"next Shift refreshes a right-side swap without replacing the last Alt card");
                    Game.Fixture=pair;
                    shift(false);shift(true);settle();lens.TestTracking(false);finish();
                    Expect(Game.Shots==13 && lens.TestBuild.Saved("boots")==null,"turning off tracking drops pending and previous observations");
                    shift(false);shift(true);settle();finish();
                    Expect(Game.Shots==14 && lens.Showing && lens.TestBuild.Saved("boots")==null,"comparison remains available without tracking");
                }
                shift(false);
                Action detail=()=>{Thread.Sleep(215);lens.TestTick();finish();};
                lens.TestBuild.ConfirmedStats=totals;
                shift(true);alt(true);detail();detail();
                Expect(lens.TestBuild.ConfirmedStats==null,"Shift + Alt consumes entered totals with tracking off");
                Expect(lens.Showing && Game.Shots==15,"Shift then Alt reads one detailed comparison");
                alt(false);detail();
                Expect(!lens.Showing && Game.Shots==15,"releasing Alt never starts Shift");
                shift(false);alt(true);shift(true);detail();
                Expect(lens.Showing && Game.Shots==16,"Alt then Shift reads the pair");
                shift(false);detail();alt(false);
                Expect(!lens.Showing && Game.Shots==16,"releasing Shift never starts Alt");
                Action<bool> click=down=>{Game.ClickDown=down;lens.TestTick();};
                Action release=()=>{Game.AltDown=false;shift(false);};
                Game.AltDown=true;shift(true);click(true);click(false);detail();
                Expect(!lens.Showing && Game.Shots==16,"native click cancels pending pair");
                release();Game.AltDown=true;Game.ShiftDown=true;Game.ClickDown=true;lens.TestPulse();
                Game.ClickDown=false;lens.TestPulse();detail();
                Expect(!lens.Showing && Game.Shots==16,"a sampled price click blocks capture even with tracking off");
                release();Game.AltDown=true;shift(true);detail();
                Expect(lens.Showing && Game.Shots==17,"simultaneous modifiers");
                click(true);click(false);detail();
                Expect(!lens.Showing && Game.Shots==17,"price check clears detail until both keys released");
                release();Game.AltDown=true;shift(true);Thread.Sleep(215);lens.TestTick();
                click(true);finish();click(false);detail();
                Expect(!lens.Showing && Game.Shots==18,"click invalidates OCR result");
                lens.TestShiftEnabled(false);release();alt(true);shift(true);detail();
                lens.TestShiftEnabled(true);lens.TestAltEnabled(false);release();shift(true);alt(true);detail();
                Expect(!lens.Showing && Game.Shots==18,"detail respects both opt outs");
                lens.TestAltEnabled(true);release();shift(true);settle();finish();alt(true);
                Expect(!lens.Showing && Game.Shots==19,"second press clears existing Shift immediately");
                detail();
                Expect(lens.Showing && Game.Shots==20,"one fresh comparison after the second press");
                release();
            }
            Game.Mock=false;Game.Fixture=null;
        }
    }
    static void NativeMotion(){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        using(var scene=Sample())
        using(var f=new Form{Text="FrostLens • Motion check",ClientSize=new Size(716,560),StartPosition=FormStartPosition.CenterScreen})
        using(var marks=new Marks())
        using(var lens=new Lens(false,true))
        using(var timer=new System.Windows.Forms.Timer{Interval=65}){
            Game.Fixture=scene;Game.Pointer=new Point(1210,864);
            var origin=new Point(833,263);
            var rc=Detect.Find(scene,Game.Pointer,scene.Height);
            var starter=Build.Defaults()[0];
            var item=Lens.Read(scene,rc,new Model(),starter).Result;
            int shown=0;
            bool prior=false;
            f.Paint+=(s,e)=>e.Graphics.DrawImageUnscaled(scene,-origin.X,-origin.Y);
            f.MouseMove+=(s,e)=>Game.Pointer=new Point(origin.X+e.X,origin.Y+e.Y);
            f.MouseClick+=(s,e)=>{
                Game.Pointer=new Point(origin.X+e.X,origin.Y+e.Y);
                f.Text="FrostLens • Motion check   /   "+e.X+", "+e.Y+"   /   display "+shown;
            };
            timer.Tick+=(s,e)=>{
                Game.AltDown=(Control.ModifierKeys & Keys.Alt)!=0;
                lens.TestTick();
                var stamp=lens.Showing;
                if(stamp==prior)return;
                prior=stamp;
                if(!stamp){marks.Hide();return;}
                shown++;
                var bounds=rc;
                bounds.Offset(f.PointToScreen(Point.Empty));bounds.Offset(-origin.X,-origin.Y);
                using(var card=scene.Clone(rc,PixelFormat.Format32bppArgb))
                    marks.Present(item,card,bounds,new Rectangle(bounds.Left,bounds.Top-180,1800,1369),Point.Empty,starter);
            };
            timer.Start();f.ShowDialog();timer.Stop();Game.Mock=false;
        }
    }
    static void CornerChecks(Model model,Build build){
        int lastWidth=0;
        foreach(int h in new[]{720,900,1080,1369,1440,2160}){
            int w=(int)(h*.253)*2;
            var area=new Rectangle(-w-50,120,w,h/2);
            var screen=new Rectangle(-2*h,0,2*h,h);
            var first=new Point(-1,-1);
            using(var card=new Bitmap(w,area.Height)){
                using(var g=Graphics.FromImage(card))g.DrawLine(Pens.Gold,0,h/10,w-1,h/10);
                var item=model.Read(Examples.Items[1],build);
                item.TitleTop=h/20;
                item.TitleBox=new Rectangle(w/3,item.TitleTop,w/3,h/60);
                item.BaseBox=new Rectangle(w/3,h/12,w/3,h/60);
                foreach(var stat in item.Stats)stat.Box=new Rectangle(5,h/4,w-10,h/60);
                var left=Corners.Find(card,item,h,first,false);
                var right=Corners.Find(card,item,h,first,true);
                if(h<952){
                    Expect(left.IsEmpty && right.IsEmpty,"compact screen avoids tiny corners "+h);
                    bool tip;
                    var key=Legend.Place(item,area,screen,Point.Empty,out tip);
                    Expect(!key.IsEmpty && screen.Contains(key) && key.Bottom<=area.Top+item.TitleTop,"compact legend "+h);
                    if(h==720)Expect(key.Height>=52,"small width wraps legend");
                    continue;
                }
                Expect(left.Width>lastWidth && left.Width==right.Width && !left.IntersectsWith(right),"independent scaling "+h);
                lastWidth=left.Width;
                Expect(left.Top>item.BaseBox.Bottom && left.Bottom<h/4,"between name and mods "+h);
                item.TextBoxes=new[]{new Rectangle(left.Right-4,left.Top,8,20)};
                if(h==1080){
                    item.TextBoxes=new[]{new Rectangle(left.Right-8,left.Top,8,20)};
                    Expect(Corners.Find(card,item,h,first,false).IsEmpty,"1080 fallback preserves padding at the minimum size");
                    item.TextBoxes=new[]{new Rectangle(left.Right-4,left.Top,8,20)};
                }
                var reduced=Corners.Find(card,item,h,first,false);
                Expect(!reduced.IsEmpty && reduced.Width<left.Width && reduced.Right<=left.Right-4,"shrink around a long property "+h);
                Expect(Corners.Find(card,item,h,first,true)==right,"right retains full width "+h);
                item.TextBoxes=new Rectangle[0];
                Expect(Corners.Find(card,item,h,left.Location,false).IsEmpty,"cursor at left "+h);
                Expect(Corners.Find(card,item,h,left.Location,true)==right,"right unaffected "+h);
                using(var g=Graphics.FromImage(card)){
                    g.FillRectangle(Brushes.White,10,h/8,6,7);
                    g.FillRectangle(Brushes.White,10+h/100,h/8,6,7);
                }
                Expect(Corners.Find(card,item,h,first,false).IsEmpty,"unrecognized icon "+h);
                Expect(Corners.Find(card,item,h,first,true)==right,"icon on opposite side "+h);
                item.TextBoxes=new[]{new Rectangle(0,h/8,w,8)};
                Expect(Corners.Find(card,item,h,first,true).IsEmpty,"long OCR row "+h);
                item.TextBoxes=new Rectangle[0];
                using(var g=Graphics.FromImage(card))g.FillRectangle(Brushes.Black,w-55,0,55,h/8);
                Expect(Corners.Find(card,item,h,first,true).IsEmpty,"missing banner edge "+h);
            }
        }
        using(var capture=new Bitmap(1000,860)){
            var game=new Rectangle(-1100,45,1000,860);
            var free=Legend.FreeSpace(capture,game);
            var card=new Rectangle(-950,145,690,540);
            var item=model.Read(Examples.Items[2],build);
            item.TitleTop=45;
            bool tip;
            var above=Legend.Place(item,card,game,Point.Empty,out tip,free);
            Expect(above.Bottom<card.Top+item.TitleTop && !above.IsEmpty && tip,"clear fallback on second monitor");
            using(var g=Graphics.FromImage(capture))g.FillRectangle(Brushes.White,400,above.Top-game.Top+10,120,10);
            var below=Legend.Place(item,card,game,Point.Empty,out tip,free);
            Expect(below.Top>=card.Bottom && !tip,"avoid upper text");
            using(var g=Graphics.FromImage(capture))g.FillRectangle(Brushes.Gold,390,card.Bottom-game.Top+10,200,10);
            Expect(Legend.Place(item,card,game,Point.Empty,out tip,free).IsEmpty && !tip,"no fallback over an extra modifier");
            Expect(!free(new Rectangle(game.Left-10,game.Top,100,100)),"uncaptured area is unavailable");
        }
        foreach(var lines in Examples.Items){
            var item=model.Read(lines,build);
            item.TitleTop=45;
            item.TitleBox=new Rectangle(250,45,190,24);
            item.BaseBox=new Rectangle(250,78,190,24);
            foreach(var stat in item.Stats)stat.Box=new Rectangle(85,190,500,20);
            using(var source=new Bitmap(692,500)){
                using(var g=Graphics.FromImage(source))g.DrawLine(Pens.Gold,0,113,691,113);
                Expect(Corners.Find(source,item,1369,Point.Empty,false).IsEmpty,"short header "+item.Slot);
                foreach(var stat in item.Stats)stat.Box=new Rectangle(85,320,500,20);
                var row=new Rectangle(0,153,692,22);
                item.TextBoxes=new[]{row};
                var area=new Rectangle(-800,240,692,500);
                Point at;
                using(var layer=Legend.Compose(item,source,area,new Rectangle(-1920,0,1920,1369),Point.Empty,build,true,out at)){
                    Expect(at.Y<area.Y,"outside on long line "+item.Slot);
                    Expect(Enumerable.Range(0,row.Width).All(x=>layer.GetPixel(x,row.Y+area.Y-at.Y).A==0),"clear across row "+item.Slot);
                }
            }
        }
    }
    static void GuideChecks(Model m){
        var builds=Build.Defaults();
        var early=builds[0];
        foreach(var row in Examples.Items.Take(9)){
            var piece=m.Read(row,early);
            Expect(Reference.Read(piece)!=null,"read an equipped "+piece.Slot);
        }
        var bow=m.Read(new[]{"Dire Bane","Greatbow","Bow","Physical Damage: 177-350","Elemental Damage: 5-10","Critical Hit Chance: 6.50%","Attacks per Second: 1.27","18% increased Physical Damage"},early);
        var read=Reference.Read(bow);
        Expect(read!=null && read.Get("Physical damage/sec")=="335","attack speed beyond three summary fields");
        var malformed=Examples.Regrade(bow,early);
        malformed.Properties[3]="Attacks per Second: 1.2.7";
        Expect(Reference.Read(malformed)==null,"ambiguous attack speed");
        malformed.Properties[3]="Attacks per Second: 1,27";
        Expect(Reference.Read(malformed).Get("Physical damage/sec")=="335","decimal comma");
        malformed.Properties.Add("Attacks Per Second: 1.15");
        Expect(Reference.Read(malformed)==null,"two attack speeds");
        var boots=m.Read(Examples.Items[2],early);
        early.Remember(Reference.Read(boots));
        early.Remember(read);
        Expect(early.Saved("boots").Get("Move speed")=="30%" && early.Saved("bows").Get("Physical damage/sec")=="335","two separate references");
        var slower=m.Read(new[]{"Bound Boots","20% increased Movement Speed","+50 to maximum Life"},early);
        Expect(slower.Focus.Contains("30% → 20%"),"boots from saved to hovered");
        var second=m.Read(Examples.Items[5],early);
        Expect(second.Focus.Contains("335 → 131") && second.Why.Contains("Dire Bane"),"bow reference and direction");
        Expect(!Examples.Regrade(second,builds[1]).Focus.Contains("→"),"separate profiles");
        early.Forget("bows");
        Expect(early.Saved("bows")==null && early.Saved("boots")!=null,"forget one comparison");
        foreach(string mod in new[]{"20% increased Movement Speed while moving","-20% increased Movement Speed","20% reduced Movement Speed","to maximum Life"}){
            var item=m.Read(new[]{"Bound Boots",mod,"+50 to maximum Life"},early);
            Expect(Reference.Read(item)==null && !item.Focus.Contains("→"),"unsafe comparison "+mod);
        }
        var blurry=m.Read(new[]{"Bound Boots","20% increased Movement Speed","to maximum Life"},early);
        Expect(blurry.State=="Check reading" && Reference.Read(blurry)==null && blurry.Focus.Contains("unclear"),"incomplete OCR");
        var path=System.IO.Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        var temp=new Profiles(path);
        temp.Selected.Remember(read);
        Expect(temp.Selected.Track(Reference.Read(m.Read(Examples.Items[2],early))),"track session boots before saving settings");
        temp.Save();
        Expect(new Profiles(path).Selected.Saved("boots")!=null,"automatic observations survive a restart");
        Expect(new Profiles(path).Selected.Saved("bows").Same(read),"manual bow survives a restart");
        System.IO.File.Delete(System.IO.Path.ChangeExtension(path,"gear"));
        System.IO.File.Delete(System.IO.Path.ChangeExtension(path,"gear.lock"));
        System.IO.File.Delete(path);
        foreach(var b in builds)foreach(var data in Examples.Items){
            var item=m.Read(data,b);
            var same=Examples.Regrade(item,b);
            Expect(!string.IsNullOrEmpty(item.Focus) && !string.IsNullOrEmpty(item.Why) &&
                same.Focus==item.Focus && same.Why==item.Why && !item.State.Contains("fit") &&
                !item.Focus.Contains("upgrade"),"guidance across profiles "+b.Name+" "+item.Name);
        }
        Expect(m.Read(Examples.Items[3],early).Focus.Contains("reservations"),"Spirit depends on setup");
        Expect(m.Read(Examples.Items[1],builds[2]).Focus.Contains("energy shield"),"hybrid helmet");
        Expect(m.Read(Examples.Items[0],builds[1]).Focus.Contains("projectile speed"),"midgame quiver");
        Expect(m.Read(Examples.Items[0],builds[3]).Focus.Contains("critical"),"critical quiver");
    }
    static void GuidePickerChecks(Model model){
        var profiles=new Profiles(System.IO.Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv"));
        var build=profiles.Selected;
        var boots=model.Read(Examples.Items[2],build);
        var old=Reference.Read(model.Read(new[]{"Bound Boots","20% increased Movement Speed"},build));
        build.Remember(old);
        Func<Picker,string,Button> button=(form,label)=>form.Controls.OfType<Panel>()
            .SelectMany(p=>p.Controls.OfType<Button>()).SingleOrDefault(b=>b.Visible && b.Text==label);
        using(var form=new Picker(profiles,model,boots)){
            form.Show();Application.DoEvents();
            button(form,"Use as my boots").PerformClick();
            Expect(form.Controls.OfType<CardPreview>().Single().Gear.Focus.Contains("Ready to save"),"pending is not saved yet");
            button(form,"Undo").PerformClick();
            Expect(build.Saved("boots")==old && button(form,"Clear")!=null,"undo retains previous boots");
            button(form,"Use as my boots").PerformClick();
            form.CancelButton.PerformClick();
            Expect(build.Saved("boots")==old,"cancel keeps session reference");
        }
        using(var form=new Picker(profiles,model,boots)){
            form.Show();Application.DoEvents();
            button(form,"Use as my boots").PerformClick();
            form.AcceptButton.PerformClick();
            Expect(build.Saved("boots").Get("Move speed")=="30%","confirmed boots from last hover");
        }
        using(var form=new Picker(profiles,model,null)){
            form.Show();Application.DoEvents();
            var sample=form.Controls.OfType<ComboBox>().Single(c=>c.AccessibleName=="Preview gear");
            sample.SelectedIndex=2;
            Expect(button(form,"Use as my boots")==null,"example cannot become a reference");
            button(form,"Clear").PerformClick();
            button(form,"Undo").PerformClick();
            Expect(build.Saved("boots").Get("Move speed")=="30%","undo pending removal");
            button(form,"Clear").PerformClick();
            form.AcceptButton.PerformClick();
            Expect(build.Saved("boots")==null,"clearing removes saved value");
        }
    }
    static void SlotChecks(Model model){
        var changed=new[]{
            "Adds 7 to 15 Cold Damage to Attacks","Energy Shield: 288","35% increased Movement Speed",
            "+38 to Spirit","Evasion Rating: 406","Physical Damage: 80-150","9% increased Attack Speed",
            "+52 to maximum Life","+30 to Strength"
        };
        var rowIndex=new[]{3,3,3,3,3,3,7,4,3};
        var wanted=new[]{"5–10 → 7–15","212 → 288","30% → 35%","32 → 38","279 → 406","131 → 161",
            "8% → 9%","49 → 52","24 → 30"};
        foreach(var b in Build.Defaults()){
            for(int n=0;n<9;n++){
                var original=model.Read(Examples.Items[n],b);
                var reference=Reference.Read(original);
                b.Remember(reference);
                var next=Examples.Items[n].ToArray();
                next[rowIndex[n]]=changed[n];
                var other=model.Read(next,b);
                Expect(other.Comparison!=null && other.Comparison.Contains(wanted[n]),b.Name+" "+original.Slot+" "+other.Focus);
                Expect(Examples.Regrade(other,b).Focus==other.Focus,"guide and overlay agree on "+other.Slot);
                Expect(!Reference.Read(other).Same(reference),"same name different stats "+other.Slot);
            }
            var ring1=b.Saved("rings");
            var ring2=model.Read(new[]{"Winter Sign","Iron Ring","Ring","+40% to Fire Resistance","+49 to maximum Life"},b);
            Expect(!ring1.Same(Reference.Read(ring2)),"same name and life but different resistances");
            Expect(ring2.Changes.Length==1 && ring2.Changes[0].StartsWith("Life"),"never mix fire with cold");
            b.Ring=2;
            Expect(b.Saved("rings")==null,"ring 2 starts empty");
            b.Remember(Reference.Read(ring2));
            var third=model.Read(new[]{"Iron Ring","+20% to Fire Resistance","+28% to Cold Resistance"},b);
            Expect(third.Comparison.Contains("Ring 2") && third.Comparison.Contains("40% → 20%"),"ring 2 comparison");
            var trial=b.ForRing(1);
            Expect(Examples.Regrade(third,trial).Comparison.Contains("Ring 1") && b.Ring==2,"preview doesn't switch active ring");
            b.Forget("rings");
            Expect(b.Saved("rings")==null && b.ForRing(1).Saved("rings")==ring1,"independent ring removal");
            var mixed=model.Read(new[]{"Iron Ring","12% increased maximum Life","Adds 4 to 8 Physical Damage to Attacks"},trial);
            Expect(mixed.Comparison==null && mixed.Focus.Contains("No matching"),"no comparing different damage types or life units");
            var repeated=model.Read(new[]{"Iron Ring","+5 to maximum Life","+12 to maximum Life"},trial);
            Expect(Reference.Read(repeated)==null,"skip duplicate ambiguous life values");
            var conditional=model.Read(new[]{"Iron Ring","+50 to maximum Life while moving"},trial);
            Expect(Reference.Read(conditional)==null,"ignore conditional bonuses");
            var armor=Reference.Read(model.Read(Examples.Items[4],b));
            Expect(armor.Get("Evasion")=="279" && armor.Get("Energy shield")=="87","use displayed defenses without adding modifiers again");
            var bow=model.Read(new[]{"Greatbow","Bow","Physical Damage: 150-250","Elemental Damage: 10-20, 30-40","Attacks Per Second: 1.50","11% increased Attack Speed"},b);
            Expect(Reference.Read(bow).Get("Elemental damage/sec")=="75" && Reference.Read(bow).Get("Physical damage/sec")=="300","elemental and physical rates stay separate");
            bow.Properties[1]="Elemental Damage: 10-20, ???";
            Expect(Reference.Read(bow).Get("Elemental damage/sec")==null,"incomplete damage ranges");
            Expect(Reference.Read(model.Read(Examples.Items[9],b))==null,"outside Ice Shot equipment");
        }
    }
    // Run the same picker handlers without showing a window or activating the desktop.
    // A detached control tree permits PerformClick without a visible top-level form.
    static void BackgroundPickerChecks(Model model){
        var store=new Profiles(System.IO.Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv"));
        var build=store.Selected;
        Action<Item,Action<Panel>> exercise=(item,actions)=>{
            using(var form=new Picker(store,model,item))
            using(var root=new Panel()){
                foreach(var child in form.Controls.Cast<Control>().ToList())root.Controls.Add(child);
                actions(root);
                Expect(!form.Visible && !form.IsHandleCreated,"no desktop window during background test");
            }
        };
        Func<Panel,string,Button> button=(root,text)=>root.Controls.OfType<Panel>()
            .SelectMany(p=>p.Controls.OfType<Button>()).Concat(root.Controls.OfType<Button>())
            .SingleOrDefault(b=>b.Visible && b.Text==text);
        foreach(var row in Examples.Items.Take(9)){
            var piece=model.Read(row,build);
            string label=piece.Slot=="rings"?"ring 1":Reference.Label(piece.Slot);
            exercise(piece,root=>{
                button(root,"Use as my "+label).PerformClick();
                button(root,"Undo").PerformClick();
                Expect(build.Saved(piece.Slot)==null,"undo pending "+label);
                button(root,"Use as my "+label).PerformClick();
                button(root,"Apply changes").PerformClick();
                Expect(Reference.Read(piece).Same(build.Saved(piece.Slot)),"apply "+label);
            });
        }
        var other=model.Read(new[]{"Iron Ring","+45 to maximum Life","+20% to Fire Resistance"},build);
        var one=build.Saved("rings");
        exercise(other,root=>{
            button(root,"Ring 2").PerformClick();
            button(root,"Use as my ring 2").PerformClick();
            Expect(build.Ring==1 && build.Saved("rings")==one,"ring draft is isolated");
            button(root,"Apply changes").PerformClick();
        });
        Expect(build.Ring==2 && build.Saved("rings").Same(Reference.Read(other)),"apply second ring");
        exercise(other,root=>{
            button(root,"Ring 1").PerformClick();
            button(root,"Clear").PerformClick();
            button(root,"Cancel").PerformClick();
        });
        Expect(build.Ring==2 && build.ForRing(1).Saved("rings")==one,"cancel ring switch and deletion");
        exercise(null,root=>{
            var list=root.Controls.OfType<ComboBox>().Single(c=>c.AccessibleName=="Preview gear");
            list.SelectedIndex=7;
            Expect(button(root,"Use as my ring 2")==null,"example ring cannot replace a real item");
            button(root,"Clear").PerformClick();
            button(root,"Apply changes").PerformClick();
        });
        Expect(build.Saved("rings")==null && build.ForRing(1).Saved("rings")==one,"clear only active ring");
        var shown=model.Read(new[]{"Swift Steps","Bound Boots","25% increased Movement Speed","+62 to maximum Life"},build);
        build.Track(Reference.Read(shown));
        exercise(shown,root=>{
            Expect(root.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Label>()).Any(l=>l.Text.StartsWith("Seen on Shift") && l.Text.Contains(shown.Name)),
                "gear guide identifies the automatic reference");
            button(root,"Clear").PerformClick();
            button(root,"Cancel").PerformClick();
        });
        Expect(build.IsTracked("boots"),"cancel leaves tracked boots in place");
    }
    static int checks;
    static void Expect(bool success,string description){
        if(!success){Console.Error.WriteLine("Failed: "+description);Environment.Exit(1);}
        checks++;
    }
    static void BlockedLabels(Item item,Build build){
        // The title is flush with the top of the game. Busy scenery denies
        // both corners and both external bars, but a guide can dock safely.
        var game=new Rectangle(0,0,2560,1369);
        var card=new Rectangle(1109,0,692,673);
        var mouse=new Point(1890,295);
        var crop=Detect.Crop(game,mouse);
        using(var frame=new Bitmap(crop.Width,crop.Height))
        using(var source=new Bitmap(card.Width,card.Height)){
            using(var g=Graphics.FromImage(frame))g.Clear(Color.Gray);
            using(var g=Graphics.FromImage(source))g.Clear(Color.Gray);
            var free=Legend.FreeSpace(frame,crop);
            var dock=StatGuide.Scenery(frame,crop,game,card,mouse,Rectangle.Empty);
            Action<Item,bool,DateTime,GuideRows> verify=(gear,show,when,expected)=>{
                var guide=StatGuide.Place(gear,card,game,mouse,free,dock,expected);
                Expect(!guide.IsEmpty && guide.Top>=card.Bottom && !guide.IntersectsWith(Inventory.Crop(game))
                    && !guide.Contains(mouse),"blocked labels stay below the card outside inventory");
                Point at;
                using(var layer=Legend.Compose(gear,source,card,game,mouse,build,show,out at,free,dock,when))
                using(var reference=new Bitmap(layer.Width,layer.Height,PixelFormat.Format32bppPArgb)){
                    Expect(Rectangle.Union(card,guide)==new Rectangle(at,layer.Size),"guide size for "+expected);
                    guide.Offset(-at.X,-at.Y);
                    using(var g=Graphics.FromImage(reference))StatGuide.Paint(g,guide,gear,build,expected);
                    int purple=0,changed=0;
                    for(int y=guide.Top;y<guide.Bottom;y+=2)for(int x=guide.Left;x<guide.Right;x+=2){
                        var c=layer.GetPixel(x,y);
                        if(c!=reference.GetPixel(x,y))changed++;
                        if(y>=guide.Bottom-32 && c.A>180 && c.R>170 && c.B>185 && c.G+25<c.R)purple++;
                    }
                    Expect(changed==0,"expected guide content for "+expected);
                    Expect((purple>2)==((expected&GuideRows.Key)!=0),"priority key follows legend toggle");
                }
            };
            verify(item,true,Market.Checked,GuideRows.Key|GuideRows.Price);
            verify(item,false,Market.Checked,GuideRows.Price);
            verify(item,true,Market.Checked.AddHours(25),GuideRows.Key|GuideRows.Refresh);
            var other=Examples.Regrade(item,build);
            other.ReadyToCompare=true;
            verify(other,true,Market.Checked,GuideRows.Key|GuideRows.Price);
            other.ReadyToCompare=false;
            other.Base="Cavalry Bow";
            verify(other,true,Market.Checked,GuideRows.Key);
            verify(other,false,Market.Checked,GuideRows.None);
            Point origin;
            foreach(var limit in new[]{175,150}){
                Func<Rectangle,bool> narrow=r=>r.Height<=limit && dock(r);
                var rows=limit==175?GuideRows.Price:GuideRows.None;
                var smaller=StatGuide.Place(item,card,game,mouse,free,narrow,rows);
                using(var layer=Legend.Compose(item,source,card,game,mouse,build,true,out origin,free,narrow,Market.Checked))
                    Expect(!smaller.IsEmpty && new Rectangle(origin,layer.Size)==Rectangle.Union(card,smaller),"keep what fits at "+limit);
            }
            using(var layer=Legend.Compose(item,source,card,game,mouse,build,true,out origin,free,r=>false,Market.Checked))
                Expect(new Rectangle(origin,layer.Size)==card,"no fallback without safe room");
        }
    }
    static void StatGuideChecks(Model model){
        foreach(var build in Build.Defaults())
        foreach(var lines in Examples.Items.Take(9)){
            var item=model.Read(lines,build);
            Expect(item.Targets.Length>0 && item.Targets.All(t=>!string.IsNullOrEmpty(t.Why)),build.Name+" reasons "+item.Slot);
            foreach(int h in new[]{720,1080,1440,2160}){
                var screen=new Rectangle(-h*16/9,50,h*16/9,h);
                var card=new Rectangle(screen.Left+h/2,50+h/4,h/2,h/2);
                var guide=StatGuide.Place(item,card,screen,Point.Empty,r=>true);
                Expect(!guide.IsEmpty && screen.Contains(guide) && !guide.IntersectsWith(card),"guide fits "+h);
                var cursor=new Point(guide.Left+5,guide.Top+5);
                var moved=StatGuide.Place(item,card,screen,cursor,r=>true);
                Expect(!moved.IsEmpty && !moved.Contains(cursor),"avoid pointer "+h);
            }
        }
        var early=Build.Defaults()[0];
        Expect(Model.Grade("+12% increased Attack and Cast Speed",false)==Kind.Attack,"signed combined speed");
        var quiver=model.Read(Examples.Items[0].Concat(new[]{"12% increased Attack and Cast Speed"}),early);
        Expect(quiver.Targets.Single(t=>t.Name=="Attack speed").Hit &&
            Reference.Read(quiver,true).Get("Attack speed")=="12%","combined attack and cast speed");
        foreach(var text in new[]{"12% increased Cast Speed","12% reduced Attack and Cast Speed","12 increased Attack and Cast Speed","12% increased Attack and Cast Speed while moving"}){
            var other=model.Read(Examples.Items[0].Concat(new[]{text}),early);
            Expect(!other.Targets.Single(t=>t.Name=="Attack speed").Hit,"exclude "+text);
        }
        var savedGame=new Rectangle(0,23,2560,1369);
        var pointer=new Point(2120,900);
        var cardBox=new Rectangle(1793,70,692,776);
        var crop=Detect.Crop(savedGame,pointer);
        using(var frame=new Bitmap(crop.Width,crop.Height)){
            using(var g=Graphics.FromImage(frame))g.Clear(Color.Gray);
            var free=Legend.FreeSpace(frame,crop);
            var dock=StatGuide.Scenery(frame,crop,savedGame,cardBox,pointer,Rectangle.Empty);
            var guide=StatGuide.Place(quiver,cardBox,savedGame,pointer,free,dock);
            Expect(!guide.IsEmpty && crop.Contains(guide) && guide.Right<Inventory.Crop(savedGame).Left,"dock beside inventory");
            Expect(!StatGuide.Scenery(frame,crop,savedGame,cardBox,pointer,guide)(guide),"reserve details panel");
        }
        using(var pair=Pair()){
            var bounds=new Rectangle(Point.Empty,pair.Size);
            var cursor=new Point(960,650);
            var first=Detect.Find(pair,cursor,pair.Height);
            var dock=StatGuide.Scenery(pair,bounds,bounds,first,cursor,Rectangle.Empty);
            Expect(!first.IsEmpty && !dock(new Rectangle(10,50,200,100)),"second tooltip blocks scenery fallback");
        }
        var custom=new Build("My rules"){Custom=true,Gear="boots",Want="life,life,cast speed"};
        var game=new Rectangle(0,0,1920,1080);
        var area=new Rectangle(600,200,600,450);
        var ring=model.Read(Examples.Items[7],custom);
        Expect(StatGuide.Place(ring,area,game,Point.Empty,r=>true).IsEmpty,"no off-build custom advice");
        var boots=model.Read(Examples.Items[2],custom);
        Expect(boots.Targets.Length==2 && boots.Matched==1,"custom targets");
        Expect(StatGuide.Place(boots,area,game,Point.Empty,r=>false).IsEmpty,"occupied frame");
        Expect(StatGuide.Place(boots,area,game,Point.Empty,null).IsEmpty,"uncaptured frame");
    }
    static void AltFrame(Bitmap scene,Rectangle area,Point mouse,Item item,Build build,string path){
        Point at;
        var game=new Rectangle(Point.Empty,scene.Size);
        using(var card=scene.Clone(area,PixelFormat.Format32bppArgb))
        using(var layer=Legend.Compose(item,card,area,game,mouse,build,true,out at,Legend.FreeSpace(scene,game))){
            Expect(layer.Height>area.Height+100 || layer.Width>area.Width+100,"Alt guide rendered "+area+" "+layer.Size+" "+item.State+" "+item.Slot);
            Point originalAt;
            using(var original=Legend.Compose(item,card,area,game,mouse,build,true,out originalAt)){
                using(var expected=new Bitmap(original.Width,original.Height,PixelFormat.Format32bppPArgb)){
                    using(var g=Graphics.FromImage(expected))g.DrawImageUnscaled(layer,at.X-originalAt.X,at.Y-originalAt.Y);
                    Expect(Enumerable.Range(0,original.Height).All(y=>Enumerable.Range(0,original.Width).All(x=>
                        original.GetPixel(x,y)==expected.GetPixel(x,y))),"unchanged marks, legend and price");
                }
            }
            if(path==null)return;
            var crop=Rectangle.Intersect(game,Rectangle.Inflate(new Rectangle(at,layer.Size),20,20));
            using(var frame=scene.Clone(crop,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(layer,at.X-crop.X,at.Y-crop.Y);
                frame.Save(path,ImageFormat.Png);
            }
        }
    }
    static void GreatbowChecks(Model model){
        const string quality="+20% to Maximum Quality",range="50% reduced Projectile Range";
        foreach(var build in Build.Defaults()){
            build.PobPath="fixture.xml";
            Func<string,string[],Item> read=(basis,mods)=>model.Read(new[]{"Winter Branch",basis,"Bow",
                "Physical Damage: 170-250","Attacks per Second: 1.40"}.Concat(mods).Concat(new[]{
                "150% increased Physical Damage","Adds 20 to 40 Physical Damage","15% increased Attack Speed"}),build);
            var other=model.Read(new[]{"Ash Flight","Adherent Bow","Physical Damage: 70-110",
                "Attacks per Second: 1.55","40% increased Physical Damage","15% increased Attack Speed"},build);
            var supported=read("Snakewood Shortbow",new string[0]);
            Expect(GearScore.Rate(supported,build)!=null && Comparison.Match(other,supported,true,false,
                build,Rectangle.Empty,true,true).Checklist.SwapRequest!=null,"ordinary bow stays eligible for a linked check");
            var complete=read("Greatbow",new[]{"Quality: +40%",quality,range});
            Expect(GearScore.Rate(complete,build)!=null,"fit on verified Greatbow with actual quality");
            foreach(bool detail in new[]{true,false})foreach(bool worn in new[]{true,false}){
                var result=Comparison.Match(other,complete,!worn,worn,build,Rectangle.Empty,true,detail);
                Expect(result.Checklist.Fit!=null && result.Verdict.Condition.Contains("50%"),
                    "Greatbow fit retains the range cost");
                var request=result.Checklist.SwapRequest;
                Expect(detail?request!=null && request.Contains("Quality: 40") && request.Contains("Physical Damage") &&
                    request.Contains("Reduced Projectile Range") && request.Contains("Maximum Quality"):request==null,
                    "only detailed comparison sends quality, weapon values and both implicits");
            }
            foreach(var mods in new[]{new[]{quality,range},new[]{quality},new[]{range},new string[0],
                new[]{"Quality: +40%",quality},new[]{"Quality: +40%",range},new[]{"Quality: +41%",quality,range},
                new[]{"Quality: +40%",quality,range,range},new[]{"Quality: +40%",quality,range,"10% reduced Attack Speed"}}){
                var item=read("Greatbow",mods);
                Expect(item.Base=="Greatbow" && GearScore.Rate(item,build)==null,"no fit with either Greatbow implicit missing or unsupported");
                foreach(string mod in mods.Where(x=>!x.StartsWith("Quality:")))Expect(item.Stats.Any(s=>string.Equals(s.Text,mod,StringComparison.OrdinalIgnoreCase)),
                    "keep the visible Greatbow implicit "+mod);
                foreach(bool detail in new[]{false,true})foreach(bool worn in new[]{false,true}){
                    var pair=Comparison.Match(other,item,!worn,worn,build,Rectangle.Empty,true,detail);
                    Expect(pair!=null && pair.Checklist.Fit==null && pair.Checklist.LeftFit==null &&
                        pair.Checklist.RightFit==null && pair.Checklist.SwapRequest==null &&
                        pair.Checklist.Simulation==null,"no Greatbow comparison score or simulation");
                    Expect(pair.Keys.Contains("Physical damage/sec"),"Greatbow damage stays visible");
                    if(mods.Contains(range) && mods.Length<=3)Expect(pair.Verdict.Condition.Contains("50%"),"preserve the visible range penalty");
                }
            }
            foreach(var mods in new[]{new[]{quality},new string[0]}){
                var unknown=read("",mods);
                Expect(unknown!=null && unknown.Base=="Bows" && GearScore.Rate(unknown,build)==null,
                    "a class-only bow read cannot rule out the missing Greatbow penalty");
                var pair=Comparison.Match(unknown,other,true,false,build,Rectangle.Empty,true,true);
                Expect(pair!=null && pair.Checklist.Fit==null && pair.Checklist.SwapRequest==null,
                    "no comparison score or swap when the bow base is missing");
            }
        }
    }
    [STAThread] public static void Main(string[] args){
        if(args.Length>0 && args[0]=="gear-store"){
            GearStoreChecks.Run(new Model(),Expect);
            PartialGearChecks.Run(new Model(),Expect);
            SplitRollChecks.Run(new Model(),Expect);
            WornRetryChecks.Run(new Model(),Expect);
            Console.WriteLine(checks+" gear storage checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="gear-lab"){
            GreatbowChecks(new Model());
            GearLabChecks.Run(new Model(),Expect);
            SimulationChecks(new Model());
            if(args.Length>1 && args[1]=="integration")GearLabChecks.Integration(Expect);
            Console.WriteLine(checks+" Gear Lab checks passed");
            return;
        }
        if(args.Length>0 && args[0]=="guide-stage"){
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
            var profiles=new Profiles("bin/guide-test.tsv");
            var model=new Model();
            var boots=model.Read(Examples.Items[2],profiles.Selected);
            using(var picker=new Picker(profiles,model,boots)){
                picker.Text="FrostLens  •  Gear guide  /  Sample hover";
                if(args.Length>1)picker.Shown+=(s,e)=>{
                    using(var bmp=new Bitmap(picker.Width,picker.Height)){
                        picker.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        bmp.Save(args[1],ImageFormat.Png);
                    }
                };
                if(picker.ShowDialog()==DialogResult.OK){
                    var saved=picker.Choice.Saved("boots");
                    Console.WriteLine(saved==null?"No boots saved":saved.Summary);
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="motion-stage"){NativeMotion();return;}
        if(args.Length>0&&(args[0]=="motion"||args[0]=="live")){Console.WriteLine("Continuous capture removed. Use background.");return;}
        if(args.Length>0 && (args[0]=="picker"||args[0]=="stage")){
            Game.SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
            var mm=new Model();var testStore=new Profiles("bin/fixture.tsv");
            if(args[0]=="picker"){
                using(var picker=new Picker(testStore,mm,null)){
                    if(picker.ShowDialog()==DialogResult.OK){
                        testStore.Selected=picker.Choice;testStore.Save();
                    }
                }
            } else {
                using(var f=new Form{Text="FrostLens • Alignment test",ClientSize=new Size(716,560),StartPosition=FormStartPosition.CenterScreen,BackColor=Color.Black})
                using(var marks=new Marks())
                using(var sample=Sample()){
                    var regionBox=Detect.Find(sample,new Point(1210,864),1369);
                    var gear=Lens.Read(sample,regionBox,mm,testStore.Selected).Result;
                    var region=new Rectangle(833,263,716,560);
                    f.Paint+=(s,e)=>e.Graphics.DrawImageUnscaled(sample,-region.X,-region.Y);
                    Action sync=()=>{var bounds=regionBox;bounds.Offset(f.PointToScreen(Point.Empty));bounds.Offset(-region.X,-region.Y);using(var card=sample.Clone(regionBox,PixelFormat.Format32bppArgb))marks.Present(gear,card,bounds,new Rectangle(bounds.Left,bounds.Top-180,1800,1369),Point.Empty,testStore.Selected);};
                    f.Shown+=(s,e)=>sync();
                    f.Move+=(s,e)=>{if(f.Visible)sync();};
                    f.MouseClick+=(s,e)=>{f.Text="FrostLens • Click passed through";marks.Hide();};
                    f.ShowDialog();
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="shift-checklist"){ChecklistChecks(new Model(),args[1]);return;}
        if(args.Length==2&&args[0]=="shift-bows"){BowVerdicts(new Model(),args[1]);return;}
        if(args.Length==2&&args[0]=="shift-verdicts"){VerdictChecks(new Model(),args[1]);FlippedQuivers(new Model());return;}
        if(args.Length>0&&args[0]=="shift-pick"){PickChecks(new Model(),args[1]);return;}
        if(args.Length>0&&args[0]=="shift-preview"){CompareChecks(new Model(),args[1]);return;}
        bool background=args.Length>0 && args[0]=="background";
        if(!background && args.Length>0&&args[0]!="bow-preview"){Preview.Export(args[0]);return;}
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        var m=new Model();
        var def=Build.Defaults();
        UtilityChecks(m);
        BowIdentityChecks(m);
        PartialEquippedChecks(m);
        LossChecks.Run(m,Expect);
        IdentityChecks.Run(m,Expect);
        RequirementChecks.Run(m,Expect);
        GreatbowChecks(m);
        GearLabChecks.Run(m,Expect);
        SimulationChecks(m);
        StatGuideChecks(m);
        string folder=background && args.Length==2?args[1]:null;
        using(var sample=Sample()){
            var cursor=new Point(1210,864);
            var box=Detect.Find(sample,cursor,sample.Height);
            AltFrame(sample,box,cursor,Lens.Read(sample,box,m,def[0]).Result,def[0],folder==null?null:folder+"/Alt-Early-Skull-Wrap.png");
        }
        using(var scene=new Bitmap(1800,1369)){
            using(var g=Graphics.FromImage(scene))
            using(var font=new Font("Georgia",20,GraphicsUnit.Pixel))
            using(var blue=new SolidBrush(Color.FromArgb(163,163,255)))
            using(var cyan=new SolidBrush(Color.FromArgb(212,248,255)))
            using(var gold=new SolidBrush(Color.FromArgb(188,166,120)))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center}){
                g.Clear(Color.Black);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var rows=new[]{"DIRE BANE","GREATBOW","BOW","QUALITY: +40%","PHYSICAL DAMAGE: 177-350","CRITICAL HIT CHANCE: 6.50%","ATTACKS PER SECOND: 1.27","REQUIRES: LEVEL 58, 66 STR, 66 DEX","18% INCREASED PHYSICAL DAMAGE","BOW ATTACKS FIRE AN ADDITIONAL ARROW","+20% TO MAXIMUM QUALITY","50% REDUCED PROJECTILE RANGE","39% INCREASED PHYSICAL DAMAGE","+131 TO ACCURACY RATING","15% INCREASED LIGHT RADIUS","ADDS 19 TO 35 PHYSICAL DAMAGE","+3 TO LEVEL OF ALL PROJECTILE SKILLS","86% INCREASED PHYSICAL DAMAGE","15% INCREASED ATTACK SPEED"};
                var ys=new[]{230,259,305,334,363,391,419,458,497,525,565,593,632,660,689,717,745,773,801};
                for(int n=0;n<rows.Length;n++)g.DrawString(rows[n],font,n<2?Brushes.Yellow:n<8?Brushes.LightGray:n<10||n==18?cyan:n>=12&&n<=14?gold:blue,900,ys[n],fmt);
            }
            using(var g=Graphics.FromImage(scene))g.DrawLine(Pens.Gold,552,288,1248,288);
            var area=Detect.Find(scene,new Point(900,1016),1369);
            Expect(area.Top<230&&area.Bottom>=835,"full Greatbow card "+area);
            var item=Lens.Read(scene,area,m,def[0]).Result;
            Expect(item!=null&&item.Slot=="bows"&&item.Stats.Count==11,"Greatbow OCR");
            Expect(Math.Abs(Market.PhysicalDps(item)-334.645)<.001,"Greatbow pDPS "+item.Summary);
            Expect(Market.Estimate(item,Market.Checked).Contains("12–15"),"priced Greatbow");
            BlockedLabels(item,def[0]);
            bool fresh;
            Expect(Market.Estimate(item,Market.Checked.AddDays(2),out fresh).Contains("Recheck") && !fresh,"stale estimate");
            Expect(Market.Estimate(item,Market.Checked,out fresh).Contains(Market.Range) && fresh,"dated corner estimate");
            var other=Examples.Regrade(item,def[2]);
            other.Stats.RemoveAt(1);
            Expect(Market.Estimate(other,Market.Checked)=="","no pricing without arrow");
            other=Examples.Regrade(item,def[3]);
            other.Base="Cavalry Bow";
            Expect(Market.Estimate(other,Market.Checked)=="","different base excluded");
            AltFrame(scene,area,new Point(900,1016),Examples.Regrade(item,def[3]),def[3],folder==null?null:folder+"/Alt-Critical-Dire-Bane.png");
            bool hint;
            var legend=Legend.Place(item,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),out hint);
            Expect(!legend.IsEmpty&&legend.Bottom<230,"Greatbow legend above name");
            using(var card=scene.Clone(area,PixelFormat.Format32bppArgb))
            using(var output=Marks.Render(item,card,1369,def[0],false)){
                Point location;
                using(var available=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),def[0],true,out location)){
                    Expect(location==area.Location && available.GetPixel(60,365-area.Top).A>0,"open Greatbow corner gets the legend");
                }
                var left=Corners.Find(card,item,1369,Point.Empty,false);
                var right=Corners.Find(card,item,1369,Point.Empty,true);
                Expect(!left.IsEmpty && !right.IsEmpty,"space on both sides");
                var screen=new Rectangle(Point.Empty,scene.Size);
                var plain=StatGuide.Place(item,area,screen,Point.Empty,r=>false,r=>true);
                using(var layer=Legend.Compose(item,card,area,screen,Point.Empty,def[0],true,out location,r=>false,r=>true,Market.Checked))
                    Expect(!plain.IsEmpty && Rectangle.Union(area,plain)==new Rectangle(location,layer.Size),"corner labels stay out of the guide");
                bool current;
                Market.Estimate(item,DateTime.Now,out current);
                using(var layer=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),Point.Empty,def[0],true,out location))
                using(var rendered=new Bitmap(card)){
                    using(var g=Graphics.FromImage(rendered))g.DrawImageUnscaled(layer,location.X-area.X,location.Y-area.Y);
                    var noFoot=new Point(area.Left+area.Width/2,area.Bottom+12);
                    Point topLeft;
                    using(var top=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),noFoot,def[0],true,out topLeft)){
                        Expect(topLeft.Y<area.Top+item.TitleTop && top.GetPixel(area.Width/2,area.Top+item.TitleTop-40-topLeft.Y).A>0,"lift guidance when pointer covers footer");
                    }
                    using(var none=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),noFoot,def[0],true,out topLeft,r=>false)){
                        Expect(topLeft==area.Location && none.Size==area.Size,"hide advice when outside areas are occupied");
                    }
                    Expect(new HoverStamp(card,area,item).Matches(rendered),"corner text does not invalidate hover");
                    Expect((layer.GetPixel(right.Left+6,right.Top+6).A!=0)==current,"only current asks inside");
                    Expect(item.TextBoxes.All(r=>!left.IntersectsWith(r)&&!right.IntersectsWith(r)),"clear of all OCR rows");
                }
                using(var off=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),Point.Empty,def[0],false,out location)){
                    Expect(off.GetPixel(left.Left+8,left.Top+8).A==0,"hidden legend stays hidden");
                }
                using(var crowded=new Bitmap(card)){
                    using(var brush=Graphics.FromImage(crowded))brush.FillRectangle(Brushes.Gray,0,303-area.Top,card.Width,10);
                    using(var blocked=Legend.Compose(item,crowded,area,new Rectangle(Point.Empty,scene.Size),new Point(900,area.Bottom+40),def[0],true,out location)){
                        Expect(blocked.GetPixel(346,legend.Top-location.Y-20).A>0,"price visible when cursor blocks footer");
                    }
                }
                if(args.Length==2&&args[0]=="bow-preview"){
                    Point origin;
                    using(var layer=Legend.Compose(item,card,area,new Rectangle(Point.Empty,scene.Size),new Point(900,1016),def[0],true,out origin))
                    using(var frame=new Bitmap(724,758)){
                        using(var graph=Graphics.FromImage(frame)){
                            graph.DrawImageUnscaled(scene,-538,-145);
                            graph.DrawImageUnscaled(layer,origin.X-538,origin.Y-145);
                        }
                        frame.Save(args[1],ImageFormat.Png);
                    }
                }
                foreach(int n in new[]{4,5,6,10}){
                    var stat=item.Stats[n];
                    int painted=0;
                    for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int col=stat.Box.Left;col<stat.Box.Right;col++)
                        if(output.GetPixel(col,y).A>90)painted++;
                    Expect(n==6?painted==0:painted>300,"Greatbow mask "+stat.Text+" "+painted);
                }
            }
        }
        var weak=m.Read(new[]{"Bound Boots","1% increased Movement Speed","+1 to maximum Life","+1% to Fire Resistance"},def[0]);
        Expect(weak.State!="Strong fit" && weak.Focus.Contains("speed"),"weak rolls must prompt a speed comparison");
        var x=Preview.Example(m);
        var bow=m.Read(new[]{"Adherent Bow","Bow","18% Increased Physical Damage","Bow Attacks Fire An Additional Arrow","+20% to Maximum Quality","50% Reduced Projectile Range"},def[0]);
        Expect(bow.Stats[1].Kind==Kind.Key && bow.Stats[1].Detail!="value unclear","non-numeric additional arrow");
        Expect(Marks.Blue(Color.FromArgb(212,248,255)) && !Marks.Blue(Color.White),"pale cyan text");
        Expect(def[2].ColorFor("-25 to maximum Energy Shield","helmets",true)==Kind.Low,"negative ES is a penalty in hybrid");
        Expect(def[3].ColorFor("25% reduced Critical Hit Chance","bows",true)==Kind.Low,"reduced crit is a penalty");
        Expect(def[0].ColorFor("+19 to Spirit","amulets",true)!=Kind.Key,"under 30 spirit is not full setup");
        Expect(def[0].ColorFor("Adds 3 to 9 Cold Damage to Spells","rings",true)==Kind.Low,"spell damage excluded");
        Expect(x.Base=="Monastic Garb" && x.Name=="Skull Wrap","base and name");
        Expect(x.Stats.Count==6,"six visible modifiers");
        Expect(x.Stats[0].Detail=="" && x.Stats[1].Detail=="","unsupported hybrid roll left blank");
        Expect(x.Stats[2].Detail.Contains("T13")&&x.Stats[2].Detail.Contains("10–19"),"life roll");
        Expect(x.Stats[3].Detail.Contains("T1 "),"fixed requirement roll");
        Expect(x.Stats[4].Detail.Contains("13.1"),"decimal regeneration");
        var magic=m.Read(new[]{"Icy Broadhead Quiver of Menace","Quiver","Requires: level 12","Adds 1 to 3 Physical Damage to Attacks","Adds 5 to 10 Cold Damage to Attacks","10% increased Critical Hit Chance for Attacks"},def[0]);
        Expect(magic.Base=="Broadhead Quiver" && magic.Stats.Count==3,"magic affixed base");
        Expect(magic.Stats[0].Kind==Kind.Attack && magic.Stats[2].Kind==Kind.Flex,"noncrit");
        Expect(def[3].ColorFor(magic.Stats[2].Text,"quivers",true)==Kind.Attack,"critical");
        Expect(def[2].ColorFor("+95 to maximum Energy Shield","helmets",true)==Kind.Defense,"ES hybrid");
        Expect(def[1].ColorFor("12% increased Projectile Speed","quivers",true)==Kind.Key,"midgame");
        Expect(m.Read(new[]{"Boots","Unidentified","20% increased Movement Speed"},false)==null,"unidentified");
        Expect(m.Read(new[]{"Ancient Tablet","Adds Irradiated to a Map","55% increased damage"},false)==null,"tablet");
        Expect(m.Read(new[]{"Ring","Requires Level 45"},false)==null,"requirements only");
        Expect(m.Read(new[]{"Body Armour","Evasion Rating: 55","+10 to Maximum Life"},false).Stats[0].Detail=="","unknown base");
        Expect(m.Read(new[]{"Iron Ring","+999% to Fire Resistance"},false).Stats[0].Detail=="","impossible roll");
        Expect(Model.Grade("Adds 5 to 9 Cold Damage to Spells",false)==Kind.Low,"spell restriction");
        Expect(Model.Grade("Minions have 25% increased Attack Speed",false)==Kind.Low,"minion restriction");
        Expect(Model.Grade("30% increased Movement Speed",false)==Kind.Key,"movement");
        Expect(Model.Grade("20% reduced Movement Speed",false)==Kind.Low,"penalty");
        var path=System.IO.Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        var store=new Profiles(path);
        var caster=new Build("Caster"){Custom=true,Want="spell damage, cast speed",Avoid="minions",Gear="wand, helmet"};
        store.All.Add(caster);store.Selected=caster;store.Save();store=new Profiles(path);
        Expect(store.Selected.Name=="Caster","custom profile roundtrip");
        var wand=m.Read(new[]{"Bone Wand","Wand","21% increased Spell Damage"},store.Selected);
        Expect(wand.Stats.First().Kind==Kind.Key && wand.Focus.StartsWith("Look"),"custom highlighting");
        Expect(store.Selected.ColorFor("Minions have cast speed","wands",false)==Kind.Low,"conflicting rule");
        store.Selected=store.All[2];store.Save();
        Expect(new Profiles(path).Selected.Hybrid,"profile switch persisted");
        System.IO.File.WriteAllText(path,"invalid\ninvalid");
        var bad=new Profiles(path);
        bool failed=false;
        try{bad.Save();}catch(System.IO.IOException){failed=true;}
        Expect(bad.LoadError&&failed&&System.IO.File.ReadAllText(path)=="invalid\ninvalid","preserve damaged profile");
        System.IO.File.Delete(path);
        var game=new Rectangle(-2560,23,2560,1369);
        foreach(int i in new[]{0,940,1840}){
            var card=new Rectangle(game.Left+i,800,700,440);
            var mouse=new Point(card.Left+333,1248);
            var place=Detect.Place(game,card,new Size(548,480),mouse);
            Expect(game.Contains(place)&&!place.IntersectsWith(card)&&!place.Contains(mouse),"placement "+i);
        }
        using(var blank=new Bitmap(1200,800))
            Expect(Detect.Find(blank,Point.Empty,800).IsEmpty,"blank screen");
        using(var b=Sample()){
            var sw=Stopwatch.StartNew();
            var rc=Detect.Find(b,new Point(1210,864),b.Height);
            Expect(!rc.IsEmpty && rc.Contains(1190,510),"card located");
            var actual=Lens.Read(b,rc,m,def[0]).Result;
            Expect(actual!=null&&actual.Name=="Skull Wrap"&&actual.Stats.Count==6,"Windows OCR six lines");
            for(int j=0;j<6;j++)Expect(actual.Stats[j].Text==x.Stats[j].Text,"OCR "+j+" "+actual.Stats[j].Text);
            bool tip;
            var bounds=new Rectangle(Point.Empty,b.Size);
            var key=Legend.Place(actual,rc,bounds,Point.Empty,out tip);
            Expect(tip && bounds.Contains(key) && key.Bottom<=352 && key.Top>280 && Math.Abs(key.Left+key.Width/2-1190)<5,"legend above rare title");
            var cursor=new Point(key.Left+10,key.Top+5);
            var below=Legend.Place(actual,rc,bounds,cursor,out tip);
            Expect(!tip&&below.Top>=rc.Bottom && bounds.Contains(below),"cursor fallback below");
            var pinned=new Rectangle(rc.X,0,rc.Width,rc.Height);
            var edge=Examples.Regrade(actual,def[0]);
            edge.TitleTop=8;
            Expect(Legend.Place(edge,pinned,bounds,Point.Empty,out tip).Top>=pinned.Bottom,"top edge");
            Expect(Legend.Place(edge,pinned,new Rectangle(0,0,1800,pinned.Height),Point.Empty,out tip).IsEmpty,"hide if tight");
            using(var card=b.Clone(rc,PixelFormat.Format32bppArgb)){
                var stamp=new HoverStamp(card,rc,actual);
                Expect(stamp.Matches(card),"stable on source");
                using(var blank=new Bitmap(card.Width,card.Height))Expect(!stamp.Matches(blank),"clear if lost");
                foreach(var build in def){
                    var item=Examples.Regrade(actual,build);
                    Point o;
                    using(var layer=Legend.Compose(item,card,rc,bounds,Point.Empty,build,true,out o))
                    using(var result=new Bitmap(card)){
                        using(var g=Graphics.FromImage(result))g.DrawImageUnscaled(layer,o.X-rc.X,o.Y-rc.Y);
                        Expect(stamp.Matches(result),build.Name+" stable after tint");
                        using(var lost=new Bitmap(card.Width,card.Height)){
                            using(var g=Graphics.FromImage(lost))g.DrawImageUnscaled(layer,o.X-rc.X,o.Y-rc.Y);
                            Expect(!stamp.Matches(lost),build.Name+" tint alone cannot hold tooltip");
                        }
                        foreach(var stat in item.Stats){
                            int painted=0,total=0;
                            for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int px=stat.Box.Left;px<stat.Box.Right;px++){
                                var c=card.GetPixel(px,y);
                                if(c.B<200||!Marks.Blue(c))continue;
                                total++;
                                var got=result.GetPixel(px,y);
                                var target=PanelView.colors[(int)stat.Kind];
                                if(Math.Abs(got.R-target.R)+Math.Abs(got.G-target.G)+Math.Abs(got.B-target.B)<85)painted++;
                            }
                            Expect(total>10&&painted>=total*.91,build.Name+" glyph match "+stat.Text+" "+painted+"/"+total);
                        }
                    }
                }
            }
            foreach(var build in def){
                var q=m.Read(Examples.Items[0],build);
                Expect(q.Stats[0].Matches,"added cold target "+build.Name);
                Expect(q.Stats[1].Kind==(build.Mid?Kind.Key:Kind.Attack),"speed "+build.Name);
                Expect(q.Stats[2].Kind==(build.Crit?Kind.Attack:Kind.Flex)&&q.Stats[2].Matches==build.Crit,"crit "+build.Name);
                Expect(m.Read(Examples.Items[5],build).Stats[1].Matches,"bow damage target "+build.Name);
                var helm=m.Read(Examples.Items[1],build);
                Expect(helm.Stats[0].Matches==build.Hybrid && helm.Stats[1].Matches==build.Hybrid,"helmet "+build.Name);
                foreach(var set in Examples.Items)Expect(m.Read(set,build)!=null,build.Name+" "+set[0]);
            }
            using(var card=b.Clone(rc,PixelFormat.Format32bppArgb)){
                var mixed=Examples.Regrade(actual,def[0]);
                for(int n=0;n<6;n++){
                    mixed.Stats[n].Kind=(Kind)n;
                    mixed.Stats[n].Matches=false;
                }
                using(var tint=Marks.Render(mixed,card,b.Height,def[0],false)){
                    foreach(var stat in mixed.Stats){
                        int count=0,wrong=0;
                        for(int y=stat.Box.Top;y<stat.Box.Bottom;y++)for(int col=stat.Box.Left;col<stat.Box.Right;col++){
                            var before=card.GetPixel(col,y);
                            var after=tint.GetPixel(col,y);
                            if(after.A==0)continue;
                            count++;
                            if(!Marks.Blue(before))wrong++;
                            if(before.B>225){
                                var target=PanelView.colors[(int)stat.Kind];
                                if(Math.Abs(after.R-target.R)+Math.Abs(after.G-target.G)+Math.Abs(after.B-target.B)>85)wrong++;
                            }
                        }
                        Expect(wrong==0 && ((int)stat.Kind>3?count==0:count>100),"mask "+stat.Kind);
                    }
                }
                mixed.Stats[0].Detail="value unclear";
                Expect(Marks.Band(mixed.Stats[0],mixed,card.Size,b.Height).IsEmpty,"unreadable");
                mixed.Stats[1].Box=mixed.Stats[2].Box;
                Expect(Marks.Band(mixed.Stats[1],mixed,card.Size,b.Height).IsEmpty,"ambiguous row");
                Point at;
                using(var tint=Legend.Compose(actual,card,rc,bounds,Point.Empty,def[0],false,out at)){
                    Expect(at==rc.Location && tint.GetPixel(tint.Width/2,actual.TitleTop).A==0,"disabled legend leaves title alone");
                }
            }
            Console.WriteLine("Fixture elapsed "+sw.ElapsedMilliseconds+" ms");
        }
        CornerChecks(m,def[0]);
        GuideChecks(m);
        SlotChecks(m);
        EquipmentChecks(m);
        if(background)BackgroundPickerChecks(m);
        if(background)ReaderSpeedChecks.Run(m,Pair(),Expect);
        else GuidePickerChecks(m);
        AltMatchChecks(m);
        CompareChecks(m,null);
        ChecklistChecks(m,null);
        PickChecks(m);
        BowVerdicts(m);
        VerdictChecks(m);
        FlippedQuivers(m);
        TrackingChecks(m);
        GearStoreChecks.Run(m,Expect);
        PartialGearChecks.Run(m,Expect);
        SplitRollChecks.Run(m,Expect);
        WornRetryChecks.Run(m,Expect);
        CenteredSlotChecks.Run(Expect);
        InventoryChecks.Run(m,Expect);
        AltSlotChecks.Run(Expect);
        AdvancedChecks(m);
        MotionChecks();
        Console.WriteLine(checks+" checks passed");
    }
}
