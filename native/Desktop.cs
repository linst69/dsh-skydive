using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Skydive {
internal static class Win {
    public delegate bool EnumProc(IntPtr h, IntPtr param);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc handler, IntPtr param);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder title, int size);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, int mode);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool GetClientRect(IntPtr h, out Box rect);
    [DllImport("user32")] public static extern bool ClientToScreen(IntPtr h, ref Point pt);
    [DllImport("user32")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32")] public static extern bool SetCursorPos(int x,int y);
    [DllImport("user32")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] public static extern uint SendInput(uint n,Input[] inputs,int size);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32")] public static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr mode);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32",EntryPoint="GetWindowLongW")] public static extern int GetStyle(IntPtr h,int i);
    [DllImport("user32",EntryPoint="SetWindowLongW")] public static extern int SetStyle(IntPtr h,int i,int value);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [StructLayout(LayoutKind.Sequential)] public struct Box { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Explicit,Size=40)]
    public struct Input {
        [FieldOffset(0)] public int Kind;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(10)] public ushort Code;
        [FieldOffset(12)] public int KeyFlags;
        [FieldOffset(16)] public int Wheel;
        [FieldOffset(20)] public int MouseFlags;
    }
    public static string Title(IntPtr h) {
        var b=new StringBuilder(240);
        GetWindowText(h,b,b.Capacity);
        return b.ToString().Trim();
    }
    public static void Check(bool ok,string why) { if(!ok) throw new InvalidOperationException(why); }
    public static void Send(params Input[] inputs) {
        Check(SendInput((uint)inputs.Length, inputs,40)==inputs.Length,"系统拒绝了输入，请检查权限或切换目标。");
    }
    public static Input Key(int key,bool up) {
        return new Input {Kind=1,Key=(ushort)key,KeyFlags=(up?2:0)|((key>=33 && key<=40)||key==46?1:0)};
    }
    public static Input Mouse(int flags,int delta=0) {return new Input {MouseFlags=flags,Wheel=delta};}
    public static void Chord(int modifier,int key) {
        if(modifier==0) Send(Key(key,false),Key(key,true));
        else Send(Key(modifier,false),Key(key,false),Key(key,true),Key(modifier,true));
    }
    public static bool Held(int vk) {return GetAsyncKeyState(vk)<0;}
    public static void Released() {
        foreach(int k in new int[]{1,2,16,17,18,91,92})
            Check(!Held(k),"请松开鼠标和修饰键，再试一次。");
    }
}

internal class Target {
    public IntPtr H;
    public uint Pid,Thread;
    public string Title;
    public override string ToString() {return Title;}
    public static List<Target> List() {
        var list=new List<Target>();
        int own=Process.GetCurrentProcess().Id;
        Win.EnumWindows(delegate(IntPtr h,IntPtr ignored){
            uint pid; int cloak;
            uint thread=Win.GetWindowThreadProcessId(h,out pid);
            if(pid==own || !Win.IsWindowVisible(h) || !Win.IsWindowEnabled(h) ||
               (Win.GetStyle(h,-20)&0x80)!=0 || (Win.DwmGetWindowAttribute(h,14,out cloak,4)==0 && cloak!=0)) return true;
            string title=Win.Title(h);
            if(title.Length!=0 && title!="Program Manager") list.Add(new Target{H=h,Title=title,Pid=pid,Thread=thread});
            return true;
        },IntPtr.Zero);
        return list;
    }
    public void Check() {
        uint pid;
        Win.Check(Win.GetWindowThreadProcessId(H,out pid)==Thread && pid==Pid && Win.IsWindowVisible(H),"所选窗口已关闭，请重新开始。");
        Win.Check(!Win.IsIconic(H) && Win.IsWindowEnabled(H),"目标已最小化或正在等待弹窗，请先手动处理。");
    }
    public Rectangle Client() {
        Check();
        Win.Box r; Point p=new Point();
        Win.Check(Win.GetClientRect(H,out r) && Win.ClientToScreen(H,ref p),"无法确定目标窗口区域。");
        Win.Check(r.Right>=16 && r.Bottom>=16 && (long)r.Right*r.Bottom<=40000000,"窗口过大或过小，请调整大小。");
        return new Rectangle(p.X,p.Y,r.Right,r.Bottom);
    }
    public void Focus() {
        if(Win.IsIconic(H)) Win.ShowWindowAsync(H,9);
        Win.SetForegroundWindow(H);
    }
    public void Verify(Point p) {
        Check();
        Win.Check(Win.GetForegroundWindow()==H,"前台窗口已切换，本次输入取消。");
        Win.Check(Win.GetAncestor(Win.WindowFromPoint(p),2)==H,"目标位置被其他窗口遮挡或超出屏幕。");
    }
    public void CheckPointer(Point p) {
        Point current;
        Win.Check(Win.GetCursorPos(out current) && current==p,"检测到鼠标已移动，取消当前动作。");
        Verify(p);
    }
}

internal sealed class Frame {
    public readonly Target App;
    public readonly Rectangle Area;
    public readonly int W,H;
    public readonly List<Map> Elements=new List<Map>();
    readonly List<AutomationElement> refs=new List<AutomationElement>();
    readonly List<Rectangle> rects=new List<Rectangle>();
    int visited;
    Stopwatch timer=new Stopwatch();
    public Frame(Target t) {
        App=t; Area=t.Client();
        double scale=Math.Min(1.0,1440.0/Math.Max(Area.Width,Area.Height));
        W=(int)Math.Round(Area.Width*scale); H=(int)Math.Round(Area.Height*scale);
    }
    public Point Pixel(int x,int y) {
        Win.Check(x>=0 && y>=0 && x<W && y<H,"坐标超出当前图像。");
        return new Point(Area.Left+(int)((x+.5)*Area.Width/W),Area.Top+(int)((y+.5)*Area.Height/H));
    }
    public void VerifyFrame() {Win.Check(App.Client()==Area,"窗口位置或尺寸已改变，请重新观察。");}
    static string Short(string value) {
        return String.IsNullOrEmpty(value)?"":value.Substring(0,Math.Min(value.Length,96));
    }
    static Rectangle Rect(AutomationElement e) {
        var r=e.Current.BoundingRectangle;
        return r.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB((int)r.Left,(int)r.Top,(int)r.Right,(int)r.Bottom);
    }
    void Walk(AutomationElement parent,int depth) {
        if(depth>=18 || timer.ElapsedMilliseconds>2600) return;
        var walker=TreeWalker.ControlViewWalker;
        var el=walker.GetFirstChild(parent);
        while(el!=null && visited++<420 && Elements.Count<125 && timer.ElapsedMilliseconds<=2600) {
            try {
                var c=el.Current;
                if(!c.IsPassword && !c.IsOffscreen) {
                    Rectangle r=Rectangle.Intersect(Rect(el),Area);
                    string role=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                    string text=Short(c.Name);
                    if(r.Width>0 && r.Height>0 && (text.Length>0 || (role!="Pane" && role!="Group" && role!="Custom"))) {
                        var item=new Map{{"id",Elements.Count+1},{"role",role},{"name",text},
                          {"x",(int)(((r.Left-Area.Left)+r.Width*.5)*W/Area.Width)},
                          {"y",(int)(((r.Top-Area.Top)+r.Height*.5)*H/Area.Height)}};
                        if(c.HasKeyboardFocus) item["focused"]=true;
                        if(!c.IsEnabled) item["disabled"]=true;
                        Elements.Add(item); refs.Add(el); rects.Add(r);
                    }
                    Walk(el,depth+1);
                }
            } catch (ElementNotAvailableException) {} catch (InvalidOperationException) {} catch (COMException) {}
            el=walker.GetNextSibling(el);
        }
    }
    string Capture() {
        // PrintWindow draws into a DC in the target process's own DPI space.
        Win.Box bounds;
        var old=Win.SetThreadDpiAwarenessContext(Win.GetWindowDpiAwarenessContext(App.H));
        try {Win.Check(Win.GetClientRect(App.H,out bounds),"无法读取窗口尺寸。");}
        finally {if(old!=IntPtr.Zero) Win.SetThreadDpiAwarenessContext(old);}
        Win.Check(bounds.Right>0 && bounds.Bottom>0 && (long)bounds.Right*bounds.Bottom<=40000000,"截图尺寸超出范围。");
        using(var original=new Bitmap(bounds.Right,bounds.Bottom,PixelFormat.Format24bppRgb)) {
            using(var g=Graphics.FromImage(original)) {
                var hdc=g.GetHdc();
                try {Win.Check(Win.PrintWindow(App.H,hdc,3),"应用不支持捕获窗口。");}
                finally {g.ReleaseHdc(hdc);}
            }
            using(var scaled=new Bitmap(original,W,H))
            using(var mem=new MemoryStream()) {
                scaled.Save(mem,ImageFormat.Jpeg);
                return Convert.ToBase64String(mem.ToArray());
            }
        }
    }
    public Map Look(bool images) {
        var data=new Map{{"title",Win.Title(App.H)},{"width",W},{"height",H},{"elements",Elements}};
        timer.Start();
        try { Walk(AutomationElement.FromHandle(App.H),0); }
        catch(Exception) {data["note"]="部分控件不可访问。";}
        if(visited>=420 || Elements.Count>=125 || timer.ElapsedMilliseconds>2600) data["partial"]=true;
        if(images) {
            try {data["jpeg"]=Capture();}
            catch (Exception) {data["captureNote"]="截图不可用，请根据控件定位。";}
        }
        VerifyFrame();
        return data;
    }
    public static int Num(Map a,string key) {return Convert.ToInt32(a[key]);}
    public Rectangle Position(Map a) {
        VerifyFrame();
        if(!a.ContainsKey("element")) {
            Point p=Pixel(Num(a,"x"),Num(a,"y"));
            return new Rectangle(p.X-17,p.Y-17,35,35);
        }
        int i=Num(a,"element")-1;
        Win.Check(i>=0 && i<refs.Count,"未知控件。");
        var e=refs[i];
        Win.Check(!e.Current.IsPassword && !e.Current.IsOffscreen && Rectangle.Intersect(Rect(e),Area)==rects[i]
            && Short(e.Current.Name)==(string)Elements[i]["name"],"控件已改变，请重新观察。");
        return rects[i];
    }
    public static Point Center(Rectangle r) {return new Point(r.Left+r.Width/2,r.Top+r.Height/2);}
    public string Describe(Map a) {
        string op=(string)a["action"];
        if(op=="type") return "向当前焦点输入　“"+a["text"]+"”";
        if(op=="key") return "向当前焦点发送按键　"+a["key"];
        string where=a.ContainsKey("element")?"控件 #"+a["element"]+"　"+Elements[Num(a,"element")-1]["name"]:"("+a["x"]+", "+a["y"]+")";
        if(op=="scroll") return "在 "+where+(Num(a,"steps")>0?" 向上":" 向下")+"滚动 "+Math.Abs(Num(a,"steps"))+" 格";
        if(op=="drag") return "从 "+where+" 拖动到 ("+a["endX"]+", "+a["endY"]+")";
        return (op=="click"?"单击":op=="double"?"双击":"右击")+"　"+where;
    }
    static readonly Dictionary<string,int> Keys=new Dictionary<string,int>{
        {"Enter",13},{"Tab",9},{"Esc",27},{"Space",32},{"Backspace",8},{"Delete",46},{"Left",37},{"Right",39},
        {"Up",38},{"Down",40},{"Home",36},{"End",35},{"PageUp",33},{"PageDown",34},{"Ctrl+A",65},{"Ctrl+Z",90},
        {"Ctrl+F",70},{"Ctrl+S",83},{"Shift+Tab",9}
    };
    void Typing(Map a,Func<bool> stopped) {
        var focus=AutomationElement.FocusedElement;
        Win.Check(focus!=null && focus.Current.ProcessId==App.Pid && !focus.Current.IsPassword,"无法确认焦点安全，请手动输入。");
        if(a.ContainsKey("key")) {
            string key=(string)a["key"];
            Win.Check(!stopped() && Win.GetForegroundWindow()==App.H,"焦点已改变。");
            Win.Chord(key.StartsWith("Ctrl+")?17:key.StartsWith("Shift+")?16:0,Keys[key]);
        } else {
            var text=(string)a["text"];
            Win.Check(text.Length>0 && text.Length<=500,"输入长度无效。");
            foreach(char c in text) {
                Win.Check(!stopped() && !Char.IsControl(c) && Win.GetForegroundWindow()==App.H,"输入已中止。");
                Win.Send(new Win.Input{Kind=1,Code=c,KeyFlags=4},new Win.Input{Kind=1,Code=c,KeyFlags=6});
            }
        }
    }
    public void Act(Map a,Func<bool> stopped) {
        VerifyFrame();
        Win.Released();
        Win.Check(!stopped() && Win.GetForegroundWindow()==App.H,"目标不在前台，已取消输入。");
        string op=(string)a["action"];
        if(op=="type" || op=="key") {Typing(a,stopped);return;}
        Point pt=Center(Position(a));
        App.Verify(pt);
        Win.Check(Win.SetCursorPos(pt.X,pt.Y),"无法移动鼠标。");
        System.Threading.Thread.Sleep(60);
        App.CheckPointer(pt);
        Win.Check(!stopped(),"已停止。");
        Win.Released();
        if(op=="click" || op=="double") {
            Win.Send(Win.Mouse(2),Win.Mouse(4));
            if(op=="double") {
                System.Threading.Thread.Sleep(55); App.CheckPointer(pt);
                Win.Check(!stopped(),"已停止。"); Win.Send(Win.Mouse(2),Win.Mouse(4));
            }
        }
        else if(op=="right") Win.Send(Win.Mouse(8),Win.Mouse(16));
        else if(op=="scroll") Win.Send(Win.Mouse(0x800,120*Num(a,"steps")));
        else if(op=="drag") {
            var q=Pixel(Num(a,"endX"),Num(a,"endY"));
            App.Verify(q);
            Win.Send(Win.Mouse(2));
            try {
                for(int i=1;i<=24;i++) {
                    var p=new Point(pt.X+(q.X-pt.X)*i/24,pt.Y+(q.Y-pt.Y)*i/24);
                    App.Verify(p);
                    Win.Check(!stopped() && Win.SetCursorPos(p.X,p.Y),"拖动中止。");
                    System.Threading.Thread.Sleep(12);
                }
            } finally {Win.Send(Win.Mouse(4));}
        } else throw new InvalidOperationException("未知动作。");
    }
}
}
