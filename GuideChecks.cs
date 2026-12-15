using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;

partial class Check {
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
}
