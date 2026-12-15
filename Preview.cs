using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
class Preview {
    public static Item Example(Model m){
        return m.Read(new[]{"Skull Wrap","Monastic Garb","Body Armour","Evasion Rating: 279","Energy Shield: 87","Requires: Level 58, 33 Dex, 33 Int","+56 to Evasion Rating","+18 to maximum Energy Shield","+16 to maximum Life","35% reduced Attribute Requirements","17.5 Life Regeneration per second","+34 to Stun Threshold"},false);
    }
    public static void Export(string path){
        Game.SetProcessDpiAwarenessContext(new IntPtr(-4));
        using(var scene=Check.Sample()){
            var rc=Detect.Find(scene,new Point(1210,864),scene.Height);
            var build=Build.Defaults()[0];
            var item=WornReader.Read(scene,rc,new Model(),build).Result;
            Point origin;
            using(var card=scene.Clone(rc,PixelFormat.Format32bppArgb))
            using(var tint=Legend.Compose(item,card,rc,new Rectangle(Point.Empty,scene.Size),Point.Empty,build,true,out origin))
            using(var frame=new Bitmap(716,540)){
                using(var g=Graphics.FromImage(frame)){
                    g.DrawImageUnscaled(scene,-833,-273);
                    g.DrawImageUnscaled(tint,origin.X-833,origin.Y-273);
                }
                frame.Save(path,ImageFormat.Png);
            }
        }
    }
}
