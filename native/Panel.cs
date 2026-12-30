using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Map = System.Collections.Generic.Dictionary<string,object>;
using Box = System.Drawing.Rectangle;

namespace Skydive {
internal sealed class Panel {
    readonly Window win;
    readonly JavaScriptSerializer json = new JavaScriptSerializer{MaxJsonLength=12000000};
    readonly StreamWriter writer;
    readonly ComboBox targets;
    readonly TextBox input;
    readonly TextBlock status;
    Window overlay;
    Target target;
    Frame frame;
    bool active, control, images, busy, hotkey;
    volatile bool stopped;
    IntPtr handle;
    TaskCompletionSource<bool> approval;
    public Panel(StreamWriter stdout) {
        writer=stdout;
        using(Stream file=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
            win=(Window)XamlReader.Load(file);
        targets=Find<ComboBox>("Targets");input=Find<TextBox>("TaskText");status=Find<TextBlock>("Status");
        var area=SystemParameters.WorkArea;
        win.Left=Math.Max(area.Left,area.Right-win.Width-20);
        win.Top=area.Top+Math.Max(0,Math.Min(60,area.Height-520));
        Find<DockPanel>("Header").MouseLeftButtonDown+=(s,e)=>{ if(e.ButtonState==MouseButtonState.Pressed) win.DragMove(); };
        Button("Close").Click+=(s,e)=>Stop();
        Button("Stop").Click+=(s,e)=>Stop();
        Button("Refresh").Click+=(s,e)=>Refresh();
        Button("Submit").Click+=(s,e)=>Submit();
        Button("Speak").Click+=async (s,e)=>{
            try {
                win.Activate(); input.Focus(); Keyboard.Focus(input);
                input.CaretIndex=input.Text.Length;
                await Task.Delay(170);
                if(stopped || !input.IsKeyboardFocused || Win.GetForegroundWindow()!=handle) return;
                Win.Released();
                Win.Chord(91,72);
                Notify("Windows 语音键入已请求。若未启动，请在输入框按 Win + H，检查麦克风和语音设置。");
            } catch (Exception ex) {Notify(ex.Message);}
        };
        Button("Allow").Click+=(s,e)=>{if(approval!=null) approval.TrySetResult(true);};
        Button("Deny").Click+=(s,e)=>{if(approval!=null) approval.TrySetResult(false);};
        input.TextChanged+=(s,e)=>Show("Hint",input.Text.Length==0);
        win.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.F8) {e.Handled=true;Stop();}
            if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && approval==null) {
                e.Handled=true;Submit();
            }
        };
        win.SourceInitialized+=(s,e)=>{
            handle=new WindowInteropHelper(win).Handle;
            HwndSource.FromHwnd(handle).AddHook(Hook);
            hotkey=Win.RegisterHotKey(handle,421,0x4000,0x77);
            if(!hotkey) Find<TextBlock>("Foot").Text="F8 已被占用，请点停止或 ×";
        };
        win.Closed+=(s,e)=>{
            if(!stopped) Emit(new { @event="stop" });
            stopped=true;
            if(hotkey) Win.UnregisterHotKey(handle,421);
            ClearMark();
            Application.Current.Shutdown();
        };
    }
    IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x312 && w.ToInt32()==421) {handled=true;Stop();}
        return IntPtr.Zero;
    }
    T Find<T>(string id) where T:FrameworkElement {return (T)win.FindName(id);}
    Button Button(string id){return Find<Button>(id);}
    void Show(string id,bool yes){Find<FrameworkElement>(id).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
    void Notify(string message) {
        Find<TextBlock>("Error").Text=message;Show("Error",!String.IsNullOrEmpty(message));
    }
    void Emit(object packet) {
        try { writer.WriteLine(json.Serialize(packet)); writer.Flush(); }
        catch(IOException) {Application.Current.Shutdown();}
    }
    void Stop(){
        if(stopped) return;
        stopped=true;
        if(approval!=null) approval.TrySetResult(false);
        Emit(new {@event="stop"});
        win.Close();
    }
    void Refresh(){
        var old=targets.SelectedItem as Target;
        var choices=Target.List();
        targets.ItemsSource=choices;
        targets.SelectedItem=old==null?null:choices.Find(x=>x.H==old.H);
        if(targets.SelectedIndex==-1 && choices.Count>0) targets.SelectedIndex=0;
        Notify(choices.Count==0?"请打开目标窗口后点击刷新。":"");
    }
    void Submit(){
        if(stopped || approval!=null || !Button("Submit").IsEnabled) return;
        string text=input.Text.Trim();
        if(text.Length==0) {Notify("请输入任务，或点击语音输入。");input.Focus();return;}
        Notify("");
        if(active) {
            Emit(new {@event="steer",text});input.Clear();status.Text="已补充要求，等待模型响应…";return;
        }
        target=targets.SelectedItem as Target;
        if(target==null) {Notify("请先选择窗口。");return;}
        try {
            target.Focus();
            control=Find<RadioButton>("Control").IsChecked==true;
            images=Find<CheckBox>("Images").IsChecked==true;
            Button("Submit").IsEnabled=false;
            Emit(new {@event="start",text,control,images});
        } catch (Exception ex) {Notify(ex.Message);}
    }
    void Started(){
        active=true;input.Clear();input.Height=42;
        Button("Submit").Content="补充要求";Button("Submit").IsEnabled=true;
        Find<TextBlock>("Badge").Text=control?"逐步确认":"观察和标注";
        Find<TextBlock>("Hint").Text="补充要求或纠正上一步…";
        Show("Setup",false);Show("Status",true);Show("Stop",true);
        status.Text="等待模型响应…";
        if(hotkey) Find<TextBlock>("Foot").Text="F8 随时停止"+(images?"    ·    已允许截图":"    ·    仅控件");
        var title=new TextBlock {Text=target.Title,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=338,
            FontSize=12,Foreground=Brushes.SlateGray,Margin=new Thickness(0,6,0,0)};
        ((StackPanel)status.Parent).Children.Insert(1,title);
        win.UpdateLayout();
    }
    void ClearMark() { if(overlay!=null) {overlay.Close();overlay=null;} }
    void Mark(Box r,string label,int duration) {
        ClearMark();
        int w=Math.Max(36,r.Width+8),h=Math.Max(36,r.Height+8);
        int cx=r.Left+r.Width/2,cy=r.Top+r.Height/2;
        int left=cx-w/2,top=cy-h/2;
        int totalWidth=Math.Max(310,w+14);
        int fullLeft=Math.Max(frame.Area.Left,Math.Min(left-7,frame.Area.Right-totalWidth));
        fullLeft=Math.Min(left-7,Math.Max(fullLeft,frame.Area.Left));
        bool above=top-frame.Area.Top>65;
        int fullTop=top-(above?65:6);
        var screen=new Canvas {IsHitTestVisible=false};
        var blue=new SolidColorBrush(Color.FromRgb(32,91,245));
        var highlight=new Border {BorderBrush=blue,BorderThickness=new Thickness(3),CornerRadius=new CornerRadius(10),
            Background=new SolidColorBrush(Color.FromArgb(30,60,128,255)),Width=w,Height=h};
        var badge=new Border {Background=blue,CornerRadius=new CornerRadius(9),Padding=new Thickness(10,5,10,5),
            Child=new TextBlock {Text=label,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.White,
                FontSize=13,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,MaxWidth=278}};
        screen.Children.Add(highlight);screen.Children.Add(badge);
        Canvas.SetLeft(highlight,left-fullLeft);Canvas.SetTop(highlight,top-fullTop);
        badge.Measure(new Size(300,60));
        Canvas.SetLeft(badge,Math.Max(0,Math.Min(totalWidth-badge.DesiredSize.Width,cx-fullLeft-badge.DesiredSize.Width/2)));
        Canvas.SetTop(badge,above?Math.Max(0,58-badge.DesiredSize.Height):h+12);
        var popup=new Window {ShowActivated=false,Focusable=false,Topmost=true,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
            AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,Background=Brushes.Transparent,Content=screen,
            Left=fullLeft,Top=fullTop,Width=totalWidth,Height=h+82,IsHitTestVisible=false};
        overlay=popup;
        popup.SourceInitialized+=(s,e)=>{
            var hwnd=new WindowInteropHelper(popup).Handle;
            Win.SetStyle(hwnd,-20,Win.GetStyle(hwnd,-20)|0x20|0x80|0x08000000);
        };
        popup.Show();
        var ptr=new WindowInteropHelper(popup).Handle;
        Win.SetWindowPos(ptr,new IntPtr(-1),fullLeft,fullTop,totalWidth,h+82,0x10);
        var tr=PresentationSource.FromVisual(popup).CompositionTarget.TransformFromDevice;
        screen.LayoutTransform=new ScaleTransform(tr.M11,tr.M22);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(180)};
        timer.Tick+=(s,e)=>{
            if(overlay!=popup) {timer.Stop();return;}
            try {frame.VerifyFrame(); if(watch.ElapsedMilliseconds<duration) return;} catch {}
            ClearMark();timer.Stop();
        };
        timer.Start();
    }
    async Task<bool> Confirm(Map args) {
        var decision=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        approval=decision;
        status.Text="等待你的确认";
        Find<TextBlock>("Details").Text=Win.Title(target.H)+"\n"+frame.Describe(args);
        Show("Editor",false);Show("Confirm",true);
        if(args.ContainsKey("element") || args.ContainsKey("x")) {
            var rect=await Task.Run(()=>frame.Position(args));
            Mark(rect,"待确认的位置",80000);
        }
        win.UpdateLayout();
        var wa=SystemParameters.WorkArea;
        if(win.Top+win.ActualHeight>wa.Bottom)win.Top=Math.Max(wa.Top,wa.Bottom-win.ActualHeight);
        var winner=await Task.WhenAny(decision.Task,Task.Delay(80000));
        return winner==decision.Task && decision.Task.Result;
    }
    async Task<object> Operation(string op,Map args) {
        Win.Check(active && !busy,"本次任务未开始或尚有其他操作。");
        busy=true;
        try {
            if(op=="look"){
                status.Text=images?"正在读取窗口与截图…":"正在读取窗口控件…";
                ClearMark();
                frame=new Frame(target);
                Map info=await Task.Run(()=>frame.Look(images));
                status.Text="已读取 "+frame.Elements.Count+" 个控件，等待模型响应…";
                return info;
            }
            Win.Check(frame!=null,"请先观察窗口。");
            if(op=="mark"){
                var r=await Task.Run(()=>frame.Position(args));
                status.Text=(string)args["label"];
                Mark(r,status.Text,9000);
            } else if(op=="act" && control){
                bool confirmed;
                try {confirmed=await Confirm(args);}
                finally {approval=null;ClearMark();Show("Confirm",false);Show("Editor",true);}
                if(!confirmed || stopped) {
                    status.Text="已拒绝动作";
                    throw new InvalidOperationException("用户拒绝或确认超时。请停止操作。");
                }
                status.Text="执行已确认的动作…";
                target.Focus();
                win.Hide();
                try {
                    await Task.Delay(200);
                    await Task.Run(()=>frame.Act(args,()=>stopped || Win.Held(0x77)));
                    await Task.Delay(160);
                } finally {
                    frame=null;
                    if(!stopped) {win.ShowActivated=false;win.Show();}
                }
                status.Text="等待核对结果…";
            } else throw new InvalidOperationException("未授权的请求。");
            return new {ok=true};
        } finally {busy=false;}
    }
    async void Handle(string line) {
        int id=0;
        try {
            var packet=json.Deserialize<Map>(line);
            string op=(string)packet["op"];
            if(op=="done") {
                active=false;
                Show("Editor",false);
                Button("Stop").Content="关闭";
                Find<TextBlock>("Badge").Text="本轮已结束";
                for(int i=0;i<90 && !stopped && overlay!=null;i++) await Task.Delay(100);
                if(!stopped) {stopped=true;win.Close();}
                return;
            }
            if(op=="close") {stopped=true;win.Close();return;}
            if(op=="show") {win.Show();win.Activate();return;}
            if(op=="started") {Started();return;}
            if(op=="error") {Notify((string)packet["message"]);Button("Submit").IsEnabled=true;return;}
            id=(int)packet["id"];
            var args=(Map)packet["args"];
            if(op=="open") {
                Refresh(); input.Text=(string)args["text"]; input.CaretIndex=input.Text.Length;
                win.Show();win.Activate();input.Focus();
                Emit(new {id,result=new {ready=true,hotkey}});
                return;
            }
            var result=await Operation(op,args);
            Emit(new {id,result});
        } catch (Exception ex) {
            Notify(ex.Message);
            Emit(new {id,error=ex.Message});
        }
    }
    public void Run() {
        var dispatcher=win.Dispatcher;
        Task.Run(()=>{
            using(var reader=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null) {
                    string copy=line;
                    dispatcher.BeginInvoke(new Action(()=>Handle(copy)));
                }
            }
            dispatcher.BeginInvoke(new Action(()=>Application.Current.Shutdown()));
        });
    }
    [STAThread] public static void Main(){
        try {
            Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.DispatcherUnhandledException+=(s,e)=>{app.Shutdown(1);};
            var p=new Panel(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)));
            p.Run();app.Run();
        } catch(Exception e) {
            try {
                var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false));
                writer.WriteLine(new JavaScriptSerializer().Serialize(new {id=1,error=e.GetBaseException().Message})); writer.Flush();
            } catch {}
        }
    }
}
}
