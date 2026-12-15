using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

static class InventoryChecks {
    internal static Bitmap Scene(){
        var frame=new Bitmap(2560,1369);
        using(var card=Check.Sample(true))
        using(var g=Graphics.FromImage(frame))
        using(var font=new Font("Georgia",24,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.Clear(Color.FromArgb(28,26,24));
            g.DrawImageUnscaled(card,130,0);
            g.FillRectangle(Brushes.Wheat,1980,67,315,44);
            g.DrawString("INVENTORY",font,Brushes.Black,2138,89,fmt);
            g.FillEllipse(Brushes.DarkRed,2498,70,34,34);
            g.FillEllipse(Brushes.Gold,1982,370,36,36);
            g.FillEllipse(Brushes.Aquamarine,2249,370,36,36);
            g.FillRectangle(Brushes.Black,2065,290,141,206);
            g.FillRectangle(Brushes.Silver,2068,293,64,198);
        }
        return frame;
    }
    static void HoldAreas(Action<bool,string> expect){
        foreach(int height in new[]{720,973,1369,2160}){
            int width=height*16/9;
            var size=new Size(width,height);
            double unit=height/973.0;
            var anchor=new Point(width-(int)(320*unit),(int)(601*unit));
            var far=new Point(width-(int)(278*unit),(int)(743*unit));
            var ring=new Point(width-(int)(207*unit),(int)(275*unit));
            using(var frame=new Bitmap(width,height)){
                using(var g=Graphics.FromImage(frame)){
                    g.FillRectangle(Brushes.DarkGreen,width-(int)(347*unit),(int)(578*unit),
                        (int)(94*unit),(int)(189*unit));
                    g.FillRectangle(Brushes.Aquamarine,width-(int)(347*unit),(int)(531*unit),
                        (int)(94*unit),(int)(45*unit));
                }
                using(var g=Graphics.FromImage(frame))
                    g.FillRectangle(Brushes.DarkGreen,width-(int)(579*unit),(int)(535*unit),(int)(39*unit),(int)(83*unit));
                var flask=new Point(width-(int)(560*unit),(int)(550*unit));
                var lower=new Point(flask.X,(int)(600*unit));
                expect(Inventory.AltArea(size,flask,frame,"life flasks").Contains(lower) &&
                    Inventory.AltArea(size,flask,frame,"mana flasks").Contains(lower) &&
                    !Inventory.AltArea(size,flask,frame,"charms").Contains(lower),"utility hold sizes "+height);
                var bow=Inventory.AltArea(size,anchor,frame,"bows");
                expect(bow.Contains(far) && !bow.Contains(bow.Right,far.Y) &&
                    Inventory.AltArea(size,far,frame,"bows")==bow,"fixed bow area "+height);
                expect(!Inventory.AltArea(size,anchor,frame,"boots").Contains(far) &&
                    !Inventory.AltArea(size,anchor,frame,"rings").Contains(far),"wrong size stays in one cell "+height);
                expect(Inventory.AltArea(size,ring,frame,"rings").Contains(ring) &&
                    Inventory.AltArea(size,ring,frame,"bows").IsEmpty,"right ring has its own area "+height);
                using(var g=Graphics.FromImage(frame))
                    g.FillRectangle(Brushes.DarkGreen,width-(int)(250*unit),(int)(676*unit),
                        (int)(44*unit),(int)(44*unit));
                expect(!Inventory.AltArea(size,anchor,frame,"bows").Contains(far),"ignore ambiguous tint "+height);
            }
        }
    }
    static void CompareMotion(Action<bool,string> expect){
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        using(var pair=Check.Pair())
        using(var lens=new Lens(false,true,path)){
            using(var g=Graphics.FromImage(pair)){
                g.FillRectangle(Brushes.Wheat,1518,54,145,34);
                g.FillEllipse(Brushes.DarkRed,1874,56,30,28);
                g.FillRectangle(Brushes.DarkGreen,1589,695,102,103);
            }
            Game.Fixture=pair;
            Game.Shots=0;
            Action<Point> move=p=>{Game.Pointer=p;lens.TestTick();};
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading && wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"comparison OCR finished");
            };
            var start=new Point(1605,713);
            int shots=0;
            foreach(bool detailed in new[]{false,true}){
                lens.TestTracking(!detailed);
                Game.ShiftDown=Game.AltDown=false;move(start);
                Game.ShiftDown=true;Game.AltDown=detailed;lens.TestTick();
                move(new Point(1625,730));
                Thread.Sleep(210);lens.TestTick();
                move(new Point(1678,780));finish();
                move(start);
                shots++;
                expect(lens.Showing && Game.Shots==shots,"hold across boots cells during and after OCR "+detailed);
                expect((new Profiles(path).Selected.Saved("boots")!=null)==!detailed,
                    "only enabled Shift tracking persists the marked item");
                move(new Point(1695,780));move(start);
                expect(!lens.Showing && Game.Shots==shots,"leaving boots cancels comparison even on return "+detailed);
            }
            Game.ShiftDown=Game.AltDown=false;lens.TestTick();
            using(var g=Graphics.FromImage(pair))g.FillRectangle(Brushes.DarkGreen,118,608,104,104);
            move(new Point(136,625));Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(150);lens.TestTick();move(new Point(203,698));finish();
            expect(lens.Showing && Game.Shots==3,"stash comparison follows a clear two by two selection");
            move(new Point(225,698));
            expect(!lens.Showing && Game.Shots==3,"stash comparison clears outside the selected area");
            var stash=new Point(136,625);
            expect(Inventory.StashArea(pair,stash,"bows").IsEmpty,"wrong stash footprint");
            using(var utility=new Bitmap(pair.Width,pair.Height)){
                using(var g=Graphics.FromImage(utility))g.FillRectangle(Brushes.DarkGreen,118,608,52,104);
                expect(Inventory.StashArea(utility,stash,"life flasks").Contains(140,691) &&
                    Inventory.StashArea(utility,stash,"belts").IsEmpty &&
                    Inventory.StashArea(utility,stash,"charms").IsEmpty,"stash flask shape is distinct");
            }
            using(var g=Graphics.FromImage(pair)){
                g.FillRectangle(Brushes.Black,118,608,52,52);
                g.FillRectangle(Brushes.Black,1518,54,145,34);
            }
            expect(Inventory.StashArea(pair,new Point(202,695),"boots").IsEmpty,"incomplete stash tint");
            Game.ShiftDown=false;move(start);Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(150);lens.TestTick();move(new Point(1678,780));finish();
            expect(lens.Showing && Game.Shots==4,"clear highlighted group survives a hidden inventory heading");
            using(var g=Graphics.FromImage(pair)){
                g.FillRectangle(Brushes.Wheat,1518,54,145,34);
                g.FillRectangle(Brushes.DarkGreen,1589,800,102,51);
            }
            Game.ShiftDown=false;move(start);Game.ShiftDown=true;lens.TestTick();
            Thread.Sleep(150);lens.TestTick();move(new Point(1678,834));move(start);finish();
            expect(!lens.Showing && Game.Shots==5,"a mistaken three-row selection cannot revive after boots OCR");
            Game.ShiftDown=false;lens.TestTick();
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
            Game.Fixture=null;Game.Mock=false;
        }
    }
    static void NearbyTooltip(Action<bool,string> expect){
        using(var scene=Scene()){
            // At 2560 x 1369 the bow starts at x=1811. The observed Alt card ended at x=1801.
            var pointer=new Point(1873,283);
            Func<int,Rectangle> card=gap=>new Rectangle(1811-gap-692,0,692,656);
            using(var g=Graphics.FromImage(scene)){
                g.FillRectangle(Brushes.Black,0,0,1740,scene.Height);
                g.FillRectangle(Brushes.Black,1811,163,125,256);
                g.FillRectangle(Brushes.Silver,1813,166,59,248);
            }
            foreach(int gap in new[]{10,33,34}){
                var slot=new Inventory().Read(scene,pointer,card(gap),false).Result;
                expect(slot=="bows","Alt recognizes a visible bow with a "+gap+" px gap");
            }
            expect(new Inventory().Read(scene,pointer,card(-4),false).Result==null,
                "four pixels of actual overlap prevent bow tracking");
            expect(new Inventory().Read(scene,new Point(1873,910),card(10),false).Result==null,
                "a nearby card cannot identify a backpack hover as equipped");

            using(var pair=new Bitmap(scene))
            using(var extra=Check.Sample(true)){
                using(var g=Graphics.FromImage(pair))g.DrawImageUnscaled(extra,-440,0);
                expect(!Detect.Find(pair,pointer,pair.Height,card(10)).IsEmpty,"fixture has a second tooltip");
                expect(new Inventory().Read(pair,pointer,card(10),false).Result==null,
                    "a second tooltip prevents nearby Alt tracking");
            }

            // Start without an earlier inventory scan. This Alt must seed the change detector.
            var inventory=new Inventory();
            expect(inventory.Read(scene,pointer,card(10),false).Result=="bows" && inventory.Pending.Count==0,
                "nearby Alt establishes a clean bow baseline");
            expect(inventory.Read(scene,pointer,card(-4),false).Result==null,
                "a previously seen bow cannot bypass four pixels of side overlap");
            var crop=Inventory.Crop(new Rectangle(Point.Empty,scene.Size));
            using(var panel=scene.Clone(crop,scene.PixelFormat))
            using(var extra=Check.Sample(true)){
                // Only the rightmost part of this tooltip reaches the inventory crop.
                using(var g=Graphics.FromImage(panel))
                    g.DrawImage(extra,new Rectangle(1850-686-crop.Left,150,686,400),
                        new Rectangle(847,352,686,400),GraphicsUnit.Pixel);
                expect(inventory.ScanPanel(panel).Result==9 && inventory.Pending.Count==0,
                    "a clipped tooltip covering the bow leaves its saved icon alone");
                using(var g=Graphics.FromImage(panel))g.FillRectangle(Brushes.Black,72,150,3,3);
                expect(inventory.ScanPanel(panel).Result==9 && inventory.Pending.Count==0,
                    "a small break in a clipped title border still protects the hidden bow");
                var fresh=new Inventory();
                expect(fresh.ScanPanel(panel).Result==9,"a hidden bow cannot seed the first inventory scan");
                using(var clear=scene.Clone(crop,scene.PixelFormat))
                    expect(fresh.ScanPanel(clear).Result==10 && fresh.Pending.Count==0,
                        "uncovering the bow establishes a clean baseline");
            }
            using(var g=Graphics.FromImage(scene)){
                g.FillRectangle(Brushes.Black,1811,163,125,256);
                g.FillRectangle(Brushes.Silver,1875,166,59,248);
            }
            using(var panel=scene.Clone(crop,scene.PixelFormat)){
                expect(inventory.ScanPanel(panel).Result==10 && inventory.Pending.Count==1 && inventory.Pending.Contains("bows"),
                    "the first inventory scan after nearby Alt detects only the changed bow");
            }
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Black,1811,163,125,256);
            expect(new Inventory().Read(scene,pointer,card(10),false).Result==null,
                "nearby Alt ignores a blank bow slot");
        }
    }

    // The game draws its pointer and a key hint box ("Alt Inspect", "Shift
    // Alt Price Check") just right of the hovered item, outside the card.
    // From the live check of 15 Dec 2026: Alt on the body armour put that box
    // over Ring 2, and the right column (amulet, Ring 2, boots) kept asking
    // for a recheck with nothing swapped.
    public static void KeyHint(Bitmap frame,Point pointer,int rows=2){
        double u=frame.Height/1372.0;
        Func<double,int> s=v=>(int)Math.Round(v*u);
        using(var g=Graphics.FromImage(frame))
        using(var shade=new SolidBrush(Color.FromArgb(215,12,10,8)))
        using(var cap=new SolidBrush(Color.FromArgb(205,196,170)))
        using(var text=new SolidBrush(Color.FromArgb(214,210,200)))
        using(var magenta=new SolidBrush(Color.FromArgb(214,24,200))){
            var box=new Rectangle(pointer.X+s(18),pointer.Y-s(6),s(192),s(27*rows+2));
            g.FillRectangle(shade,box);
            for(int i=0;i<rows;i++){
                int y=box.Y+s(4+27*i);
                g.FillRectangle(cap,box.X+s(6),y,s(34),s(19));
                g.FillRectangle(text,box.X+s(62),y+s(4),s(i==rows-1?120:70),s(12));
            }
            g.FillPolygon(magenta,new[]{pointer,new Point(pointer.X+s(44),pointer.Y+s(30)),
                new Point(pointer.X+s(40),pointer.Y+s(62)),new Point(pointer.X+s(8),pointer.Y+s(44))});
        }
    }
    static void HintBox(Action<bool,string> expect){
        // Pointer on helmet, body armour and belt: the hint lands on the
        // amulet, Ring 2 and boots in turn.
        var cases=new[]{
            new{Slot="helmets",Pointer=new Point(2150,250)},
            new{Slot="body armours",Pointer=new Point(2150,380)},
            new{Slot="body armours",Pointer=new Point(2150,430)},
            new{Slot="belts",Pointer=new Point(2150,530)}};
        Func<Bitmap> panel=()=>{
            var scene=Scene();
            using(var g=Graphics.FromImage(scene)){
                // Helmet, amulet, belt and boots, each with some inner shape.
                foreach(var r in new[]{new Rectangle(2080,150,112,112),new Rectangle(2245,284,48,48),
                    new Rectangle(2080,520,114,44),new Rectangle(2246,452,112,112)}){
                    g.FillRectangle(Brushes.Black,r);
                    g.FillEllipse(Brushes.Goldenrod,r.X+r.Width/6,r.Y+r.Height/6,r.Width*2/3,r.Height*2/3);
                    g.FillRectangle(Brushes.SaddleBrown,r.X+r.Width/3,r.Y,r.Width/6,r.Height);
                }
            }
            return scene;
        };
        foreach(var c in cases){
            using(var scene=panel())
            using(var frame=scene.Clone(Inventory.Crop(new Rectangle(Point.Empty,scene.Size)),scene.PixelFormat)){
                var inv=new Inventory();
                expect(inv.ScanPanel(frame).Result==10 && inv.Pending.Count==0,"I sees a clean panel before the hint");
                KeyHint(scene,c.Pointer);
                string label=c.Slot+" at "+c.Pointer.Y;
                // The fixture's own card sits left of the panel, like the game's.
                var card=Detect.Single(scene,c.Pointer,scene.Height);
                expect(!card.IsEmpty && inv.Read(scene,c.Pointer,card,false).Result==c.Slot,"Alt on "+label+" beside its card");
                expect(inv.Pending.Count==0,"["+string.Join(",",inv.Pending)+"] the game's key hint and pointer flag no other slot (Alt on "+label+")");
                inv.Confirm(c.Slot);
                using(var clean=panel())
                using(var again=clean.Clone(Inventory.Crop(new Rectangle(Point.Empty,clean.Size)),clean.PixelFormat))
                    expect(inv.ScanPanel(again).Result==10 && inv.Pending.Count==0,"the next I finds nothing to recheck (Alt on "+label+")");
            }
        }
    }
    static void StableIcons(Model model,Action<bool,string> expect){
        using(var scene=Scene())
        using(var frame=scene.Clone(Inventory.Crop(new Rectangle(Point.Empty,scene.Size)),scene.PixelFormat)){
            var build=Build.Defaults()[0];
            var item=model.Read(Examples.Items[4],build);
            var chest=Reference.Read(item);
            var box=new Rectangle(370,295,126,194);
            Action<int,int,int,bool> paint=(left,width,high,tint)=>{
                using(var g=Graphics.FromImage(frame))
                using(var dark=new SolidBrush(Color.FromArgb(32,32,32)))
                using(var light=new SolidBrush(Color.FromArgb(high,high,high)))
                using(var hover=new SolidBrush(Color.FromArgb(96,112,180,180))){
                    g.FillRectangle(dark,box);
                    g.FillRectangle(light,box.X+left*box.Width/8,box.Y,width*box.Width/8,box.Height);
                    if(tint)g.FillRectangle(hover,box);
                }
            };
            Action scan=()=>{
                var draft=build.Snapshot();
                expect(draft.Inventory.ScanPanel(frame).Result==10,"all ten slot regions are visible");
                draft.FilterChanges();
                build.Inventory=draft.Inventory;
            };
            const string key="body armours";
            foreach(bool tinted in new[]{false,true}){
                build.ReplaceGear(new[]{chest},null,null);
                paint(0,4,48,tinted);scan();
                paint(0,4,48,!tinted);scan();
                expect(build.Saved(key)==chest,"the same dim icon survives a uniform hover tint in either direction");
                var unchanged=build.Snapshot();
                paint(0,0,32,false);scan();
                expect(build.NeedsCheck(key),"removing a chest first seen under a highlight masks the old stats");
                build=unchanged;
                paint(4,4,156,false);scan();
                expect(build.NeedsCheck(key),"a different shape still masks the saved stats after tinting");
            }
            build.ReplaceGear(new[]{chest},null,null);
            paint(0,4,156,false);scan();
            paint(0,5,156,false);scan();
            expect(build.Saved(key)==chest,"eight changed samples alone do not discard a reference");
            var confirmed=build.Snapshot();
            paint(1,4,156,false);scan();
            expect(build.NeedsCheck(key),"two small changes cannot hide a 16-sample difference from the original icon");
            var pending=build.Snapshot();
            expect(pending.Track(chest),"marked Shift can confirm a pending item with its icon covered");
            build=pending;
            scan();
            expect(!build.NeedsCheck(key),"a confirmed covered item does not inherit the previous icon");
            build=confirmed;
            paint(0,5,156,false);scan();
            expect(build.Inspect(key,item),"a complete inspection confirms the current shape");
            paint(1,4,156,false);scan();
            expect(build.Saved(key)!=null,"compare against the last confirmed shape after inspection");
            paint(0,0,156,false);scan();
            expect(build.NeedsCheck(key),"removing an item masks its saved stats");
        }
    }

    static void InventoryKey(Model model,Action<bool,string> expect){
        using(var scene=Scene())
        using(var lens=new Lens(false,true)){
            Game.Fixture=scene;Game.Pointer=new Point(150,225);Game.Shots=0;
            Action<bool> key=held=>{Game.InventoryDown=held;lens.TestTick();};
            Action settle=()=>{
                Thread.Sleep(270);lens.TestTick();
                var watch=Stopwatch.StartNew();
                while(lens.Reading && watch.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"inventory scan completed");
            };
            key(false);key(true);key(false);
            expect(Game.Shots==0,"allow the inventory to draw after a quick I tap");
            Game.Pointer=new Point(500,620);
            settle();
            expect(Game.Shots==1 && lens.Showing,"I checks equipment after key release without hovering any slot");
            var first=lens.TestSummary;
            expect(first.Checked==10 && first.Saved==0 && first.Detail.Contains("Alt"),"ten slots do not imply ten known rolls");
            var bounds=first.Place(new Rectangle(0,0,2560,1369));
            expect(!bounds.IsEmpty && bounds.Right<Inventory.Crop(new Rectangle(0,0,2560,1369)).Left,"summary outside inventory");
            using(var layer=first.Render(bounds.Size))expect(layer.GetPixel(10,10).A>220,"readable summary background");
            var profile=lens.TestBuild;
            var chest=Reference.Read(model.Read(Examples.Items[4],profile));
            var boots=Reference.Read(model.Read(Examples.Items[2],profile));
            profile.ReplaceGear(new[]{chest,boots},null,null);
            key(true);settle();
            expect(Game.Shots==2 && lens.TestSummary.Saved==2 && lens.TestItem==null,"reuse imported references without inspecting a tooltip");
            for(int i=0;i<30;i++)key(true);
            lens.TestExpire();settle();
            expect(Game.Shots==2 && !lens.Showing,"holding I does not repeat after expiry");
            key(false);
            using(var g=Graphics.FromImage(scene)){
                g.FillRectangle(Brushes.Black,2065,290,141,206);
                g.FillRectangle(Brushes.Silver,2138,293,64,198);
                // A change to an icon without a saved reference needs no warning.
                g.FillRectangle(Brushes.Silver,2077,516,62,53);
            }
            // A fast down/up edge between normal timer ticks must still count.
            lens.TestPulse();Game.InventoryDown=true;lens.TestPulse();
            Game.InventoryDown=false;lens.TestPulse();settle();
            expect(Game.Shots==3 && lens.TestSummary.Checked==10 && lens.TestSummary.Saved==1 &&
                lens.TestSummary.Detail.Contains("body armour") && profile.Saved("body armours")==null &&
                profile.Saved("boots")==boots,"I invalidates only changed gear after a quick tap");
            expect(profile.Inventory.Pending.SetEquals(new[]{"body armours"}) && !lens.TestSummary.Detail.Contains("belt"),
                "I only prompts for slots with a reference to refresh");
            using(var closed=new Bitmap(scene.Width,scene.Height)){
                Game.Fixture=closed;key(true);key(false);settle();settle();
                expect(Game.Shots==4 && !lens.Showing && profile.Saved("boots")==boots,"closed panel cannot update slots or retry");
            }
            Game.Fixture=scene;key(true);key(false);
            Game.Fixture=null;lens.TestTick();Game.Fixture=scene;settle();
            expect(Game.Shots==4 && !lens.Showing,"focus loss cancels delayed I");
            key(true);key(false);lens.TestPause(true);settle();
            lens.TestPause(false);key(false);
            expect(Game.Shots==4,"pause cancels a queued tap");
            key(true);Game.ShiftDown=true;lens.TestTick();Game.ShiftDown=false;key(false);settle();
            expect(Game.Shots==4,"I chord cannot start Shift or scan equipment");
            lens.TestPulse();Game.InventoryDown=true;lens.TestPulse();
            Game.ShiftDown=true;lens.TestPulse();Game.ShiftDown=false;lens.TestPulse();
            Game.InventoryDown=false;lens.TestPulse();settle();
            expect(Game.Shots==4 && !lens.Showing,"short Shift chord during I must cancel the pending capture");
            Game.InventoryDown=true;lens.TestPulse();Game.InventoryDown=false;lens.TestPulse();
            Game.AltDown=true;lens.TestPulse();Game.AltDown=false;lens.TestPulse();settle();
            expect(Game.Shots==4 && !lens.Showing,"short Alt after releasing I supersedes the queued inventory read");
            Game.InventoryDown=true;lens.TestPulse();Game.InventoryDown=false;lens.TestPulse();
            Game.OtherKey=true;lens.TestPulse();Game.OtherKey=false;lens.TestPulse();settle();
            expect(Game.Shots==4 && !lens.Showing,"Escape after I release cancels the delayed panel read");
            lens.TestInventoryKey(false);key(false);key(true);key(false);settle();
            expect(Game.Shots==4 && profile.Saved("boots")==boots,"the I toggle disables only this shortcut");
            // Hold OCR so the scan is still running when tracking is turned
            // off. A cached heading read can otherwise finish within the tick.
            using(var hold=new ManualResetEventSlim(false)){
                Reader.TestHold=hold;
                try{
                    lens.TestInventoryKey(true);key(false);key(true);key(false);
                    Thread.Sleep(260);lens.TestTick();
                    expect(Game.Shots==5 && lens.Reading,"inventory OCR started");
                    lens.TestTracking(false);
                }finally{Reader.TestHold=null;hold.Set();}
                settle();
            }
            expect(!lens.Showing && profile.NeedsCheck("body armours") && profile.Saved("body armours")==null && profile.Saved("boots")==boots,
                "disabling tracking discards late results and restores only unchanged gear");
            key(false);key(true);key(false);settle();
            expect(Game.Shots==5,"I respects disabled gear tracking");
            lens.TestTracking(true);profile.Custom=true;key(false);key(true);key(false);settle();
            expect(Game.Shots==5,"custom keyword profiles skip gear reads");
            profile.Custom=false;
            key(false);key(true);key(false);settle();
            expect(lens.Showing && Game.Shots==6 && lens.TestSummary.Saved==1 && profile.NeedsCheck("body armours"),
                "a new baseline cannot validate the changed imported chest");
            Game.Pointer=new Point(2138,394);Game.AltDown=true;lens.TestTick();
            expect(!lens.Showing && lens.TestSummary==null,"Alt immediately dismisses the inventory summary");
            settle();
            expect(lens.Showing && profile.SeenOnAlt("body armours") && Game.Shots==7,"Alt still reads a new tooltip after I");
            Game.AltDown=false;
            key(false);Game.AltDown=true;lens.TestPulse();Game.AltDown=false;lens.TestPulse();
            Game.InventoryDown=true;lens.TestPulse();Game.InventoryDown=false;lens.TestPulse();settle();
            expect(Game.Shots==8 && lens.TestSummary!=null,"release Alt then tap I between normal ticks");
            key(false);Game.Fixture=null;Game.Mock=false;
        }
    }
    public static void Run(Model model,Action<bool,string> expect){
        // Start the header while the item operation is still in flight.
        // A shared Windows OCR engine used to abort one of these calls.
        using(var scene=Scene())
        using(var title=scene.Clone(new Rectangle(1980,67,315,44),scene.PixelFormat))
        using(var card=scene.Clone(new Rectangle(975,352,685,411),scene.PixelFormat)){
            var item=Reader.Scan(card);
            var heading=Reader.Heading(title);
            System.Threading.Tasks.Task.WaitAll(item,heading);
            expect(item.Result.Length>=6 && heading.Result.Length>0,"simultaneous item and inventory title OCR");
        }
        using(var scene=Scene()){
            var around=new Rectangle(1580,0,690,390);
            var pointer=new Point(2400,286);
            using(var g=Graphics.FromImage(scene))
            using(var dim=new SolidBrush(Color.FromArgb(201,0,0,0))){
                g.FillRectangle(Brushes.Black,0,0,1580,1369);
                g.FillRectangle(dim,around);
                g.FillRectangle(Brushes.Gold,2375,228,40,106);
            }
            var inv=new Inventory();
            expect(!Inventory.PanelEdges(scene) && inv.Read(scene,pointer,around,false).Result=="quivers",
                "Alt on worn quiver reads a dim but legible Inventory heading");
            expect(inv.ScanPanel(scene).Result==-1 && inv.Read(scene,pointer,around,true).Result==null,
                "dim heading cannot trigger inventory scanning or Shift tracking");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Black,1980,67,315,44);
            expect(inv.Read(scene,pointer,around,false).Result==null,"no inspection without a readable title");
        }
        using(var scene=Scene()){
            var card=new Rectangle(1320,0,692,427);
            var pointer=new Point(2138,394);
            using(var g=Graphics.FromImage(scene))
            using(var dim=new SolidBrush(Color.FromArgb(201,0,0,0))){
                g.FillRectangle(Brushes.Black,0,0,1700,1369);
                g.FillRectangle(dim,1900,60,170,54);
            }
            var inv=new Inventory();
            expect(Inventory.PanelEdges(scene) && inv.Read(scene,pointer,card,false).Result=="body armours",
                "a tooltip can darken the first letter beyond the detected stat rows");
            expect(Inventory.AtSlot(scene.Size,new Point(2000,390))=="rings" &&
                Inventory.AtSlot(scene.Size,new Point(2267,390))=="rings2" &&
                Inventory.AtSlot(scene.Size,new Point(2138,910))==null,
                "equipped positions keep both rings separate and exclude the backpack");
            expect(!Inventory.DimTitle(scene,card,new Point(2138,910)) &&
                inv.Read(scene,pointer,card,true).Result==null,
                "mixed heading fallback only applies to Alt over a worn slot");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Black,2490,60,60,65);
            expect(inv.Read(scene,pointer,card,false).Result==null,"partial title still requires the close button");
        }
        using(var scene=Scene()){
            var inv=new Inventory();
            var ring=new Point(2268,390);
            var card=new Rectangle(1840,0,692,330);
            using(var g=Graphics.FromImage(scene)){
                g.FillRectangle(Brushes.Black,0,0,1700,1369);
                g.FillRectangle(Brushes.Gold,1910,455,106,48);
                g.FillRectangle(Brushes.Gold,2260,449,53,104);
                g.FillRectangle(Brushes.Gold,2075,516,122,20);
            }
            expect(inv.ScanPanel(scene).Result==10,"I establishes a verified inventory for jewelry");
            var swapped=Build.Defaults()[0];
            swapped.Inventory=inv.Snapshot();
            var firstBelt=model.Read(new[]{"Test Strap","Double Belt","+55 to maximum Life"},swapped);
            var newBelt=model.Read(new[]{"New Strap","Double Belt","+90 to maximum Life"},swapped);
            expect(swapped.Inspect("belts",firstBelt) && swapped.Inspect("belts",newBelt),
                "two confirmed belts without sampling a shaded icon");
            using(var changed=new Bitmap(scene)){
                using(var g=Graphics.FromImage(changed)){
                    g.FillRectangle(Brushes.Black,2072,515,130,58);
                    g.FillRectangle(Brushes.Gold,2075,543,122,24);
                }
                expect(swapped.Inventory.ScanPanel(changed).Result==10 && !swapped.NeedsCheck("belts"),
                    "an earlier belt icon cannot invalidate a confirmed replacement");
            }
            var belt=new Point(2130,533);
            var above=new Rectangle(1791,0,692,539);
            expect(inv.Snapshot().Read(scene,belt,above,false).Result=="belts" &&
                new Inventory().Read(scene,belt,above,false).Result==null,
                "vertical tooltip padding requires a matching belt icon");
            using(var covered=new Bitmap(scene)){
                using(var g=Graphics.FromImage(covered))g.FillRectangle(Brushes.Black,2072,515,130,58);
                expect(inv.Snapshot().Read(covered,belt,above,false).Result==null,"a covered belt cannot be adopted");
            }
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Black,1840,0,720,330);
            expect(!Inventory.PanelEdges(scene) && new Inventory().Read(scene,ring,card,false).Result==null,
                "hidden close button alone cannot prove a worn ring");
            expect(inv.Snapshot().Read(scene,ring,card,false).Result=="rings2",
                "an obscured title needs three other distinct visible icons");
            expect(inv.Read(scene,new Point(2270,920),card,false).Result==null,
                "known inventory never turns a backpack hover into an equipped item");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Black,1850,436,600,180);
            expect(!inv.KnownPanel(scene,card,ring),"one matching neighbor is insufficient");
        }
        HoldAreas(expect);
        CompareMotion(expect);
        NearbyTooltip(expect);
        HintBox(expect);
        StableIcons(model,expect);
        InventoryKey(model,expect);
        string path=Path.Combine("bin",Guid.NewGuid().ToString("N")+".tsv");
        using(var scene=Scene())
        using(var lens=new Lens(false,true,path)){
            lens.TestBuild.Hybrid=true;
            Game.Fixture=scene;Game.Pointer=new Point(2138,394);
            Game.Shots=0;
            Game.ShiftDown=false;Game.AltDown=false;Game.OtherKey=false;
            Action finish=()=>{
                var watch=Stopwatch.StartNew();
                while(lens.Reading && watch.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
                expect(!lens.Reading,"finished inventory OCR");
            };
            Action begin=()=>{
                Game.AltDown=false;lens.TestTick();
                Game.AltDown=true;lens.TestTick();Thread.Sleep(165);lens.TestTick();
            };
            begin();finish();
            var build=lens.TestBuild;
            const string chest="body armours";
            expect(lens.Showing && Game.Shots==1 && lens.TestItem.Slot==chest,"one Alt crop includes the equipped chest and its tooltip");
            expect(build.SeenOnAlt(chest) && build.Saved(chest).Get("Evasion")=="279","Alt remembers the chest without a manual save");
            var unverified=new Profiles(path).Selected;
            unverified.Inventory=new Inventory();
            unverified.Inventory.AwaitingIcon.Add(chest);
            expect(unverified.Inventory.ScanPanel(scene).Result>0 && unverified.Inventory.ScanPanel(scene).Result>0 &&
                unverified.ConfirmedPartner(chest)==null,"a missing original icon cannot be verified by two new scans");
            var restored=new Profiles(path).Selected;
            expect(restored.Saved(chest).Get("Evasion")=="279" && !restored.SeenOnAlt(chest) &&
                restored.ConfirmedPartner(chest)==null,"persist worn Alt, withhold stale side and partner evidence");
            expect(restored.Inventory.ScanPanel(scene).Result>0 && restored.SeenOnAlt(chest) &&
                restored.ConfirmedPartner(chest)!=null,"I restores unchanged Alt evidence without a new hover");
            for(int i=0;i<25;i++)lens.TestTick();
            expect(Game.Shots==1,"held Alt never polls inventory");
            Game.Pointer=new Point(2082,310);lens.TestTick();
            Game.Pointer=new Point(2190,480);lens.TestTick();
            expect(lens.Showing && Game.Shots==1,"keep Alt across the equipped chest without another read");
            // Just right of the chest's hover square, which reaches over its frame to x 2218.
            Game.Pointer=new Point(2221,480);lens.TestTick();
            Game.Pointer=new Point(2138,394);lens.TestTick();
            expect(!lens.Showing && Game.Shots==1,"leaving the worn slot ends this hold even on return");
            var original=build.Saved(chest);
            build.StageConfirmed=true;
            var before=build.Snapshot();
            // A bag hover on the same slot type must never adopt the bag item.
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.DarkGreen,2072,815,132,199);
            Game.Pointer=new Point(2138,910);
            begin();
            Game.Pointer=new Point(2090,837);lens.TestTick();finish();
            Game.Pointer=new Point(2197,1000);lens.TestTick();
            expect(lens.Showing && Game.Shots==2,"one Alt read follows a two by three bag item during and after OCR");
            Game.Pointer=new Point(2210,1000);lens.TestTick();
            expect(!lens.Showing && Game.Shots==2,"abort at a neighboring bag cell");
            Game.Pointer=new Point(2138,910);
            expect(Game.Shots==2 && original==build.Saved(chest) && !build.NeedsCheck(chest),"stable icons and bag tooltip");
            using(var g=Graphics.FromImage(scene)){
                g.FillRectangle(Brushes.Black,2065,290,141,206);
                g.FillRectangle(Brushes.Silver,2138,293,64,198);
                // A change to an icon without a saved reference needs no warning.
                g.FillRectangle(Brushes.Silver,2077,516,62,53);
            }
            var afterSwap=new Profiles(path).Selected;
            expect(afterSwap.Inventory.ScanPanel(scene).Result>0 && afterSwap.NeedsCheck(chest) &&
                afterSwap.Saved(chest)==null,"offline swap detected on next inventory check");
            begin();Game.AltDown=false;lens.TestTick();finish();
            expect(Game.Shots==3 && original==build.Saved(chest),"discard changed icon on canceled Alt");
            begin();finish();
            expect(Game.Shots==4 && build.NeedsCheck(chest) && build.Saved(chest)==null &&
                lens.TestItem.Changes.Length==0 && lens.TestItem.Focus.Contains("Gear changed"),"hide old stats until inspection");
            expect(new Profiles(path).Selected.NeedsCheck(chest),"save pending status before another restart");
            expect(!build.NeedsCheck("belts"),"Alt ignores icon changes for unknown gear");
            expect(!build.IsTracked(chest) && build.Inventory.Reminder().Contains("body armour"),"pending slot is named and no longer confirmed");
            Func<Build,string> helmet=profile=>{
                var life=model.Read(new[]{"Stone Guard","Ancestral Tiara","Evasion Rating: 121","+90 to maximum Life","+22 to Intelligence"},profile);
                var shield=model.Read(new[]{"Frost Ward","Ancestral Tiara","Energy Shield: 212","+22 to Intelligence"},profile);
                return Comparison.Match(life,shield,true,false,profile,Rectangle.Empty).Checklist.Pick.Action;
            };
            var uncheckedChest=new Profiles(path).Selected;
            uncheckedChest.Hybrid=true;uncheckedChest.StageConfirmed=true;
            expect(helmet(uncheckedChest)=="Keep equipped before Hybrid","pending restart never justifies a swap");
            expect(helmet(before)=="Use candidate for Hybrid" && helmet(build)=="Keep equipped before Hybrid",
                "a changed chest no longer supports a Hybrid helmet recommendation");
            expect(before.Saved(chest)==original && !before.NeedsCheck(chest),"inventory snapshot is independent");
            Game.Pointer=new Point(2138,394);
            begin();finish();
            expect(Game.Shots==5 && !build.NeedsCheck(chest) && build.Saved(chest)!=null,"Alt on replaced gear restores the reference");
            expect(new Profiles(path).Selected.Saved(chest)!=null,"replacement saved before exit");
            expect(helmet(build)==helmet(before),"reinspection restores the pairing");
            lens.TestTracking(false);
            begin();finish();
            expect(Game.Shots==6 && lens.Showing && build.Saved(chest)==null,"disabled tracking still inspects with Alt");
            Game.Pointer=new Point(2082,310);lens.TestTick();
            expect(lens.Showing,"movement works without tracking equipped gear");
            Game.ClickDown=true;lens.TestTick();Game.ClickDown=false;lens.TestTick();
            // Owner's choice 15 Dec 2026 (PR 96): a click after the capture keeps
            // the result up while Alt is held. It still never takes a second capture.
            expect(lens.Showing && Game.Shots==6 && lens.TestClicked,"an Alt click keeps the shown result and cannot rearm the same hold");
            Game.AltDown=false;lens.TestTick();
            Game.Fixture=null;Game.Mock=false;
            File.Delete(Path.ChangeExtension(path,"gear"));
            File.Delete(Path.ChangeExtension(path,"gear.lock"));
        }
        using(var scene=Scene()){
            var build=Build.Defaults()[0];
            var inventory=build.Inventory;
            var pointer=new Point(2138,394);
            var card=Detect.Find(scene,pointer,scene.Height);
            var original=inventory.Read(scene,pointer,card,false).Result;
            expect(original=="body armours","right-aligned panel coordinates");
            var left=inventory.Read(scene,new Point(2000,390),card,false).Result;
            var right=inventory.Read(scene,new Point(2267,390),card,false).Result;
            var one=model.Read(new[]{"Iron Ring","+33 to maximum Life"},build);
            var two=model.Read(new[]{"Iron Ring","+48 to maximum Life"},build);
            expect(left=="rings" && right=="rings2" && build.Inspect(left,one) && build.Inspect(right,two) &&
                build.Saved("rings").Get("Life")=="33" && build.ForRing(2).Saved("rings").Get("Life")=="48","ring positions stay separate");
            expect(!build.Inspect(original,one) && !build.Inspect(null,two),"slot mismatch and bag cannot track");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.DimGray,2065,290,141,206);
            expect(inventory.Read(scene,pointer,card,false).Result==null,"no tracking from a blank slot");
            inventory=build.Inventory=new Inventory();
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Silver,2068,293,64,198);
            expect(inventory.Read(scene,pointer,card,false).Result==original,"restore a visible icon");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.DimGray,2065,290,141,206);
            var covered=inventory.Read(scene,pointer,new Rectangle(1960,240,460,400),false).Result;
            expect(covered==null && !build.NeedsCheck(original),"covered icon stays unknown");
            var result=inventory.Read(scene,pointer,card,true).Result;
            expect(result==null && build.NeedsCheck(original),"Shift can detect an icon change without treating a hover as equipped");
            using(var g=Graphics.FromImage(scene))g.FillRectangle(Brushes.Wheat,1980,67,315,44);
            expect(inventory.Read(scene,pointer,card,false).Result==null,"no Inventory text, no update");
            build.ClearTracked();
            expect(!build.NeedsCheck(original) && build.Saved("rings")==null,"clear both icon history and automatic references");
        }
    }
}
