using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class Stops : Control {
    internal List<int> Positions=new List<int>();
    internal List<Color> Colors=new List<Color>();
    internal int Index;
    internal event Action Changed;
    internal Stops(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;AccessibleName="Gradient stops";Cursor=Cursors.Hand;}
    internal void LoadStops(string value){
        Positions.Clear();Colors.Clear();
        foreach(string s in value.Split(',')){var p=s.Split(':');Positions.Add(int.Parse(p[0]));Colors.Add(ColorTranslator.FromHtml("#"+p[1]));}
        if(Positions[0]!=0){Positions.Insert(0,0);Colors.Insert(0,Colors[0]);}
        if(Positions[Positions.Count-1]!=100){Positions.Add(100);Colors.Add(Colors[Colors.Count-1]);}
        Index=Math.Min(1,Colors.Count-1);Invalidate();
    }
    internal string Serialize(){return String.Join(",",Positions.Select((p,i)=>p+":"+Hex(Colors[i])));}
    internal static string Hex(Color c){return (c.ToArgb() & 0xffffff).ToString("X6");}
    internal Color At(float percent){
        int j=Positions.FindIndex(p=>p>=percent);
        if(j<0)return Colors[Colors.Count-1];if(j==0)return Colors[0];
        var a=Colors[j-1];var b=Colors[j];float t=(percent-Positions[j-1])/Math.Max(1,Positions[j]-Positions[j-1]);
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    internal void UpdateColor(Color value){Colors[Index]=value;Notify();}
    internal void AddStop(){
        if(Positions.Count>=16)return;
        int i=Enumerable.Range(1,Positions.Count-1).OrderByDescending(n=>Positions[n]-Positions[n-1]).First();
        int p=(Positions[i]+Positions[i-1])/2;var c=At(p);Positions.Insert(i,p);Colors.Insert(i,c);Index=i;Notify();
    }
    internal void RemoveStop(){if(Index<=0||Index>=Positions.Count-1)return;Positions.RemoveAt(Index);Colors.RemoveAt(Index);Index--;Notify();}
    void Notify(){Invalidate();if(Changed!=null)Changed();}
    int X(int p){return 9+p*Math.Max(1,Width-19)/100;}
    protected override void OnPaint(PaintEventArgs e){
        if(Colors.Count==0)return;
        var g=e.Graphics;
        if(Width<25||Height<14)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float size=Math.Min(11,Math.Max(6,Height*.15f)),barH=Height-size*2.6f-3;
        var rect=new RectangleF(2,1,Width-4,barH);
        using(var path=Finish.Round(rect,7))
        using(var brush=new LinearGradientBrush(rect,Colors[0],Colors[Colors.Count-1],0f)){
            var blend=new ColorBlend(Colors.Count);blend.Colors=Colors.ToArray();blend.Positions=Positions.Select(p=>p/100f).ToArray();
            brush.InterpolationColors=blend;g.FillPath(brush,path);
        }
        for(int i=0;i<Colors.Count;i++){
            float x=X(Positions[i]),y=barH+3;
            using(var pin=new GraphicsPath()){
                pin.AddLines(new[]{new PointF(x,y),new PointF(x+size,y+size),new PointF(x+size,y+size*2.2f),new PointF(x+size-2,y+size*2.4f),new PointF(x-size+2,y+size*2.4f),new PointF(x-size,y+size*2.2f),new PointF(x-size,y+size)});pin.CloseFigure();
                using(var brush=new SolidBrush(Colors[i]))g.FillPath(brush,pin);
                using(var pen=new Pen(Color.WhiteSmoke,i==Index?2.3f:1.6f)){pen.LineJoin=LineJoin.Round;g.DrawPath(pen,pin);}
            }
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){if(Positions.Count==0)return;Focus();Index=Enumerable.Range(0,Positions.Count).OrderBy(i=>Math.Abs(e.X-X(Positions[i]))).First();Capture=true;Notify();}
    protected override void OnMouseMove(MouseEventArgs e){if(Capture && Index>0 && Index<Positions.Count-1){Positions[Index]=Math.Max(Positions[Index-1]+1,Math.Min(Positions[Index+1]-1,(e.X-9)*100/Math.Max(1,Width-19)));Notify();}}
    protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
    protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||base.IsInputKey(k);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode!=Keys.Left && e.KeyCode!=Keys.Right)return;int d=e.KeyCode==Keys.Left?-1:1;
        if(e.Shift && Index>0 && Index<Positions.Count-1)Positions[Index]=Math.Max(Positions[Index-1]+1,Math.Min(Positions[Index+1]-1,Positions[Index]+d));
        else Index=Math.Max(0,Math.Min(Positions.Count-1,Index+d));Notify();}
}
internal sealed class ColorField : Control {
    float h=.63f,s=.6f,v=1;bool hue;
    internal event Action<Color> Pick;
    internal ColorField(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Cross;AccessibleName="Saturation, brightness and hue";}
    internal void SelectColor(Color c){float hi=Math.Max(c.R,Math.Max(c.G,c.B)),lo=Math.Min(c.R,Math.Min(c.G,c.B));if(hi!=lo)h=c.GetHue()/360f;s=hi==0?0:1-lo/hi;v=hi/255;Invalidate();}
    static Color RGB(float h,float s,float v){
        double x=(h%1)*6;int i=(int)x;double f=x-i,a=v*(1-s),b=v*(1-s*f),c=v*(1-s*(1-f));
        double[] rgb=i==0?new[]{(double)v,c,a}:i==1?new[]{b,(double)v,a}:i==2?new[]{a,(double)v,c}:i==3?new[]{a,b,(double)v}:i==4?new[]{c,a,(double)v}:new[]{(double)v,a,b};
        return Color.FromArgb((int)(255*rgb[0]),(int)(255*rgb[1]),(int)(255*rgb[2]));
    }
    int Rail{get{return Math.Max(14,Width*9/100);}}
    int Side{get{return Math.Max(1,Width-Rail-Math.Max(9,Width*6/100)-4);}}
    protected override void OnPaint(PaintEventArgs e){
        if(Height<14||Width<40)return;
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var field=new Rectangle(1,1,Side-1,Height-2);var rail=new Rectangle(Width-Rail-3,1,Rail,Height-2);
        using(var path=Finish.Round(field,7)){
            using(var b=new LinearGradientBrush(field,Color.White,RGB(h,1,1),0f))g.FillPath(b,path);
            using(var b=new LinearGradientBrush(field,Color.FromArgb(0,0,0,0),Color.Black,90f))g.FillPath(b,path);
            using(var p=new Pen(Color.FromArgb(65,72,81)))g.DrawPath(p,path);
        }
        using(var path=Finish.Round(rail,7))using(var brush=new LinearGradientBrush(rail,Color.Red,Color.Red,90f)){
            brush.InterpolationColors=new ColorBlend{Colors=new[]{Color.Red,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Magenta,Color.Red},Positions=new[]{0f,1f/6,2f/6,.5f,4f/6,5f/6,1f}};
            g.FillPath(brush,path);
        }
        float radius=Math.Max(5,Side*.035f),cx=Math.Max(radius+2,Math.Min(Side-radius-2,s*(Side-1))),cy=Math.Max(radius+2,Math.Min(Height-radius-2,(1-v)*(Height-1)));
        using(var p=new Pen(Color.White,2))g.DrawEllipse(p,cx-radius,cy-radius,2*radius,2*radius);
        float rh=Math.Max(9,Rail*.5f),ry=Math.Max(2,Math.Min(Height-rh-2,h*(Height-1)-rh/2));
        using(var thumb=Finish.Round(new RectangleF(rail.Left-2,ry,Rail+4,rh),rh/2))
        using(var fill=new SolidBrush(RGB(h,1,1)))using(var pen=new Pen(Color.White,2)){g.FillPath(fill,thumb);g.DrawPath(pen,thumb);}
    }
    void MoveTo(MouseEventArgs e){if(hue)h=Math.Max(0,Math.Min(.9999f,e.Y/(float)Math.Max(1,Height-1)));
        else{s=Math.Max(0,Math.Min(1,e.X/(float)Math.Max(1,Side-1)));v=1-Math.Max(0,Math.Min(1,e.Y/(float)Math.Max(1,Height-1)));}
        Invalidate();if(Pick!=null)Pick(RGB(h,s,v));}
    protected override void OnMouseDown(MouseEventArgs e){if(e.X>=Side && e.X<Width-Rail-4)return;hue=e.X>=Side;Capture=true;MoveTo(e);}
    protected override void OnMouseMove(MouseEventArgs e){if(Capture)MoveTo(e);}
    protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
}
internal sealed class PadArt : Control {
    readonly Bitmap frame;
    readonly int[] pixels, ramp;
    readonly byte[] emission, ambient;
    readonly int firstRow, stripLeft, stripRight;
    byte[] previous;
    internal Func<byte[]> ReadFrame;

    internal PadArt(){
        DoubleBuffered=true;ResizeRedraw=true;AccessibleName="Lighting preview";
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("pad.png"))
        using(var photo=new Bitmap(stream)){
            frame=new Bitmap(photo.Width,photo.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(frame))g.DrawImageUnscaled(photo,0,0);
        }
        // The LED strip in the source photo spans x=119..639. Its spill falls on the front edge and table.
        stripLeft=frame.Width*119/760;stripRight=frame.Width*639/760;firstRow=frame.Height*286/440;
        int count=frame.Width*(frame.Height-firstRow);
        pixels=new int[count];emission=new byte[count];ambient=new byte[count];ramp=new int[frame.Width];
        var bits=frame.LockBits(LightArea,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{Marshal.Copy(bits.Scan0,pixels,0,count);}finally{frame.UnlockBits(bits);}
        for(int i=0;i<count;i++){
            var c=Color.FromArgb(pixels[i]);
            int low=Math.Min(c.R,Math.Min(c.G,c.B)),high=Math.Max(c.R,Math.Max(c.G,c.B));
            // Separate the authored saturated light from the underlying neutral surface once.
            int strength=Math.Max(0,high-low-8);
            if(strength==0)continue;
            int baseLevel=Math.Max(0,low-strength/5);
            ambient[i]=(byte)baseLevel;emission[i]=(byte)(high-baseLevel);
        }
    }
    Rectangle LightArea{get{return new Rectangle(0,firstRow,frame.Width,frame.Height-firstRow);}}

    internal void Render(){
        if(ReadFrame==null)return;
        var leds=ReadFrame();
        if(leds==null || leds.Length<3 || (previous!=null && leds.SequenceEqual(previous)))return;
        previous=leds;
        int last=leds.Length/3-1;
        for(int x=0;x<ramp.Length;x++){
            double at=Math.Max(0,Math.Min(1,(x-stripLeft)/(double)(stripRight-stripLeft)))*last;
            int a=(int)at,b=Math.Min(a+1,last);double blend=at-a;
            int rgb=0;
            for(int ch=0;ch<3;ch++)
                rgb=(rgb<<8)|(int)Math.Round(leds[3*a+ch]*(1-blend)+leds[3*b+ch]*blend);
            ramp[x]=rgb;
        }
        int index=0;
        for(int y=firstRow;y<frame.Height;y++)for(int x=0;x<frame.Width;x++,index++){
            int strength=emission[index];if(strength==0)continue;
            int rgb=ramp[x],baseLevel=ambient[index];
            int r=baseLevel+((rgb>>16)*strength+127)/255;
            int g=baseLevel+(((rgb>>8)&255)*strength+127)/255;
            int b=baseLevel+((rgb&255)*strength+127)/255;
            pixels[index]=unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
        }
        var bits=frame.LockBits(LightArea,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        try{Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}finally{frame.UnlockBits(bits);}
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){if(Width<2||Height<2)return;float scale=Math.Min(Width/(float)frame.Width,Height/(float)frame.Height);int w=(int)(frame.Width*scale),h=(int)(frame.Height*scale);
        e.Graphics.InterpolationMode=InterpolationMode.HighQualityBilinear;e.Graphics.DrawImage(frame,(Width-w)/2,(Height-h)/2,w,h);}
    protected override void Dispose(bool disposing){if(disposing)frame.Dispose();base.Dispose(disposing);}
}
