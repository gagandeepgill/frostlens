// Cloud stand-in for the Windows OCR half of Reader.cs (tools/replay_cloud.sh).
// The inventory heading always reads "Inventory"; every other read finds no text.
using System.Drawing;
using System.Threading.Tasks;
class Fragment { public string Text; public Rectangle Box; }
static class Reader {
    public static bool Ready{get{return true;}}
    public static int TestHits,TestRight;
    public static Task<Fragment[]> Scan(Bitmap input,bool second=false){return Task.FromResult(new Fragment[0]);}
    public static Task<Fragment[]> Advanced(Bitmap input,Stat[] gaps){return Task.FromResult(new Fragment[0]);}
    public static Task<Fragment[]> Heading(Bitmap b){return Task.FromResult(new[]{new Fragment{Text="Inventory",Box=new Rectangle(0,0,b.Width,b.Height)}});}
}
static class BuildInfo{public const string Sha="cloud",Date="replay";public const bool Dirty=true;}
static class CloudReplay{
    [System.STAThread] static int Main(string[] args){
        if(args.Length!=1){System.Console.Error.WriteLine("usage: replay_cloud.sh <folder>");return 2;}
        ReplayChecks.StubbedOcr=true;
        return ReplayChecks.Run(args[0]);
    }
}
