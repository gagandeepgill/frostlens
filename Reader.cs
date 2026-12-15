using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Windows.Forms;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

enum Hold { None, Alt, Shift, Detail, Inventory, Blocked }
static class Game {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w,out Rectangle rc);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr w,ref Point p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder text,int length);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
#if TEST
    public static bool Mock,ShiftDown,AltDown,InventoryDown,OtherKey,ClickDown;
    public static int Shots;
    public static Bitmap Fixture;
    public static Point Pointer;
#endif
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    // Observe the current down state only. Never claim a key or send input.
    static bool Down(Keys key){
#if TEST
        if(Mock){
            if(key==Keys.Menu)return AltDown;
            if(key==Keys.ShiftKey)return ShiftDown;
            if(key==Keys.I)return InventoryDown;
            if(key==Keys.LButton)return ClickDown;
            return key==Keys.Escape && OtherKey;
        }
#endif
        return GetAsyncKeyState((int)key)<0;
    }
    public static Hold Inspection { get {
        bool alt=Down(Keys.Menu),shift=Down(Keys.ShiftKey),inventory=Down(Keys.I);
        return Classify(alt,shift,inventory,Down(Keys.ControlKey)||Down(Keys.LWin)||Down(Keys.RWin)||
            Down(Keys.Tab)||Down(Keys.F4)||Down(Keys.Escape)||Down(Keys.Space)||
            Down(Keys.Enter)||Down(Keys.PrintScreen));
    }}
    static Hold Classify(bool alt,bool shift,bool inventory,bool blocked){
        if(blocked || (inventory && (alt || shift)))return Hold.Blocked;
        if(alt && (Down(Keys.LButton)||Down(Keys.RButton)||Down(Keys.MButton)))return Hold.Blocked;
        if(alt && shift)return Hold.Detail;
        if(inventory)return Hold.Inventory;
        return alt?Hold.Alt:shift?Hold.Shift:Hold.None;
    }
    public static Point Mouse { get {
#if TEST
        if(Mock)return Pointer;
#endif
        return Cursor.Position;
    }}
    public static bool Active(out Rectangle rect){
#if TEST
        if(Mock){
            rect=Fixture==null?Rectangle.Empty:new Rectangle(Point.Empty,Fixture.Size);
            return rect.Contains(Pointer);
        }
#endif
        rect=Rectangle.Empty;
        var w=GetForegroundWindow();
        var name=new StringBuilder(96);
        GetWindowText(w,name,name.Capacity);
        if(name.ToString()!="Path of Exile 2") return false;
        int pid;
        GetWindowThreadProcessId(w,out pid);
        using(var process=Process.GetProcessById(pid)){
            if(!process.ProcessName.StartsWith("PathOfExile",StringComparison.OrdinalIgnoreCase)) return false;
        }
        Point point=Point.Empty;
        Rectangle client;
        if(!GetClientRect(w,out client)||!ClientToScreen(w,ref point))return false;
        rect=new Rectangle(point,client.Size);
        return rect.Height>=600 && rect.Contains(Cursor.Position) && w==GetForegroundWindow();
    }
    public static Bitmap Take(Rectangle r){
#if TEST
        if(Mock){Shots++;return Fixture.Clone(r,PixelFormat.Format32bppArgb);}
#endif
        var b=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppArgb);
        try{using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size);}
        catch{b.Dispose();throw;}
        return b;
    }
}
class Fragment { public string Text; public Rectangle Box; }
static class Reader {
    static OcrEngine English(){return OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));}
    static readonly OcrEngine engine=English();
    // Each Windows engine accepts only one operation at a time. The panel
    // title can run alongside a single tooltip, even on a cold first press.
    static readonly Lazy<OcrEngine> heading=new Lazy<OcrEngine>(English);
    public static bool Ready{get{return engine!=null;}}
    public static async Task<Fragment[]> Scan(Bitmap input){
        double scale=Math.Min(2.4,1000.0/input.Width);
        using(var b=new Bitmap(input,(int)(input.Width*scale),(int)(input.Height*scale))){return await Recognize(b,scale,engine,135,4).ConfigureAwait(false);}
    }
    public static Task<Fragment[]> Heading(Bitmap b){
        var reader=heading.Value;
        return reader==null?Task.FromResult(new Fragment[0]):Recognize(b,1,reader,175,5);
    }
    static async Task<Fragment[]> Recognize(Bitmap b,double scale,OcrEngine reader,int threshold,int factor){
        int w=b.Width,h=b.Height;
        byte[] pixels=new byte[w*h*4];
        var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}finally{b.UnlockBits(bits);}
        for(int i=0;i<pixels.Length;i+=4){
            int blue=pixels[i],green=pixels[i+1],red=pixels[i+2];
            int v=Math.Max(blue,Math.Max(green,red));
            byte c=(byte)Math.Max(0,Math.Min(255, (threshold-v)*factor));
            pixels[i]=pixels[i+1]=pixels[i+2]=c; pixels[i+3]=255;
        }
        using(var frame=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h)){
            var result=await reader.RecognizeAsync(frame).AsTask().ConfigureAwait(false);
            var text=result.Lines.Select(l=>l.Text).ToArray();
            // Windows OCR can skip the entire leading number when its percent sign touches it.
            // Retry only when a separate, wide last glyph precedes a known percentage phrase.
            var retry=new List<int>();
            for(int i=0;i<text.Length;i++){
                if(!System.Text.RegularExpressions.Regex.IsMatch(text[i],@"(?i)^(increased |reduced |to (?:fire|cold|chaos|lightning|all elemental) resis)"))continue;
                var rect=result.Lines[i].Words[0].BoundingRect;
                int left=(int)rect.Left,lineH=(int)rect.Height;
                int top=Math.Max(0,(int)rect.Top-lineH/4),bottom=Math.Min(h,(int)rect.Bottom+lineH/4);
                if(left<lineH*3||lineH<9)continue;
                int end=left-1;
                while(end>left-lineH && !Ink(pixels,w,end,top,bottom))end--;
                int start=end;
                while(start>left-3*lineH && Ink(pixels,w,start,top,bottom))start--;
                if(end-start<lineH*.67 || end-start>lineH*1.6 || end>=left-1)continue;
                for(int y=top;y<bottom;y++)
                    for(int x=start+1;x<=end;x++)
                        for(int c=0;c<3;c++)pixels[(y*w+x)*4+c]=255;
                retry.Add(i);
            }
            if(retry.Count>0){
                using(var alt=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h)){
                    var again=await reader.RecognizeAsync(alt).AsTask().ConfigureAwait(false);
                    foreach(int i in retry){
                        var origin=result.Lines[i].Words[0].BoundingRect;
                        foreach(var line in again.Lines){
                            if(Math.Abs(line.Words[0].BoundingRect.Top-origin.Top)>origin.Height*.45)continue;
                            var prefix=System.Text.RegularExpressions.Regex.Match(line.Text,@"^([+]?[0-9]{1,3})\s+");
                            if(prefix.Success&&line.Text.Substring(prefix.Length).Equals(text[i],StringComparison.OrdinalIgnoreCase)){
                                text[i]=prefix.Groups[1].Value+"% "+text[i];break;
                            }
                        }
                    }
                }
            }
            var lines=new List<Fragment>();
            for(int n=0;n<text.Length;n++){
                var words=result.Lines[n].Words.Select(q=>q.BoundingRect).ToList();
                if(words.Count==0)continue;
                var box=Rectangle.FromLTRB((int)(words.Min(q=>q.Left)/scale),(int)(words.Min(q=>q.Top)/scale),
                    (int)Math.Ceiling(words.Max(q=>q.Right)/scale),(int)Math.Ceiling(words.Max(q=>q.Bottom)/scale));
                lines.Add(new Fragment{Text=text[n],Box=box});
            }
            return lines.ToArray();
        }
    }
    static bool Ink(byte[] pixels,int w,int x,int y1,int y2){
        for(int y=y1;y<y2;y++)if(pixels[(y*w+x)*4]<150)return true;
        return false;
    }
}
