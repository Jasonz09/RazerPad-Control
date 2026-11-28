using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Finish {
    internal static GraphicsPath Round(RectangleF r,float radius){
        float d=Math.Min(2*radius,Math.Min(r.Width,r.Height));var p=new GraphicsPath();
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    internal static void Surface(Graphics g,Rectangle r,Color fill,Color edge,int radius){
        if(r.Width<3||r.Height<3)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Round(new RectangleF(r.X+1,r.Y+1,r.Width-2,r.Height-2),radius))
        using(var brush=new SolidBrush(fill))using(var pen=new Pen(edge)){g.FillPath(brush,path);g.DrawPath(pen,path);}
    }
    internal static void FontAt(Control c,float pixels,bool bold=false){
        float sz=Math.Max(10,(float)Math.Round(pixels*2)/2);
        if(c.Font.Unit!=GraphicsUnit.Pixel || c.Font.Size!=sz || c.Font.Bold!=bold) {
            var previous=c.Font;var next=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            c.Font=next;
            if(previous.Unit==GraphicsUnit.Pixel && !Object.ReferenceEquals(previous,c.Parent==null?null:c.Parent.Font))previous.Dispose();
        }
    }
}
internal sealed class SurfacePanel:Panel {
    internal Color Fill=Thermal.Card;
    public SurfacePanel(){DoubleBuffered=true;ResizeRedraw=true;}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Finish.Surface(e.Graphics,ClientRectangle,Fill,Thermal.Edge,8);}
}
internal sealed class DarkChoice:ComboBox {
    public DarkChoice(){DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=21;}
    protected override void OnDrawItem(DrawItemEventArgs e){
        if(e.Index<0)return;
        using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0 && DroppedDown?Color.FromArgb(42,59,47):Thermal.Card))e.Graphics.FillRectangle(b,e.Bounds);
        TextRenderer.DrawText(e.Graphics,Items[e.Index].ToString(),Font,e.Bounds,Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        bool print=m.Msg==0x318 || m.Msg==0x317;if((m.Msg!=15 && !print) || !IsHandleCreated || Width<20)return;
        using(var g=print && m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics()){
            Finish.Surface(g,ClientRectangle,Thermal.Card,Thermal.Edge,6);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(9,0,Width-29,Height),Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
            using(var p=new Pen(Color.Silver,1.5f)){int x=Width-16,y=Height/2;g.DrawLines(p,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});}
        }
    }
}
internal sealed class ConnectionBadge : Control {
    readonly Label source;
    bool connected;
    public ConnectionBadge(Label label){
        source=label;source.TextChanged+=Changed;DoubleBuffered=true;ResizeRedraw=true;AccessibleRole=AccessibleRole.StaticText;
        Changed(null,EventArgs.Empty);
    }
    void Changed(object sender,EventArgs e){
        var raw=source.Text.Trim();
        connected=raw.IndexOf("connected",StringComparison.OrdinalIgnoreCase)>=0 && raw.IndexOf("disconnected",StringComparison.OrdinalIgnoreCase)<0;
        Text=connected?"USB Connected":raw.TrimStart('●','○',' ').Trim();AccessibleName=Text;Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);Color accent=connected?Color.FromArgb(80,237,86):Color.Silver;
        Finish.Surface(g,ClientRectangle,Color.FromArgb(19,24,22),connected?Color.FromArgb(38,85,48):Thermal.Edge,7);
        float scale=Height/34f;var state=g.Save();g.TranslateTransform(10*scale,Height*.5f);g.ScaleTransform(scale,scale);
        using(var pen=new Pen(accent,1.7f))using(var brush=new SolidBrush(accent)){
            g.DrawLine(pen,1,0,17,0);g.FillEllipse(brush,-1,-2,4,4);
            g.DrawLines(pen,new[]{new Point(4,0),new Point(8,-5),new Point(11,-5)});g.FillEllipse(brush,10,-7,4,4);
            g.DrawLines(pen,new[]{new Point(6,0),new Point(10,5),new Point(14,5)});g.FillRectangle(brush,13,3,4,4);
            g.FillPolygon(brush,new[]{new Point(16,-3),new Point(21,0),new Point(16,3)});
        }g.Restore(state);
        int inset=(int)(37*scale);var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g,Text,Font,new Rectangle(inset,0,Width-inset-3,Height),Color.WhiteSmoke,flags);
    }
    protected override void Dispose(bool disposing){if(disposing)source.TextChanged-=Changed;base.Dispose(disposing);}
}
internal sealed class CaptionKey : Button {
    readonly int index;readonly Form window;bool hot;
    public CaptionKey(int i,Form form){index=i;window=form;AccessibleName=new[]{"Minimize","Maximize or restore","Close"}[i];TabStop=false;FlatStyle=FlatStyle.Flat;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(hot?(index==2?Color.Firebrick:Thermal.Edge):Parent.BackColor);
        float size=Math.Max(9,Width*.23f),x=(Width-size)/2,y=(Height-size)/2;
        using(var p=new Pen(Color.WhiteSmoke,1.25f)){
            if(index==0)g.DrawLine(p,x,y+size/2,x+size,y+size/2);
            else if(index==1){if(window.WindowState==FormWindowState.Maximized){g.DrawRectangle(p,x+2,y,size-2,size-2);using(var b=new SolidBrush(Parent.BackColor))g.FillRectangle(b,x,y+2,size-2,size-2);g.DrawRectangle(p,x,y+2,size-2,size-2);}else g.DrawRectangle(p,x,y,size,size);}
            else{g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawLine(p,x,y,x+size,y+size);g.DrawLine(p,x+size,y,x,y+size);}
        }
    }
}
internal sealed class RangeMenuRenderer : ToolStripRenderer {
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Color.FromArgb(24,28,31));}
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
        var r=e.ToolStrip.ClientRectangle;if(r.Width<4||r.Height<4)return;
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Finish.Round(new RectangleF(.5f,.5f,r.Width-1,r.Height-1),9))
        using(var pen=new Pen(Color.FromArgb(65,72,77)))e.Graphics.DrawPath(pen,path);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        var item=(ToolStripMenuItem)e.Item;
        if(!item.Selected && !item.Checked)return;
        var r=new Rectangle(1,1,item.Width-2,item.Height-2);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Finish.Round(r,5))
        using(var brush=new SolidBrush(item.Selected?Color.FromArgb(48,55,58):Color.FromArgb(31,44,38)))e.Graphics.FillPath(brush,path);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
        var item=(ToolStripMenuItem)e.Item;
        TextRenderer.DrawText(e.Graphics,item.Text,item.Font,new Rectangle(9,0,item.Width-31,item.Height),Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        if(!item.Checked)return;
        int x=item.Width-17,y=item.Height/2;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(Thermal.Green,1.9f)){pen.StartCap=pen.EndCap=LineCap.Round;e.Graphics.DrawLines(pen,new[]{new Point(x-4,y),new Point(x-1,y+3),new Point(x+5,y-4)});}
    }
}
internal sealed class TimeRange : Button {
    readonly int[] minutes={1,5,15};
    readonly ContextMenuStrip menu=new ContextMenuStrip();int selected=1;
    internal int SelectedIndex{get{return selected;}set{if(value<0||value>=minutes.Length)throw new ArgumentOutOfRangeException();selected=value;Sync();if(Changed!=null)Changed(this,EventArgs.Empty);}}
    internal event EventHandler Changed;
    public TimeRange(){
        AccessibleName="Timeline range";AccessibleRole=AccessibleRole.ButtonDropDown;Cursor=Cursors.Hand;
        menu.Renderer=new RangeMenuRenderer();menu.Padding=new Padding(5);menu.AutoSize=false;
        menu.SizeChanged+=delegate{if(menu.Width<4||menu.Height<4)return;using(var path=Finish.Round(menu.ClientRectangle,9)){var old=menu.Region;menu.Region=new Region(path);if(old!=null)old.Dispose();}};
        menu.Closed+=delegate{Invalidate();};menu.ShowImageMargin=false;menu.BackColor=Thermal.Card;menu.ForeColor=Color.WhiteSmoke;
        for(int i=0;i<minutes.Length;i++){int n=i;menu.Items.Add(Label(i),null,delegate{SelectedIndex=n;});}
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);Sync();
    }
    string Label(int i){return "Last "+minutes[i]+(i==0?" Minute":" Minutes");}
    void Sync(){for(int i=0;i<menu.Items.Count;i++)((ToolStripMenuItem)menu.Items[i]).Checked=i==selected;Text=Label(selected);AccessibleDescription=Text;Invalidate();}
    protected override void OnClick(EventArgs e){base.OnClick(e);menu.Font=Font;int row=Math.Max(31,Font.Height+14),width=Math.Max(Width,TextRenderer.MeasureText(Label(2),Font).Width+46);
        foreach(ToolStripItem item in menu.Items){item.AutoSize=false;item.Size=new Size(width-menu.Padding.Horizontal,row);}
        menu.Size=new Size(width,row*menu.Items.Count+menu.Padding.Vertical);menu.Show(this,new Point(0,Height+4));Invalidate();menu.Items[selected].Select();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Alt|Keys.Down)||keyData==Keys.Down||keyData==Keys.F4){PerformClick();return true;}return base.ProcessCmdKey(ref msg,keyData);}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent.BackColor);Finish.Surface(g,ClientRectangle,Color.FromArgb(21,24,27),Focused&&ShowFocusCues?Color.Gray:Color.FromArgb(64,70,77),7);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(11,0,Width-38,Height),Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        int x=Width-18,y=Height/2;using(var p=new Pen(Color.WhiteSmoke,1.5f))g.DrawLines(p,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
    }
    protected override void Dispose(bool disposing){if(disposing)menu.Dispose();base.Dispose(disposing);}
}
internal sealed class ShellBar:Panel {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    readonly Form window; readonly Label title;readonly ConnectionBadge usb;readonly HeaderTab[] tabs=new HeaderTab[3];readonly Button[] caption=new Button[3];
    public ShellBar(Form f,TableLayoutPanel old){
        window=f;BackColor=Color.FromArgb(16,18,21);DoubleBuffered=true;ResizeRedraw=true;Margin=Padding.Empty;Dock=DockStyle.Fill;
        var nav=(TableLayoutPanel)old.GetControlFromPosition(1,0);
        title=Thermal.Label("RazerPad Control",16,Color.WhiteSmoke);Controls.Add(title);
        usb=new ConnectionBadge(Thermal.Read<Label>("lblHead"));Controls.Add(usb);
        for(int i=0;i<3;i++){
            var original=(Button)nav.GetControlFromPosition(i,0);var tab=new HeaderTab(original.Text,original.Image);tabs[i]=tab;tab.Dock=DockStyle.None;tab.Active=i==0;
            tab.Click+=delegate{typeof(Button).GetMethod("OnClick",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(original,new object[]{EventArgs.Empty});
                foreach(var b in tabs){b.Active=b==tab;b.Invalidate();}};
            Controls.Add(tab);
        }
        for(int i=0;i<3;i++){
            int index=i;var b=new CaptionKey(i,f);
            b.Click+=delegate{if(index==2)window.Close();else if(index==1)Maximize();else window.WindowState=FormWindowState.Minimized;};Controls.Add(b);caption[i]=b;
        }
        MouseDown+=Drag;title.MouseDown+=Drag;DoubleClick+=delegate{Maximize();};title.DoubleClick+=delegate{Maximize();};
        SetWindowLong(f.Handle,-16,GetWindowLong(f.Handle,-16)&~0x00C00000);
        SetWindowPos(f.Handle,IntPtr.Zero,0,0,0,0,0x37);
        Resize+=delegate{Arrange();};Arrange();
    }
    void Drag(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left && e.Clicks==1){ReleaseCapture();SendMessage(window.Handle,0xA1,new IntPtr(2),IntPtr.Zero);}}
    void Maximize(){window.WindowState=window.WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
    void Arrange(){
        if(Width<200||Height<5)return;int h=Height-2,w=Width,tw=Math.Min(160,w/10),cw=Math.Min(58,Math.Max(34,w/29));
        title.SetBounds(23,0,w*28/100,h);Finish.FontAt(title,Math.Max(19,Math.Min(26,w/65f)));
        for(int i=0;i<3;i++){tabs[i].SetBounds(w/2-tw*3/2+i*tw,0,tw,h);Finish.FontAt(tabs[i],Math.Max(15,Math.Min(22,w/81f)));}
        for(int i=0;i<3;i++){caption[i].SetBounds(w-(3-i)*cw,0,cw,h);Finish.FontAt(caption[i],18);}
        Finish.FontAt(usb,Math.Max(12,Math.Min(15,w/106f)));int bh=Math.Min(h-6,Math.Max(28,w/41));int uw=Math.Max(bh*4,TextRenderer.MeasureText("USB Connected",usb.Font).Width+bh+7);usb.SetBounds(w-3*cw-uw-8,(h-bh)/2,uw,bh);
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using(var p=new Pen(Thermal.Edge))e.Graphics.DrawLine(p,0,Height-1,Width,Height-1);}
}
