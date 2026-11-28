using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Thermal {
    internal static Type Engine;
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly Dictionary<string,FieldInfo> Fields = new Dictionary<string,FieldInfo>();
    internal static T Read<T>(string name) {
        FieldInfo field;
        if (!Fields.TryGetValue(name,out field)) Fields.Add(name,field=Engine.GetField(name,Flags));
        return (T)field.GetValue(null);
    }
    internal static object Call(string name, params object[] args) {
        return Engine.GetMethod(name,Flags).Invoke(null,args);
    }
    internal static Color Ink=Color.FromArgb(13,15,18), Card=Color.FromArgb(25,28,31),
        Edge=Color.FromArgb(54,60,66), Green=Color.FromArgb(89,244,98);
    internal static readonly string[] Names={"CPU","GPU","Fan command"};
    internal static readonly Color[] Colors={Color.FromArgb(255,185,65),Color.FromArgb(215,151,250),Color.FromArgb(100,241,167)};
    internal static readonly Image[] Icons={Asset("cpu"),Asset("gpu"),Asset("fan")};
    static Image Asset(string name) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png"))
        using(var image=Image.FromStream(stream)) return new Bitmap(image);
    }
    internal static Label Label(string text,float size,Color color) {
        return new Label { Text=text, Font=new Font("Segoe UI",size), ForeColor=color, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
    }
    static Form installed;
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    internal static void Install() {
        var f=Read<Form>("dash");
        if(f==null || f.IsDisposed || installed==f) return;
        var root=(TableLayoutPanel)f.Controls[0];
        var host=root.GetControlFromPosition(0,1);
        Control page=Read<Control>("coolingHistory");
        while(page!=null && page.Parent!=host) page=page.Parent;
        if(page==null) return;
        installed=f;
        root.SuspendLayout();
        int dark=1;
        DwmSetWindowAttribute(f.Handle,20,ref dark,4);
        root.Padding=Padding.Empty;
        host.Margin=Padding.Empty;
        var header=(TableLayoutPanel)root.GetControlFromPosition(0,0);
        root.Controls.Remove(header);
        var shell=new ShellBar(f,header);
        root.Controls.Add(shell,0,0);
        root.RowStyles[0].SizeType=SizeType.Absolute;
        Action scaleHeader=delegate{root.RowStyles[0].Height=Math.Max(44,Math.Min(62,f.ClientSize.Width*.039f));};
        scaleHeader();f.Resize+=delegate{scaleHeader();};
        f.Disposed+=delegate{header.Dispose();};
        page.Padding=Padding.Empty;
        page.AutoSize=false;
        foreach(Control c in page.Controls) c.Hide();
        ((ScrollableControl)page).AutoScroll=false;
        page.Controls.Add(new Cooling {Dock=DockStyle.Fill});
        page.Controls[page.Controls.Count-1].BringToFront();
        Control lightingPage=Read<Control>("lightingGallery");
        while(lightingPage!=null && lightingPage.Parent!=host) lightingPage=lightingPage.Parent;
        if(lightingPage!=null){
            lightingPage.Padding=Padding.Empty;
            foreach(Control child in lightingPage.Controls) child.Hide();
            ((ScrollableControl)lightingPage).AutoScroll=false;
            var editor=new LightPage {Dock=DockStyle.Fill};
            f.FormClosing+=delegate{editor.FlushBrightness();};
            lightingPage.Controls.Add(editor);
            editor.BringToFront();
        }
        root.ResumeLayout(true);
    }
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    static void PrepareDashboardActivation(){
        using(var current=System.Diagnostics.Process.GetCurrentProcess()){
            foreach(var other in System.Diagnostics.Process.GetProcessesByName(current.ProcessName)){
                using(other){
                    if(other.Id==current.Id||other.SessionId!=current.SessionId)continue;
                    try{
                        if(!String.Equals(current.MainModule.FileName,other.MainModule.FileName,StringComparison.OrdinalIgnoreCase))continue;
                        AllowSetForegroundWindow(other.Id);
                        var hwnd=other.MainWindowHandle;
                        if(hwnd!=IntPtr.Zero){if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);SetForegroundWindow(hwnd);}
                    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
            }
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            if(Array.IndexOf(args,"--open")>=0)PrepareDashboardActivation();
            var a=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RazerPadFan.ControllerEngine.exe"));
            Engine=a.GetType("RazerPadFan.Program",true);
            if(!SystemInformation.HighContrast) {
                string[] keys={"GraphiteBackground","GraphitePanel","GraphiteBorder","GraphiteAccent","SurfaceEdge","PrimaryButtonFill","WorkspaceText","WorkspaceMuted"};
                Color[] colors={Ink,Card,Edge,Green,Edge,Color.FromArgb(33,59,39),Color.WhiteSmoke,Color.Silver};
                for(int i=0;i<keys.Length;i++) Engine.GetField(keys[i],Flags).SetValue(null,colors[i]);
            }
            Application.Idle+=delegate { Install(); };
            a.EntryPoint.Invoke(null,new object[]{args});
            return 0;
        } catch(Exception e) { MessageBox.Show(e.GetBaseException().Message,"RazerPad Control"); return 1; }
    }
}

internal sealed class HeaderTab : Button {
    internal bool Active;
    public HeaderTab(string name,Image icon){
        Text=name;Image=icon;Dock=DockStyle.Fill;Margin=Padding.Empty;
        BackColor=Thermal.Ink;Font=new Font("Segoe UI Semibold",11);Cursor=Cursors.Hand;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Thermal.Ink);
        int tw=TextRenderer.MeasureText(Text,Font).Width;int iconWidth=Width>=tw+36?26:0;int x=(Width-tw-iconWidth)/2;
        if(Image!=null && iconWidth>0)g.DrawImage(Image,x,(Height-22)/2,22,22);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(x+iconWidth,0,tw+4,Height),Active?Thermal.Green:Color.Silver,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        if(Active)using(var b=new SolidBrush(Thermal.Green))g.FillRectangle(b,8,Height-3,Width-16,3);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-6));
    }
}

internal sealed class ActionButton : Button {
    internal bool Selected, Primary; internal int EditorIcon;
    internal ContentAlignment Alignment=ContentAlignment.MiddleCenter;
    bool hover;
    public ActionButton(string title) {
        Text=title; Cursor=Cursors.Hand; Font=new Font("Segoe UI",10);
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        int w=Width-2,h=Height-2,d=Math.Min(14,Math.Min(w,h));
        if(d<2)return;
        using(var p=new GraphicsPath()){
            p.AddArc(1,1,d,d,180,90);p.AddArc(w-d,1,d,d,270,90);p.AddArc(w-d,h-d,d,d,0,90);p.AddArc(1,h-d,d,d,90,90);p.CloseFigure();
            Color fill=Primary && Enabled ? Thermal.Green : Selected ? Color.FromArgb(24,52,31) : hover && Enabled ? Color.FromArgb(39,44,47) : Thermal.Card;
            if(EditorIcon!=0){using(var brush=new LinearGradientBrush(ClientRectangle,hover?Color.FromArgb(63,68,76):Color.FromArgb(52,56,63),Color.FromArgb(40,44,50),90f))g.FillPath(brush,p);}else using(var brush=new SolidBrush(fill))g.FillPath(brush,p);
            using(var pen=new Pen(Selected||Focused ? Thermal.Green : Thermal.Edge)) g.DrawPath(pen,p);
        }
        var rect=ClientRectangle;rect.Inflate(Alignment==ContentAlignment.MiddleCenter?-4:-14,0);
        if(EditorIcon!=0){
            int tw=TextRenderer.MeasureText(Text,Font).Width,sz=Math.Max(12,Height/3),x=(Width-tw-sz-7)/2,y=(Height-sz)/2;
            using(var pen=new Pen(Enabled?Color.WhiteSmoke:Color.Gray,1.5f)){
                if(EditorIcon==1){g.DrawLine(pen,x,y+sz/2,x+sz,y+sz/2);g.DrawLine(pen,x+sz/2,y,x+sz/2,y+sz);}
                else{g.DrawLine(pen,x,y+2,x+sz,y+2);g.DrawLine(pen,x+sz/3,y,x+2*sz/3,y);g.DrawRectangle(pen,x+2,y+4,sz-4,sz-5);g.DrawLine(pen,x+sz/2,y+6,x+sz/2,y+sz-3);}
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(x+sz+7,0,tw+2,Height),Enabled?Color.WhiteSmoke:Color.Gray,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        }else TextRenderer.DrawText(g,Text,Font,rect,!Enabled?Color.Gray:Primary?Thermal.Ink:Color.WhiteSmoke,
            TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|(Alignment==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-5));
    }
}

internal sealed class Cooling : Panel {
    readonly Timeline chart=new Timeline();
    readonly Panel side=new Panel(), left=new Panel();
    readonly Label[] readings=new Label[3];
    readonly ActionButton[] modes=new ActionButton[3];
    readonly ActionButton confirm=new ActionButton("✓   Confirm speed"), pause=new ActionButton("Ⅱ   Pause fan control");
    readonly TrackBar slider;
    readonly Label target, notice;
    readonly Timer clock=new Timer {Interval=1000};
    int lastUnit=-1;
    bool wasPaused;
    string lastMode;
    readonly TimeRange period=new TimeRange();
    public Cooling() {
        BackColor=Thermal.Ink; ForeColor=Color.WhiteSmoke; Font=new Font("Segoe UI",10);
        Controls.Add(left); Controls.Add(side); side.AutoScroll=true;
        left.Controls.Add(chart);
        var title=Thermal.Label("Thermal Timeline",17,Color.WhiteSmoke); title.SetBounds(16,4,240,44);left.Controls.Add(title);
        period.Changed+=delegate{chart.Minutes=new[]{1,5,15}[period.SelectedIndex];chart.Invalidate();};left.Controls.Add(period);
        var inner=new Panel {Height=510};side.Controls.Add(inner);
        for(int i=0;i<3;i++){
            var row=new SurfacePanel {BackColor=Thermal.Ink,Height=39};inner.Controls.Add(row);row.Location=new Point(0,10+45*i);
            row.Controls.Add(new PictureBox{Image=Thermal.Icons[i],SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(10,9,23,22)});
            var name=Thermal.Label(Thermal.Names[i],10,Color.WhiteSmoke);name.Bounds=new Rectangle(39,0,100,39);row.Controls.Add(name);
            readings[i]=Thermal.Label("",12,Thermal.Colors[i]);readings[i].TextAlign=ContentAlignment.MiddleRight;readings[i].Dock=DockStyle.Right;readings[i].Width=103;readings[i].Padding=new Padding(0,0,8,0);row.Controls.Add(readings[i]);readings[i].BringToFront();name.BackColor=readings[i].BackColor=Thermal.Card;
        }
        var modeTitle=Thermal.Label("Mode",11,Color.WhiteSmoke);modeTitle.SetBounds(0,153,100,26);inner.Controls.Add(modeTitle);
        string[] names={"Automatic","Quiet","Manual"};
        for(int i=0;i<3;i++){
            string name=names[i];var button=new ActionButton(name){Alignment=ContentAlignment.MiddleLeft,AccessibleName=name};
            modes[i]=button;button.SetBounds(0,183+i*37,200,33);inner.Controls.Add(button);
            button.Click+=delegate {Thermal.Call("SelectFanMode",Enum.Parse(Thermal.Read<object>("fanMode").GetType(),name));Sync();};
        }
        var heading=Thermal.Label("Target speed",11,Color.WhiteSmoke);heading.SetBounds(0,305,110,28);inner.Controls.Add(heading);
        target=Thermal.Label("",11,Color.WhiteSmoke);target.TextAlign=ContentAlignment.MiddleRight;target.SetBounds(100,305,110,28);inner.Controls.Add(target);
        var original=Thermal.Read<TrackBar>("tbFan");
        slider=(TrackBar)Activator.CreateInstance(original.GetType(),true);
        slider.Minimum=original.Minimum;slider.Maximum=original.Maximum;slider.SmallChange=1;slider.LargeChange=5;
        slider.AutoSize=false;slider.BackColor=BackColor;slider.AccessibleName="Pending target fan speed";slider.SetBounds(0,335,210,29);inner.Controls.Add(slider);
        slider.ValueChanged+=delegate{ShowDraft();};
        var min=Thermal.Label(Rpm(slider.Minimum*50),9,Color.Silver);min.SetBounds(0,364,95,23);inner.Controls.Add(min);
        var max=Thermal.Label(Rpm(slider.Maximum*50),9,Color.Silver);max.SetBounds(100,364,110,23);max.TextAlign=ContentAlignment.MiddleRight;inner.Controls.Add(max);
        confirm.Primary=true;confirm.SetBounds(0,397,210,36);inner.Controls.Add(confirm);
        confirm.Click+=delegate {
            if(!CanEdit()) {Sync();return;}
            var bar=Thermal.Read<TrackBar>("tbFan"); bar.Value=slider.Value;
            Thermal.Call("FanSliderChanged",bar,EventArgs.Empty);
            bool saved=(bool)Thermal.Call("SaveConfig"); Sync();
            if(!saved) MessageBox.Show("Speed applied. Saving the setting failed.","RazerPad Control");
        };
        pause.SetBounds(0,441,210,36);inner.Controls.Add(pause);
        pause.Click+=delegate{Thermal.Call("PauseClick",pause,EventArgs.Empty);Sync();};
        notice=Thermal.Label("",9,Color.Silver);notice.SetBounds(0,479,210,28);inner.Controls.Add(notice);
        Layout+=delegate {
            int width=Math.Max(245,Width*24/100);
            left.SetBounds(0,0,Math.Max(1,Width-width),Height);side.SetBounds(left.Width,0,width,Height);
            float scale=Math.Max(.65f,Math.Min(1.16f,Math.Min(width/395f,Height/805f)));
            Func<int,int> u=n=>(int)Math.Round(n*scale);
            int pad=u(22),sw=Math.Max(200,side.ClientSize.Width-2*pad);
            inner.SetBounds(pad,side.AutoScrollPosition.Y,sw,u(795));
            for(int i=0;i<3;i++){
                var value=readings[i];var row=value.Parent;row.SetBounds(0,u(24+i*67),sw,u(57));

                foreach(Control child in row.Controls){
                    if(child is PictureBox){child.SetBounds(u(13),u(14),u(29),u(29));child.BackColor=Thermal.Card;}
                    if(child is Label && child!=value){child.SetBounds(u(49),u(3),sw-u(196),u(51));Finish.FontAt(child,u(17));}
                }
                value.Dock=DockStyle.None;value.Padding=Padding.Empty;value.SetBounds(sw-u(149),u(3),u(138),u(51));Finish.FontAt(value,u(22),true);
            }
            modeTitle.SetBounds(0,u(249),sw,u(31));Finish.FontAt(modeTitle,u(19));
            for(int i=0;i<3;i++){modes[i].SetBounds(0,u(290+i*55),sw,u(47));Finish.FontAt(modes[i],u(18));}
            heading.SetBounds(0,u(484),sw/2,u(32));target.SetBounds(sw/2,u(484),sw-sw/2,u(32));
            Finish.FontAt(heading,u(19),true);Finish.FontAt(target,u(19));slider.SetBounds(0,u(525),sw,u(37));
            min.SetBounds(0,u(562),sw/2,u(27));max.SetBounds(sw/2,u(562),sw-sw/2,u(27));Finish.FontAt(min,u(15));Finish.FontAt(max,u(15));
            confirm.SetBounds(0,u(614),sw,u(49));pause.SetBounds(0,u(675),sw,u(49));notice.SetBounds(0,u(733),sw,u(41));
            Finish.FontAt(confirm,u(18),true);Finish.FontAt(pause,u(18));
            int gap=10,rangeW=Math.Min(u(200),Math.Max(104,left.Width/3)),rangeH=Math.Max(24,u(34));
            int titleW=TextRenderer.MeasureText(title.Text,title.Font).Width+4;
            bool stack=left.Width<titleW+rangeW+gap*3;
            int topH=stack?rangeH+39:Math.Max(44,u(56));
            title.SetBounds(gap,0,Math.Max(1,stack?left.Width-gap*2:left.Width-rangeW-gap*3),stack?31:topH);
            Finish.FontAt(title,Math.Min(24,u(25)),true);
            period.SetBounds(stack?gap:left.Width-rangeW-gap,stack?32:(topH-rangeH)/2,rangeW,rangeH);Finish.FontAt(period,u(16));
            chart.SetBounds(0,topH,left.Width,Math.Max(1,Height-topH));
        };
        inner.Paint+=delegate(object sender,PaintEventArgs e){using(var pen=new Pen(Thermal.Edge)){
            int y=(readings[2].Parent.Bottom+modeTitle.Top)/2;e.Graphics.DrawLine(pen,0,y,inner.Width,y);
            y=(modes[2].Bottom+heading.Top)/2;e.Graphics.DrawLine(pen,0,y,inner.Width,y);
        }};
        side.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(Thermal.Edge))e.Graphics.DrawLine(pen,0,0,0,side.Height);};
        clock.Tick+=delegate{RefreshReadings();};RefreshReadings();clock.Start();
    }
    internal static string Rpm(int value){return value.ToString("N0")+" RPM";}
    bool CanEdit(){return !Thermal.Read<bool>("paused") && Thermal.Read<object>("fanMode").ToString()=="Manual";}
    void ShowDraft(){target.Text=Rpm(slider.Value*50);confirm.Enabled=slider.Enabled && slider.Value!=lastUnit;confirm.Invalidate();}
    void Sync(){
        string mode=Thermal.Read<object>("fanMode").ToString();bool paused=Thermal.Read<bool>("paused");int unit=Thermal.Read<int>("manualUnit");
        if(lastUnit!=unit||lastMode!=mode||wasPaused!=paused){lastUnit=unit;slider.Value=Math.Max(slider.Minimum,Math.Min(slider.Maximum,unit));}
        lastMode=mode;wasPaused=paused;
        slider.Enabled=!paused && mode=="Manual";ShowDraft();
        foreach(var b in modes){b.Selected=b.AccessibleName==mode;b.Text=(b.Selected?"◉    ":"○    ")+b.AccessibleName;b.Enabled=!paused;b.Invalidate();}
        pause.Text=paused?"▷   Resume fan control":"Ⅱ   Pause fan control";
        notice.Text=paused?"Fan commands paused":Thermal.Read<string>("fanOverride")??"";
    }
    void RefreshReadings(){
        Sync();
        int[] v={Thermal.Read<int>("curCpu"),Thermal.Read<int>("curGpu"),Thermal.Read<int>("curRpm")};
        var h=Thermal.Read<IntPtr>("devH");if(h==IntPtr.Zero||h==new IntPtr(-1)||wasPaused)v[2]=-1;
        for(int i=0;i<3;i++)readings[i].Text=Timeline.Format(i,v[i]);
        chart.Sample(v);
    }
    protected override void Dispose(bool disposing){if(disposing)clock.Dispose();base.Dispose(disposing);}
}

internal sealed class Timeline : Control {
    struct Reading {public double Time; public int[] Values;}
    readonly List<Reading> history=new List<Reading>();
    readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
    internal int Minutes=5;
    Point cursorPoint;
    bool tracking;
    int RowHeight { get { return (Height-23)/3; } }
    Rectangle Plot(int series){
        int row=RowHeight;
        return Rectangle.FromLTRB(49,series*row+Math.Min(34,row/3),Width-20,(series+1)*row-7);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(tracking && cursorPoint==e.Location)return;
        cursorPoint=e.Location;tracking=true;Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);tracking=false;Invalidate();}
    // Restrict inspection to actual samples. Empty history and acquisition gaps have no value.
    int HoverSample(double start,double end){
        if(!tracking || history.Count==0)return -1;
        Rectangle plot=Rectangle.Empty;
        for(int i=0;i<3;i++){
            var candidate=Plot(i);
            if(candidate.Width>0 && candidate.Height>0 && cursorPoint.X>=candidate.Left && cursorPoint.X<=candidate.Right &&
               cursorPoint.Y>=candidate.Top && cursorPoint.Y<=candidate.Bottom){plot=candidate;break;}
        }
        if(plot.IsEmpty)return -1;
        double at=start+(cursorPoint.X-plot.Left)*(end-start)/plot.Width;
        int lo=0,hi=history.Count-1;
        while(lo<hi){int mid=lo+(hi-lo)/2;if(history[mid].Time<at)lo=mid+1;else hi=mid;}
        int index=lo;
        if(index>0 && at-history[index-1].Time<history[index].Time-at)index--;
        double time=history[index].Time;
        double tolerance=Math.Min(2,Math.Max(.6,(end-start)/plot.Width));
        return time>=start && Math.Abs(time-at)<=tolerance?index:-1;
    }
    void DrawInspector(Graphics g,Reading reading,double end,float guideX){
        int age=(int)Math.Round(Math.Max(0,end-reading.Time));
        string time=age==0?"Now":TimeSpan.FromSeconds(age).ToString(@"m\:ss")+" ago";
        using(var font=new Font("Segoe UI",13,GraphicsUnit.Pixel))
        using(var heading=new Font("Segoe UI Semibold",13,GraphicsUnit.Pixel)){
            int w=212,h=98;
            int x=(int)guideX+13;if(x+w>Width-4)x=(int)guideX-w-13;
            x=Math.Max(4,Math.Min(Width-w-4,x));int y=Math.Max(4,Math.Min(Height-h-4,cursorPoint.Y+12));
            Finish.Surface(g,new Rectangle(x,y,w,h),Color.FromArgb(29,33,37),Color.FromArgb(100,109,117),7);
            TextRenderer.DrawText(g,time,heading,new Point(x+9,y+6),Color.WhiteSmoke);
            for(int i=0;i<3;i++){
                int line=y+30+21*i;
                TextRenderer.DrawText(g,Thermal.Names[i],font,new Point(x+9,line),Color.Gainsboro);
                TextRenderer.DrawText(g,Format(i,reading.Values[i]),heading,new Rectangle(x+90,line,w-100,20),Thermal.Colors[i],TextFormatFlags.Right|TextFormatFlags.Top);
            }
        }
    }
    public Timeline(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Thermal.Ink;AccessibleName="Thermal timeline";}
    internal static string Format(int i,int v){return v<0?"—":i==2?Cooling.Rpm(v):v+" °C";}
    internal void Sample(int[] values){
        double now=elapsed.Elapsed.TotalSeconds;
        history.Add(new Reading{Time=now,Values=values});
        history.RemoveAll(delegate(Reading r){return r.Time<now-901;});Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        if(history.Count==0||Width<160||Height<166)return;
        double end=history[history.Count-1].Time,start=end-Minutes*60;
        int hovered=HoverSample(start,end);float guideX=0;
        using(var grid=new Pen(Color.FromArgb(41,46,50)))
        using(var small=new Font("Segoe UI",Math.Min(12,Math.Max(10,Width*.0125f)),GraphicsUnit.Pixel))
        using(var body=new Font("Segoe UI",Math.Min(15,Math.Max(12,Width*.0155f)),GraphicsUnit.Pixel))
        using(var big=new Font("Segoe UI Semibold",Math.Min(18,Math.Max(13,Width*.019f)),GraphicsUnit.Pixel)){
            for(int i=0;i<3;i++){
                var bounds=Plot(i);int left=bounds.Left,right=bounds.Right,top=bounds.Top,bottom=bounds.Bottom,row=RowHeight;
                int max=i==2?3000:100,min=i==2?1000:20,steps=8;
                foreach(var r in history)if(r.Time>=start && r.Values[i]>=0){if(r.Values[i]<min)min=i==2?(r.Values[i]/250)*250:0;if(r.Values[i]>max)max=i==2?((r.Values[i]+249)/250)*250:r.Values[i];}
                Color color=Thermal.Colors[i];
                int headerY=i*row, headerHeight=Math.Max(16,top-headerY-4);
                string value=Format(i,history[history.Count-1].Values[i]);
                var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding;
                int valueWidth=TextRenderer.MeasureText(g,value,big,Size.Empty,flags).Width+2;
                int valueX=right-valueWidth;
                int iconSize=Math.Min(16,headerHeight-1);
                g.DrawImage(Thermal.Icons[i],12,headerY+(headerHeight-iconSize)/2,iconSize,iconSize);
                TextRenderer.DrawText(g,Thermal.Names[i],body,new Rectangle(35,headerY,Math.Max(1,valueX-42),headerHeight),Color.Gainsboro,flags|TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g,value,big,new Rectangle(valueX,headerY,valueWidth,headerHeight),color,flags|TextFormatFlags.Right);
                int skip=bounds.Height<100?4:2;
                for(int j=0;j<=steps;j+=skip){
                    float y=bottom-j*bounds.Height/(float)steps;g.DrawLine(grid,left,y,right,y);
                    string label=(min+(max-min)*j/steps).ToString("N0");var sz=g.MeasureString(label,small);g.DrawString(label,small,Brushes.Silver,left-sz.Width-5,y-sz.Height/2);
                }
                int divisions=bounds.Width<280?2:bounds.Width<700?5:10;
                for(int j=0;j<=divisions;j++){
                    int x=left+j*bounds.Width/divisions;if(j>0 && j<divisions)using(var faint=new Pen(Color.FromArgb(28,32,36)))g.DrawLine(faint,x,top,x,bottom);
                    if(i==2){int secs=(divisions-j)*Minutes*60/divisions;string t=secs==0?"Now":"−"+(secs/60)+":"+(secs%60).ToString("00");g.DrawString(t,small,Brushes.Silver,x-g.MeasureString(t,small).Width/2,bottom+5);}
                }
                var points=new List<PointF>();double previous=-1;
                foreach(var r in history){
                    if(r.Time<start)continue;
                    if(previous>=0 && r.Time-previous>4 || r.Values[i]<0){Trace(g,points,bottom,color);points.Clear();}
                    previous=r.Time;if(r.Values[i]<0)continue;
                    float x=left+(float)((r.Time-start)/(end-start))*bounds.Width,y=bottom-(r.Values[i]-min)*bounds.Height/(float)(max-min);
                    if(i==2 && points.Count>0)points.Add(new PointF(x,points[points.Count-1].Y));
                    points.Add(new PointF(x,y));
                }
                Trace(g,points,bottom,color);
                if(hovered>=0){
                    var sample=history[hovered];
                    guideX=left+(float)((sample.Time-start)/(end-start))*bounds.Width;
                    using(var guide=new Pen(Color.FromArgb(150,Color.Silver))){guide.DashStyle=DashStyle.Dash;g.DrawLine(guide,guideX,top,guideX,bottom);}
                    if(sample.Values[i]>=0){
                        float yy=bottom-(sample.Values[i]-min)*bounds.Height/(float)(max-min);
                        using(var b=new SolidBrush(color))g.FillEllipse(b,guideX-4,yy-4,8,8);g.DrawEllipse(Pens.White,guideX-4,yy-4,8,8);
                    }
                }
            }
            if(hovered>=0)DrawInspector(g,history[hovered],end,guideX);
        }
    }
    static void Trace(Graphics g,List<PointF> points,int bottom,Color color){
        if(points.Count==0)return;
        var last=points[points.Count-1];
        if(points.Count>1){
            var arr=points.ToArray();
            using(var path=new GraphicsPath()){
                path.AddLines(arr);path.AddLine(last.X,last.Y,last.X,bottom);path.AddLine(last.X,bottom,arr[0].X,bottom);path.CloseFigure();
                using(var fill=new SolidBrush(Color.FromArgb(18,color)))g.FillPath(fill,path);
            }
            using(var pen=new Pen(color,2))g.DrawLines(pen,arr);
        }
        using(var b=new SolidBrush(color))g.FillEllipse(b,last.X-3,last.Y-3,6,6);
    }
}

