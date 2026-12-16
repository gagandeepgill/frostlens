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
using System.Threading;
using System.Security.Cryptography;

enum Hold { None, Alt, Shift, Detail, Inventory, Blocked }
static class Game {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w,out Rectangle rc);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr w);
    // The game's window as last seen in front, so the PoB helper can close
    // with the game (Lens.KeepPob). One IsWindow call: no capture, no process lookup.
    public static IntPtr Window {get;private set;}
    public static bool Open(IntPtr w){return w!=IntPtr.Zero && IsWindow(w);}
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
    // Alt with a mouse button and no other key: the one blocked chord an Alt
    // read that already took its picture may outlast (Lens.HeldKeys).
    public static bool AltClick {get{
        return Down(Keys.Menu) && !Down(Keys.ShiftKey) && !Down(Keys.I) &&
            (Down(Keys.LButton)||Down(Keys.RButton)||Down(Keys.MButton)) &&
            !(Down(Keys.ControlKey)||Down(Keys.LWin)||Down(Keys.RWin)||Down(Keys.Tab)||Down(Keys.F4)||
              Down(Keys.Escape)||Down(Keys.Space)||Down(Keys.Enter)||Down(Keys.PrintScreen));
    }}
    // Alt, Shift or I is down: a blocked chord that includes a FrostLens key.
    public static bool OwnKey {get{return Down(Keys.Menu)||Down(Keys.ShiftKey)||Down(Keys.I);}}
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
    // The game is its process (PathOfExile*, Steam or standalone) with a title
    // that starts "Path of Exile 2", so a patch suffix doesn't hide it.
    public static bool GameTitle(string title){
        return title!=null && title.StartsWith("Path of Exile 2",StringComparison.Ordinal);
    }
    public static bool GameName(string process){
        return process!=null && process.StartsWith("PathOfExile",StringComparison.OrdinalIgnoreCase);
    }
    static string Title(IntPtr w){
        var name=new StringBuilder(96);
        GetWindowText(w,name,name.Capacity);
        return name.ToString();
    }
    // Look the process up once per foreground window, not on every tick.
    static IntPtr seenWindow;
    static int seenPid;
    static bool seenGame;
    public static int Lookups;
    static bool GameProcess(IntPtr w){
        int pid;
        GetWindowThreadProcessId(w,out pid);
        return GameProcess(w,pid,ProcessName);
    }
    static string ProcessName(int pid){
        using(var process=Process.GetProcessById(pid))return process.ProcessName;
    }
    public static bool GameProcess(IntPtr w,int pid,Func<int,string> name){
        if(w==seenWindow && pid==seenPid && w!=IntPtr.Zero)return seenGame;
        Lookups++;
        bool game=GameName(name(pid));
        seenWindow=w;seenPid=pid;seenGame=game;
        return game;
    }
    public static bool Active(out Rectangle rect){
        bool front;
        return Active(out rect,out front);
    }
    // front: the game is the foreground window, wherever the pointer is.
    public static bool Active(out Rectangle rect,out bool front){
#if TEST
        if(Mock){
            rect=Fixture==null?Rectangle.Empty:new Rectangle(Point.Empty,Fixture.Size);
            front=Fixture!=null;
            return rect.Contains(Pointer);
        }
#endif
        rect=Rectangle.Empty;
        front=false;
        var w=GetForegroundWindow();
        if(!GameTitle(Title(w)) || !GameProcess(w)) return false;
        front=true;
        Window=w;
        Point point=Point.Empty;
        Rectangle client;
        if(!GetClientRect(w,out client)||!ClientToScreen(w,ref point))return false;
        rect=new Rectangle(point,client.Size);
        return rect.Height>=600 && rect.Contains(Cursor.Position) && w==GetForegroundWindow();
    }
    // Windows calls back on this (UI) thread when the foreground window
    // changes. Out of context and skipping our own windows: nothing is
    // loaded into the game, and no key or mouse hook is used. The delegate
    // stays in a field so the collector cannot free it while hooked.
    delegate void WinEventProc(IntPtr hook,uint e,IntPtr w,int obj,int child,uint thread,uint ms);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    const uint ForegroundEvent=3,OutOfContext=0,SkipOwnProcess=2;
    static WinEventProc focusProc;
    static IntPtr focusHook;
    public static bool WatchFocus(Action changed){
#if TEST
        if(Mock)return false;
#endif
        if(focusHook!=IntPtr.Zero)return true;
        focusProc=(hook,e,w,obj,child,thread,ms)=>{if(obj==0)changed();};
        focusHook=SetWinEventHook(ForegroundEvent,ForegroundEvent,IntPtr.Zero,focusProc,0,0,OutOfContext|SkipOwnProcess);
        if(focusHook==IntPtr.Zero)focusProc=null;
        return focusHook!=IntPtr.Zero;
    }
    public static void StopFocus(){
        if(focusHook!=IntPtr.Zero)UnhookWinEvent(focusHook);
        focusHook=IntPtr.Zero;focusProc=null;
    }
    // For the --check-hover trace only: the first check of Active that fails.
    // Names a reason, never the other window's title or process.
    public static string WaitReason(){
#if TEST
        if(Mock)return Fixture==null?"no game window":"pointer outside game";
#endif
        var w=GetForegroundWindow();
        if(w==IntPtr.Zero)return "no foreground window (another desktop, or focus changing)";
        if(!GameTitle(Title(w))){
            // Name the game's own window even if a patch changed its title.
            try{return GameProcess(w)?"game in front, title differs":"other window in front";}
            catch(Exception){return "other window in front";}
        }
        try{
            if(!GameProcess(w))return "window titled Path of Exile 2 from another program";
        }catch(ArgumentException){return "game process ended";}
        catch(InvalidOperationException){return "game process ended";}
        catch(System.ComponentModel.Win32Exception){return "game process unreadable";}
        Point point=Point.Empty;
        Rectangle client;
        if(!GetClientRect(w,out client)||!ClientToScreen(w,ref point))return "game window size unreadable";
        var rect=new Rectangle(point,client.Size);
        if(rect.Height<600)return "game window under 600 px tall ("+client.Width+"x"+client.Height+")";
        if(!rect.Contains(Cursor.Position))return "pointer outside game";
        return "focus changed during the check";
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
    // A Windows OCR engine accepts one operation at a time, including
    // the optional percent retry. A second card can use its own engine.
    sealed class Lane {
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        readonly Lazy<OcrEngine> english=new Lazy<OcrEngine>(English);
        static OcrEngine English(){
            try{return OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));}
            catch(COMException){return null;}
            catch(ArgumentException){return null;}
            catch(InvalidOperationException){return null;}
        }
        public bool Ready{get{return english.Value!=null;}}
        public async Task<Fragment[]> Run(Bitmap b,double scale,int threshold,int factor){
            if(!Ready)return null;
            await gate.WaitAsync().ConfigureAwait(false);
            try{
#if TEST
                if(this==right){
                    Interlocked.Increment(ref TestRight);
                    if(TestFailure)throw new InvalidOperationException("Secondary OCR unavailable");
                }
#endif
                return await Recognize(b,scale,english.Value,threshold,factor).ConfigureAwait(false);
            }catch(COMException){return null;}
            catch(ArgumentException){return null;}
            catch(InvalidOperationException){return null;}
            finally{gate.Release();}
        }
    }
    static readonly Lane main=new Lane(),right=new Lane(),heading=new Lane();
    public static bool Ready{get{return main.Ready;}}

    // Retain only a few local OCR results. Hash the original crop before
    // resizing or applying a threshold. No bitmap, item or verdict is kept.
    const int Limit=4;
    static readonly Dictionary<string,Fragment[]> recent=new Dictionary<string,Fragment[]>();
    static readonly Queue<string> order=new Queue<string>();
    static Fragment[] Copy(Fragment[] lines){
        return lines.Select(row=>new Fragment{Text=row.Text,Box=row.Box}).ToArray();
    }
    static unsafe string Key(Bitmap image,double scale,int threshold,int factor){
        var bounds=new Rectangle(Point.Empty,image.Size);
        var bits=image.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            if(bits.Stride!=4*bounds.Width)return null;
            using(var bytes=new System.IO.UnmanagedMemoryStream((byte*)bits.Scan0,(long)bits.Stride*bounds.Height))
            using(var hash=new SHA256Cng()){
                return bounds.Width+"x"+bounds.Height+":"+BitConverter.DoubleToInt64Bits(scale)+":"+
                    threshold+":"+factor+":"+Convert.ToBase64String(hash.ComputeHash(bytes));
            }
        }catch(CryptographicException){return null;}
        finally{image.UnlockBits(bits);}
    }
#if TEST
    public static int TestHits,TestRight;
    public static volatile ManualResetEventSlim TestHold;
    public static bool TestFailure;
    public static void TestReset(){
        lock(recent){recent.Clear();order.Clear();TestHits=TestRight=0;TestFailure=false;}
    }
    public static int TestCount{get{lock(recent)return recent.Count;}}
#endif
    public static Task<Fragment[]> Scan(Bitmap input,bool second=false){
        return Read(input,Math.Min(2.4,1000.0/input.Width),second?right:main,135,4);
    }
    // The caller owns a private clone of this one card. Raise the OCR threshold
    // only on incomplete rows so faint properties and requirements stay legible.
    public static Task<Fragment[]> Advanced(Bitmap input,Stat[] gaps){
        var bounds=new Rectangle(Point.Empty,input.Size);
        var bits=input.LockBits(bounds,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{
            var line=new byte[input.Width*4];
            for(int y=0;y<input.Height;y++){
                if(!gaps.Any(g=>g.Box.Top-g.Box.Height/4<=y && g.Box.Bottom+g.Box.Height/4>y))continue;
                var address=IntPtr.Add(bits.Scan0,y*bits.Stride);
                Marshal.Copy(address,line,0,line.Length);
                for(int i=0;i<line.Length;i++)if(i%4!=3)line[i]=(byte)Math.Max(0,line[i]-40);
                Marshal.Copy(line,0,address,line.Length);
            }
        }finally{input.UnlockBits(bits);}
        // Long affix text leaves less space for the leading number and range.
        if(gaps.Any(s=>s.Box.Width>input.Width/2))
            return Read(input,Math.Min(1.55,1500.0/input.Width),main,135,4);
        return Scan(input);
    }
    // A second look at a Shift card that gave no item: the wider scale the
    // worn re-read uses. Same pixels, no new capture.
    public static Task<Fragment[]> Again(Bitmap input){
        return Read(input,Math.Min(1.55,1500.0/input.Width),main,135,4);
    }
    public static Task<Fragment[]> Heading(Bitmap b){return Read(b,1,heading,175,5);}
    static async Task<Fragment[]> Read(Bitmap input,double scale,Lane lane,int threshold,int factor){
#if TEST
        // A check that must act while recognition is still running holds it
        // here, before the result cache, and releases it when it is done.
        var hold=TestHold;
        if(hold!=null)await Task.Run(()=>hold.Wait()).ConfigureAwait(false);
#endif
        string key=Key(input,scale,threshold,factor);
        Fragment[] lines;
        if(key!=null)lock(recent){
            if(recent.TryGetValue(key,out lines)){
#if TEST
                TestHits++;
#endif
                return Copy(lines);
            }
        }
        using(var resized=lane==heading?null:new Bitmap(input,(int)(input.Width*scale),(int)(input.Height*scale))){
            var bitmap=resized??input;
            lines=await lane.Run(bitmap,scale,threshold,factor).ConfigureAwait(false);
            if(lines==null && lane==right)lines=await main.Run(bitmap,scale,threshold,factor).ConfigureAwait(false);
        }
        if(lines==null)return new Fragment[0];
        if(key!=null && lines.Length>0 && lines.Length<=64)lock(recent){
            if(!recent.ContainsKey(key)){
                if(order.Count>=Limit)recent.Remove(order.Dequeue());
                recent.Add(key,Copy(lines));
                order.Enqueue(key);
            }
        }
        return lines;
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
            var retry=new Dictionary<int,int>();
            for(int i=0;i<text.Length;i++){
                if(result.Lines[i].Words.Count==0 || !System.Text.RegularExpressions.Regex.IsMatch(text[i],@"(?i)^(increased |reduced |to (?:fire|cold|chaos|lightning|all elemental) resis)"))continue;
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
                retry.Add(i,start);
            }
            if(retry.Count>0){
                using(var alt=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h)){
                    var again=await reader.RecognizeAsync(alt).AsTask().ConfigureAwait(false);
                    foreach(int i in retry.Keys){
                        var origin=result.Lines[i].Words[0].BoundingRect;
                        string recovered=null;
                        foreach(var line in again.Lines){
                            if(line.Words.Count==0 || Math.Abs(line.Words[0].BoundingRect.Top-origin.Top)>origin.Height*.45)continue;
                            // Windows OCR may return the advanced range in a
                            // separate column immediately left of the % glyph.
                            string candidate=RangePrefix(line.Text,text[i]);
                            if(candidate!=null){
                                bool split=candidate==line.Text;
                                if(split && !again.Lines.Any(t=>t.Words.Count>0 && t.Text.Equals(text[i],StringComparison.OrdinalIgnoreCase) &&
                                    Math.Abs(t.Words[0].BoundingRect.Left-origin.Left)<origin.Height*.5 &&
                                    Math.Abs(t.Words[0].BoundingRect.Top-origin.Top)<origin.Height*.45))continue;
                                var edge=line.Words[split?line.Words.Count-1:0].BoundingRect.Right;
                                if(Math.Abs(edge-retry[i])<origin.Height*.5){
                                    if(recovered!=null){recovered=null;break;}
                                    recovered=candidate;
                                }
                                continue;
                            }
                            var prefix=System.Text.RegularExpressions.Regex.Match(line.Text,@"^([+]?[0-9]{1,3})\s+");
                            if(prefix.Success&&line.Text.Substring(prefix.Length).Equals(text[i],StringComparison.OrdinalIgnoreCase)){
                                if(recovered!=null){recovered=null;break;}
                                recovered=prefix.Groups[1].Value;
                            }
                        }
                        if(recovered!=null)text[i]=recovered+"% "+text[i];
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
    internal static string RangePrefix(string text,string label){
        var match=System.Text.RegularExpressions.Regex.Match(text,@"^(\+?([1-9][0-9]{0,2})\(([0-9]{1,3})[-–]([0-9]{1,3})\))(?:\s+(.+))?$");
        if(!match.Success || match.Groups[5].Success && !match.Groups[5].Value.Equals(label,StringComparison.OrdinalIgnoreCase))return null;
        int value=int.Parse(match.Groups[2].Value);
        return int.Parse(match.Groups[3].Value)<=value && value<=int.Parse(match.Groups[4].Value)?match.Groups[1].Value:null;
    }
    static bool Ink(byte[] pixels,int w,int x,int y1,int y2){
        for(int y=y1;y<y2;y++)if(pixels[(y*w+x)*4]<150)return true;
        return false;
    }
}
