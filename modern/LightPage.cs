using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

internal sealed class PencilButton : Button {
    bool hot;
    public PencilButton(string name){AccessibleName="Edit "+name;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
        if(hot||Focused)Finish.Surface(g,ClientRectangle,Color.FromArgb(45,54,53),Thermal.Edge,5);
        float x=Width/2f-6,y=Height/2f-6;
        using(var p=new Pen(hot||Focused?Thermal.Green:Color.Silver,1.5f)){
            p.LineJoin=LineJoin.Round;g.DrawPolygon(p,new[]{new PointF(x+1,y+11),new PointF(x+2,y+7),new PointF(x+9,y),new PointF(x+12,y+3),new PointF(x+5,y+10)});
            g.DrawLine(p,x+7,y+2,x+10,y+5);
        }
    }
}
internal sealed class PresetRow : Button {
    internal readonly PencilButton Pencil;
    readonly LightPreset item;readonly Color[] colors;bool selected;internal void Mark(bool active){selected=active;Invalidate();}

    internal PresetRow(LightPreset p,bool active){
        item=p;selected=active;Text=p.Name;AccessibleName=p.Name;Height=43;Cursor=Cursors.Hand;
        Pencil=new PencilButton(p.Name){BackColor=active?Color.FromArgb(29,42,36):Color.FromArgb(32,36,40)};Controls.Add(Pencil);
        SizeChanged+=delegate{Pencil.SetBounds(Width-33,Height-29,26,25);};
        colors=p.Effect.Split(';')[3].Split(',').Select(stop=>ColorTranslator.FromHtml("#"+stop.Split(':')[1])).ToArray();
        if(colors.Length==1)colors=new[]{colors[0],colors[0]};
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);
        Finish.Surface(g,ClientRectangle,selected?Color.FromArgb(29,42,36):Color.FromArgb(32,36,40),selected?Color.FromArgb(68,137,90):Color.FromArgb(46,51,56),8);
        var r=new Rectangle(12,12,Math.Max(8,Width-24),15);
        using(var brush=new LinearGradientBrush(r,colors[0],colors[colors.Length-1],0f)){
            var blend=new ColorBlend(colors.Length);blend.Colors=colors;blend.Positions=Enumerable.Range(0,colors.Length).Select(i=>i/(float)(colors.Length-1)).ToArray();brush.InterpolationColors=blend;
            using(var path=Finish.Round(r,5))g.FillPath(brush,path);
            if(item.Builtin=="level"||item.Builtin=="loadmeter")using(var pen=new Pen(Color.FromArgb(32,36,40),2))for(int x=r.Left+6;x<r.Right;x+=8)g.DrawLine(pen,x,r.Top,x,r.Bottom);
        }
        TextRenderer.DrawText(g,item.Name,Font,new Rectangle(11,31,Math.Max(10,Width-46),Height-32),Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){if(key==Keys.F2){Pencil.PerformClick();return true;}return base.ProcessCmdKey(ref msg,key);}
}
internal sealed class LightSwitch : Button {
    internal bool IsOn;
    public LightSwitch(){AccessibleName="Lighting power";Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        int y=(Height-19)/2;
        using(var track=Finish.Round(new RectangleF(2,y,35,19),10))
        using(var b=new SolidBrush(IsOn?Color.FromArgb(73,210,108):Color.FromArgb(66,72,78)))g.FillPath(b,track);
        g.FillEllipse(IsOn?Brushes.White:Brushes.Gainsboro,IsOn?20:5,y+3,13,13);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(45,0,Width-45,Height),Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}
internal sealed class LightPage : Panel {
    readonly Panel content=new Panel(),left=new Panel(),right=new Panel(),list=new Panel();
    readonly SurfacePanel nameBox=new SurfacePanel(),hexBox=new SurfacePanel();readonly Panel swatch=new Panel(),divider=new Panel();
    readonly PadArt pad=new PadArt();readonly Stops stops=new Stops();readonly ColorField picker=new ColorField();
    readonly TextBox name=new TextBox(),hex=new TextBox();
    readonly LightSwitch power=new LightSwitch();readonly ActionButton add=new ActionButton("+  Add color"),remove=new ActionButton("−  Remove color"),
        apply=new ActionButton("Apply changes"),save=new ActionButton("Save changes"),create=new ActionButton("Save as new");
    readonly TrackBar brightness;
    bool brightnessPending;
    readonly Timer brightnessSave=new Timer{Interval=300};
    readonly ComboBox kind=new DarkChoice();
    readonly Label title,nameLabel,gradLabel,hexLabel,briLabel,percent,status;
    readonly Timer refresh=new Timer{Interval=40};
    readonly ToolTip tips=new ToolTip();
    LightLibrary library;
    LightPreset draft, originalPreset;
    bool loading,dirty,fromPicker;
    readonly Button delete=new Button{Text="Delete preset",FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,ForeColor=Color.FromArgb(229,150,150)};
    readonly ActionButton[] styles=new ActionButton[4];
    bool editing;
    readonly ActionButton back=new ActionButton("Done");
    readonly Label looks=Thermal.Label("Default effects",12,Color.Gainsboro);
    readonly LightPreset[] defaults={MakeDefault(false),MakeDefault(true)};

    static LightPreset MakeDefault(bool solid){
        var p=LightPreset.Create(solid?"Static":"Gradient",solid?"0:5AF279,100:5AF279":"0:8435FF,50:5271FF,100:18E5E0");
        p.Id=Guid.Empty;
        if(solid)p.Effect=p.Effect.Replace("Wave;","Static;");
        return p;
    }
    readonly Dictionary<string,LightPreset> drafts=new Dictionary<string,LightPreset>();
    string draftKey;
    readonly Dictionary<string,string> confirmedColors=new Dictionary<string,string>();
    static string Palette(string effect){return effect.Substring(effect.IndexOf(';',effect.IndexOf(';')+1)+1);}
    static bool SameColors(string effect,string baseline){
        var current=Palette(effect).Split(';');var reference=baseline.Split(';');
        bool single=effect.StartsWith("Static;")||effect.StartsWith("Breathing;");
        return String.Equals(single?current[0]:current[1],single?reference[0]:reference[1],StringComparison.OrdinalIgnoreCase);
    }
    bool PendingColor(){string baseline;return draft!=null && draftKey!=null && confirmedColors.TryGetValue(draftKey,out baseline) && !SameColors(draft.Effect,baseline);}
    void Activate(LightPreset preset){
        var active=preset.Copy();string palette;
        if(confirmedColors.TryGetValue(draftKey,out palette)){
            var parts=active.Effect.Split(';');active.Effect=parts[0]+";"+parts[1]+";"+palette;
        }
        library.Apply(active);
    }
    int speed=50;
    static readonly string[] modes={"Wave","Breathing","Spectrum","Static"};
    static readonly string[] builtins={"heatmap","level","wave","spectrum","loadmeter","breath","rainbow","static"};
    static readonly string[] display={"Heatmap","Level","Wave","Spectrum","Load meter","Breath","Rainbow","Static"};
    static readonly string[] palettes={"0:39CC64,50:FFD345,100:EC4025","0:66F073,100:39BAFB","0:8435FF,50:5271FF,100:18E5E0","0:E64FD6,50:54A9FF,100:63E983","0:83EF6A,60:F1DB3B,100:EF5742","0:B898FF,100:8F47ED","0:F74CB7,25:FFBC4F,50:55DC83,75:48A3FF,100:A44AFF","0:5AF279,100:5AF279"};
    static LightPreset Factory(int i){var p=LightPreset.Create(display[i],palettes[i]);p.Id=Guid.Empty;p.Builtin=builtins[i];return p;}
    public LightPage(){
        BackColor=Thermal.Ink;ForeColor=Color.WhiteSmoke;Font=new Font("Segoe UI",10);
        try{library=LightLibrary.Load();}catch(Exception ex){Controls.Add(Thermal.Label("Could not open lighting presets. "+ex.GetBaseException().Message,10,Color.Salmon));return;}
        right.BackColor=Color.FromArgb(25,27,30);AutoScroll=true;Controls.Add(content);content.Controls.Add(left);content.Controls.Add(right);
        left.Controls.Add(pad);list.AutoScroll=true;

        title=LabelOn(right,"Edit preset",16);nameLabel=LabelOn(right,"Name",10);gradLabel=LabelOn(right,"Gradient",10);
        hexLabel=LabelOn(right,"Hex",10);briLabel=LabelOn(right,"Brightness",10);percent=LabelOn(right,"",10);status=LabelOn(right,"",9);
        status.ForeColor=Color.Silver;percent.TextAlign=ContentAlignment.MiddleRight;
        brightness=(TrackBar)Activator.CreateInstance(Thermal.Read<TrackBar>("tbFan").GetType(),true);
        brightness.Minimum=0;brightness.Maximum=100;brightness.AutoSize=false;brightness.AccessibleName="Lighting brightness";
        brightness.BackColor=right.BackColor;stops.BackColor=right.BackColor;
        right.Controls.AddRange(new Control[]{power,name,stops,picker,hex,add,remove,brightness,apply,save,create,kind});
        foreach(var t in new[]{name,hex}){t.BorderStyle=BorderStyle.FixedSingle;t.Font=new Font("Segoe UI",12);t.BackColor=Thermal.Ink;t.ForeColor=Color.WhiteSmoke;}
                foreach(var box in new[]{nameBox,hexBox}){box.BackColor=right.BackColor;box.Fill=Color.FromArgb(31,34,37);right.Controls.Add(box);}
        nameBox.Controls.Add(name);hexBox.Controls.Add(hex);hexBox.Controls.Add(swatch);
        name.BorderStyle=hex.BorderStyle=BorderStyle.None;name.BackColor=hex.BackColor=nameBox.Fill;
        divider.BackColor=Color.FromArgb(54,59,67);right.Controls.Add(divider);add.EditorIcon=1;remove.EditorIcon=2;add.Text="Add color";remove.Text="Remove color";swatch.SizeChanged+=delegate{if(swatch.Width>4 && swatch.Height>4)using(var path=Finish.Round(swatch.ClientRectangle,4)){var old=swatch.Region;swatch.Region=new Region(path);if(old!=null)old.Dispose();}};swatch.Cursor=Cursors.Hand;swatch.Click+=delegate{hex.Focus();hex.SelectAll();};
        name.MaxLength=40;hex.MaxLength=7;name.AccessibleName="Preset name";hex.AccessibleName="Hex color";
        kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.FlatStyle=FlatStyle.Flat;kind.BackColor=Thermal.Ink;kind.ForeColor=Color.WhiteSmoke;
        kind.Items.AddRange(modes);kind.Items.Add("Built-in");kind.AccessibleName="Effect type";
        apply.Primary=true;list.Resize+=delegate{SizeRows();};
        power.Click+=delegate{Run(delegate{library.TogglePower();SyncPower();status.Text=Thermal.Read<string>("led")=="off"?"Lighting off. Brightness retained.":"Previous lighting restored.";});};
        add.Click+=delegate{stops.AddStop();};remove.Click+=delegate{stops.RemoveStop();};
        stops.Changed+=delegate{if(!loading){if(!fromPicker)picker.SelectColor(stops.Colors[stops.Index]);SyncHex();Edited();}};
        picker.Pick+=delegate(Color c){fromPicker=true;try{stops.UpdateColor(c);}finally{fromPicker=false;}};
        hex.TextChanged+=delegate{if(loading)return;string raw=hex.Text.TrimStart('#');int rgb;if(raw.Length==6 && int.TryParse(raw,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb)){
            hex.ForeColor=Color.WhiteSmoke;stops.UpdateColor(Color.FromArgb(unchecked((int)0xff000000)|rgb));
        }else{hex.ForeColor=Color.Salmon;Buttons();}};
        kind.SelectedIndexChanged+=delegate{if(!loading && draft!=null){if(kind.SelectedIndex==4){loading=true;kind.SelectedIndex=Array.IndexOf(modes,draft.Effect.Split(';')[0]);loading=false;return;}draft.Builtin=null;if(kind.SelectedIndex==1||kind.SelectedIndex==3){stops.Index=0;picker.SelectColor(stops.Colors[0]);SyncHex();}EnablePalette();Edited();Run(delegate{Activate(draft);});ShowEditor(true);}};
        name.TextChanged+=delegate{if(!loading)Edited();};brightness.ValueChanged+=delegate{
            if(loading || !brightness.Enabled)return;
            LightLibrary.SetLiveBrightness(brightness.Value);
            percent.Text=brightness.Value+"%";
            brightnessPending=true;brightnessSave.Stop();brightnessSave.Start();
        };
        Application.ThreadExit+=OnThreadExit;
        brightnessSave.Tick+=delegate{FlushBrightness();};
        save.Click+=delegate{Save(false);};create.Click+=delegate{Save(true);};
        apply.Click+=delegate{Run(delegate{ReadDraft();if(!PendingColor())return;library.Apply(draft);confirmedColors[draftKey]=Palette(draft.Effect);Buttons();SyncPower();status.Text=Thermal.Read<string>("led")=="off"?"Applied. Lights will stay off until switched on.":"Lighting settings applied.";});};
        tips.SetToolTip(power,"Turn the physical light bar off or restore its previous settings.");
        tips.SetToolTip(stops,"Drag a middle stop. Use arrow keys to select a stop, or Shift + arrow to move it.");
        tips.SetToolTip(create,"Create a personal preset. Up to 10 can be saved.");
        Resize+=delegate{Arrange();};
        right.Controls.AddRange(new Control[]{back,looks});
        right.Controls.AddRange(new Control[]{list,apply,status});
        left.Controls.AddRange(new Control[]{briLabel,percent,brightness,power});
        brightness.BackColor=left.BackColor=Thermal.Ink;
        delete.FlatAppearance.BorderSize=0;right.Controls.Add(delete);
        delete.Click+=delegate{
            var item=library.Presets.FirstOrDefault(v=>v.Id==draft.Id && !v.Starter);
            if(item==null || MessageBox.Show(FindForm(),"Delete “"+item.Name+"”?","Delete preset",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Run(delegate{library.Delete(item.Id);drafts.Remove(Key(item));confirmedColors.Remove(Key(item));draftKey=null;dirty=false;SelectDraft(defaults[0]);ShowEditor(false);status.Text="Preset deleted.";});
        };
        for(int i=0;i<modes.Length;i++){int index=i;styles[i]=new ActionButton(modes[i]);right.Controls.Add(styles[i]);styles[i].Click+=delegate{kind.SelectedIndex=index;};}
        back.Click+=delegate{ShowEditor(false);};
        pad.ReadFrame=PreviewFrame;
        SelectDraft(defaults[0]);ShowEditor(false);pad.Render();
        VisibleChanged+=delegate{if(Visible){ShowEditor(false);Arrange();SyncPower();pad.Render();refresh.Start();}else{refresh.Stop();FlushBrightness();}};
        refresh.Tick+=delegate{SyncPower();pad.Render();};
        if(Visible)refresh.Start();
    }
    Label LabelOn(Control parent,string text,float size){var label=Thermal.Label(text,size,Color.WhiteSmoke);parent.Controls.Add(label);return label;}
    void OpenEditor(){
        string original=draft.Builtin;
        if(!String.IsNullOrEmpty(original)){
            int style=original=="breath"?1:original=="spectrum"||original=="rainbow"?2:original=="static"?3:0;
            kind.SelectedIndex=style;
            status.Text="Custom "+modes[style].ToLowerInvariant()+" based on "+draft.Name+".";
        }
        ShowEditor(true);
    }
    void ShowEditor(bool show){
        editing=show;
        foreach(Control c in new Control[]{nameLabel,nameBox,gradLabel,kind,stops,picker,divider,hexLabel,hexBox,add,remove,save,create,back})c.Visible=show;
        looks.Visible=false;
        list.Visible=!show;
        save.Visible=show && draft.Id!=Guid.Empty && !draft.Starter;create.Text=draft.Id==Guid.Empty?"Save preset":"Save as new";
        delete.Visible=show && library.Presets.Any(p=>p.Id==draft.Id && !p.Starter);
        kind.Visible=false;for(int i=0;i<styles.Length;i++){styles[i].Visible=show;styles[i].Selected=i==kind.SelectedIndex;styles[i].Invalidate();}
        bool solid=kind.SelectedIndex==3;
        if(show && solid){gradLabel.Visible=stops.Visible=add.Visible=remove.Visible=false;}
        title.Text=show?(solid?"Static color":"Edit colors"):"Effect library";
        Arrange();
    }
    void Arrange(){
        if(library==null||Width<2||Height<2)return;
        int gap=Math.Max(10,Width/83);
        bool stacked=Width<1000;
        int top=stacked?204:0;
        int body=Math.Max(526,Height-top-2*gap);
        int fullHeight=top+body+2*gap;
        int usable=Width-(fullHeight>Height?SystemInformation.VerticalScrollBarWidth:0);
        content.SetBounds(0,AutoScrollPosition.Y,usable,fullHeight);
        int w=stacked?usable-2*gap:(usable-3*gap)*47/100;
        left.SetBounds(gap,3,w,stacked?top-gap:body);
        right.SetBounds(stacked?gap:w+gap*2,stacked?top:5,stacked?w:usable-w-3*gap,body);
        int h=body,rw=right.Width;
        int margin=Math.Max(14,Math.Min(26,rw/20)),inner=rw-2*margin;
        int controlsLeft=stacked?w*43/100:18,controlWidth=w-controlsLeft-16;
        int previewHeight=stacked?left.Height:Math.Min((int)(w*.59),left.Height-170);
        pad.SetBounds(0,0,stacked?controlsLeft-12:w,previewHeight);
        int controlsY=stacked?9:previewHeight+12;
        power.SetBounds(controlsLeft,controlsY,130,27);
        briLabel.SetBounds(controlsLeft,controlsY+39,controlWidth/2,20);percent.SetBounds(controlsLeft+controlWidth-58,controlsY+39,58,20);
        brightness.SetBounds(controlsLeft,controlsY+61,controlWidth,24);
        apply.SetBounds(rw-margin-132,h-76,132,33);status.SetBounds(margin,h-40,inner,30);
        Finish.FontAt(power,13);Finish.FontAt(apply,14,true);Finish.FontAt(briLabel,14);Finish.FontAt(percent,14);
        title.SetBounds(margin,12,Math.Max(120,inner-100),35);
        back.SetBounds(rw-margin-72,15,72,29);
        if(!editing){
            list.SetBounds(margin,57,inner,Math.Max(100,h-150));list.BackColor=right.BackColor;
            Finish.FontAt(title,24,true);
        }else{
            Finish.FontAt(title,21,true);Finish.FontAt(name,15);Finish.FontAt(hex,14);
            foreach(var label in new[]{nameLabel,gradLabel,hexLabel})Finish.FontAt(label,12);
            nameLabel.SetBounds(margin,56,inner,18);nameBox.SetBounds(margin,78,inner,30);
            name.SetBounds(9,(30-name.PreferredHeight)/2,inner-18,name.PreferredHeight);
            int segment=Math.Min(94,(inner-12)/4);
            for(int i=0;i<styles.Length;i++){if(styles[i]==null)continue;styles[i].SetBounds(margin+i*(segment+4),119,segment,26);Finish.FontAt(styles[i],12);}
            bool solid=kind.SelectedIndex==3;
            gradLabel.SetBounds(margin,159,inner,18);stops.SetBounds(margin,182,inner,41);
            int py=solid?166:239,pw=Math.Min(224,inner*47/100),hx=margin+pw+18,hw=inner-pw-18;
            picker.SetBounds(margin,py,pw,112);divider.Visible=false;
            hexLabel.SetBounds(hx,py,hw,17);hexBox.SetBounds(hx,py+21,Math.Min(hw,182),30);
            swatch.SetBounds(8,7,22,16);hex.SetBounds(38,(30-hex.PreferredHeight)/2,hexBox.Width-44,hex.PreferredHeight);
            int half=Math.Min(85,(hw-4)/2);add.Text="Add";remove.Text="Remove";
            add.SetBounds(hx,py+65,half,28);remove.SetBounds(add.Right+4,py+65,half,28);
            Finish.FontAt(add,12);Finish.FontAt(remove,12);
            Finish.FontAt(save,13);Finish.FontAt(create,13);Finish.FontAt(back,13);Finish.FontAt(apply,13,true);
            int actionY=py+133;save.SetBounds(margin,actionY,99,30);
            create.SetBounds(save.Visible?save.Right+6:margin,actionY,107,30);apply.SetBounds(rw-margin-112,actionY,112,30);
            status.SetBounds(margin,actionY+35,inner,26);
            delete.SetBounds(margin,h-37,105,26);Finish.FontAt(delete,12);
        }
        SizeRows();list.PerformLayout();AutoScrollMinSize=new Size(0,fullHeight);PerformLayout();
    }
    void Run(Action a){try{a();}catch(Exception e){status.Text=e.GetBaseException().Message;tips.SetToolTip(status,status.Text);}}
    static string Key(LightPreset p){return p.Id!=Guid.Empty?p.Id.ToString():"default:"+p.Name;}
    void SelectDraft(LightPreset p){
        if(dirty && draftKey!=null)drafts[draftKey]=draft.Copy();
        if(draftKey!=Key(p))previewClock.Restart();
        originalPreset=p.Copy();draftKey=Key(p);if(!confirmedColors.ContainsKey(draftKey))confirmedColors[draftKey]=Palette(p.Effect);LightPreset cached;bool restored=drafts.TryGetValue(draftKey,out cached);if(restored)p=cached;
        loading=true;draft=p.Copy();string[] data=p.Effect.Split(';');name.Text=p.Name;speed=int.Parse(data[1]);
        kind.SelectedItem=String.IsNullOrEmpty(p.Builtin)?data[0]:"Built-in";stops.LoadStops(data[3]);if(data[0]=="Static" || data[0]=="Breathing"){stops.Index=0;stops.Colors[0]=ColorTranslator.FromHtml("#"+data[2]);}
        picker.SelectColor(stops.Colors[stops.Index]);brightness.Value=Math.Max(0,Math.Min(100,Thermal.Read<int>("bri")));percent.Text=brightness.Value+"%";
        loading=false;SyncHex();EnablePalette();dirty=restored;status.Text=restored?"Draft restored.":"";
        Rows();SyncPower();
    }
    readonly System.Diagnostics.Stopwatch previewClock=System.Diagnostics.Stopwatch.StartNew();
    readonly byte[] darkFrame=new byte[3];
    string parsedEffect;
    object previewEffect;
    static byte[] Frame(string method,params object[] args){return (byte[])Thermal.Call(method,args);}

    byte[] PreviewFrame(){
        int level=brightness.Value;
        if(draft==null || !power.IsOn || level==0)return darkFrame;
        double ms=previewClock.Elapsed.TotalMilliseconds;
        if(String.IsNullOrEmpty(draft.Builtin)){
            if(parsedEffect!=draft.Effect){
                var type=Thermal.Engine.GetNestedType("CustomEffect",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);
                previewEffect=type.GetMethod("Parse",(System.Reflection.BindingFlags)60).Invoke(null,new object[]{draft.Effect});
                parsedEffect=draft.Effect;
            }
            return previewEffect==null?darkFrame:Frame("RenderCustomEffect",previewEffect,ms,level);
        }
        double temp=Math.Max(Thermal.Read<int>("curCpu"),Thermal.Read<int>("curGpu"));
        string mode=draft.Builtin;
        string tint=(string)Thermal.Call("EffectColor",mode);
        byte[] color=String.IsNullOrEmpty(tint)?null:Frame("HexTo3",tint);
        byte[] frame;
        switch(mode){
            case "rainbow":case "spectrum":frame=Frame("RainbowFrame",(ms/16)%360,level,mode=="spectrum");break;
            case "wave":frame=Frame("WaveFrame",ms/16,temp,level);break;
            case "level":frame=Frame("LevelFrame",temp,level);break;
            case "loadmeter":frame=Frame("LoadMeterFrame",Thermal.Read<double>("cpuLoad"),Thermal.Read<double>("gpuLoad"),temp,level);break;
            case "breath":
                var rgb=color??Frame("HexTo3",(string)Thermal.Call("ColorName",Thermal.Read<string>("ledColor")));
                return Frame("BreathFrame",ms,temp,rgb[0],rgb[1],rgb[2],level);
            default:frame=Frame("HeatmapFrame",temp,level);break;
        }
        if(color!=null)Thermal.Call("TintFrame",frame,color,mode,ms);
        return frame;
    }
    void EnablePalette(){
        bool edit=String.IsNullOrEmpty(draft.Builtin);stops.Enabled=edit && kind.SelectedIndex!=1 && kind.SelectedIndex!=3;picker.Enabled=hex.Enabled=edit;
        if(!edit)tips.SetToolTip(kind,"Choose an effect type to customize the colors.");else tips.SetToolTip(kind,"Animation style");
        Buttons();
    }
    void SyncHex(){bool prior=loading;loading=true;swatch.BackColor=stops.Colors[stops.Index];hex.Text="#"+Stops.Hex(stops.Colors[stops.Index]);hex.ForeColor=Color.WhiteSmoke;loading=prior;Buttons();}
    void Edited(){
        ReadDraft();
        dirty=draft.Name!=originalPreset.Name || draft.Builtin!=originalPreset.Builtin || !String.Equals(draft.Effect,originalPreset.Effect,StringComparison.OrdinalIgnoreCase);
        if(!dirty)drafts.Remove(draftKey);
        status.Text=dirty?"Unsaved edits":"";
        Buttons();
    }
    void ReadDraft(){
        draft.Name=name.Text.Trim();draft.Brightness=brightness.Value;
        draft.Effect=(kind.SelectedIndex==4?draft.Effect.Split(';')[0]:(kind.SelectedItem??"Wave"))+";"+speed+";"+Stops.Hex(stops.Colors[0])+";"+stops.Serialize();
        percent.Text=brightness.Value+"%";
    }
    void OnThreadExit(object sender,EventArgs args){FlushBrightness();}
    internal void FlushBrightness(){
        if(!brightnessPending)return;
        brightnessSave.Stop();
        brightnessPending=!(bool)Thermal.Call("SaveConfig");
        if(brightnessPending)status.Text="Brightness changed, but could not be saved.";
    }
    void SyncPower(){bool on=Thermal.Read<string>("led")!="off";string caption=on?"Lights on":"Lights off";brightness.Enabled=on;
        int live=Thermal.Read<int>("bri");
        if(!loading && brightness.Value!=live && live>=0 && live<=100){loading=true;try{brightness.Value=live;}finally{loading=false;}percent.Text=live+"%";}
        briLabel.ForeColor=percent.ForeColor=on?Color.WhiteSmoke:Color.Gray;
        if(power.Text!=caption){power.Text=caption;power.IsOn=on;power.AccessibleDescription=caption;power.Invalidate();}}
    void Buttons(){if(draft==null)return;bool valid=hex.ForeColor!=Color.Salmon || !hex.Enabled;
        save.Enabled=dirty && valid && library.Presets.Any(p=>p.Id==draft.Id);create.Enabled=valid && library.PersonalCount<10;apply.Visible=PendingColor() && valid;apply.Enabled=apply.Visible;
        remove.Enabled=stops.Enabled && stops.Index>0 && stops.Index<stops.Colors.Count-1;add.Enabled=stops.Enabled && stops.Colors.Count<16;
        tips.SetToolTip(create,library.PersonalCount==10?"Delete a preset to free a slot.":"Save to a new preset slot.");
    }
    void Save(bool copy){Run(delegate{
        ReadDraft();var p=draft.Copy();
        if(copy && library.Presets.Any(v=>String.Equals(v.Name,p.Name,StringComparison.OrdinalIgnoreCase))){
            string stem=p.Name.Substring(0,Math.Min(32,p.Name.Length));int n=1;
            do{p.Name=stem+" copy"+(n>1?" "+n:"");n++;}while(library.Presets.Any(v=>String.Equals(v.Name,p.Name,StringComparison.OrdinalIgnoreCase)));
        }
        string priorPalette=confirmedColors[draftKey];library.Save(p,copy);confirmedColors[Key(p)]=priorPalette;if(!copy){drafts.Remove(draftKey);dirty=false;}SelectDraft(p);ShowEditor(true);status.Text="Preset saved.";
    });}
    void SizeRows(){
        int width=Math.Max(1,list.ClientSize.Width-4),cols=Math.Max(1,Math.Min(3,(width+8)/134));
        int tile=(width-(cols-1)*8)/cols,index=0,y=2,offset=list.AutoScrollPosition.Y;
        foreach(Control c in list.Controls){
            if(c is Label){
                y+=(index+cols-1)/cols*68+(index==0?0:14);index=0;
                c.SetBounds(2,y+offset,width,25);y+=32;
            }else{c.SetBounds(2+index%cols*(tile+8),y+index/cols*68+offset,tile,60);Finish.FontAt(c,14);index++;}
        }
        list.AutoScrollMinSize=new Size(0,y+(index+cols-1)/cols*68+3);
    }
    void Rows(){
        int scroll=-list.AutoScrollPosition.Y;
        list.SuspendLayout();while(list.Controls.Count>0)list.Controls[0].Dispose();
        foreach(bool personal in new[]{false,true}){
        var heading=LabelOn(list,personal?"My presets   "+library.PersonalCount+" / 10":"Built-in presets",11);
        Finish.FontAt(heading,15,true);
        var entries=personal?library.Presets.Where(p=>!p.Starter):defaults.Concat(Enumerable.Range(0,builtins.Length-1).Select(Factory)).Concat(library.Presets.Where(p=>p.Starter));
        foreach(var item in entries){
            var b=new PresetRow(item,Key(item)==draftKey);
            tips.SetToolTip(b.Pencil,personal?"Edit preset":"Customize and save to My presets");
            b.Pencil.Click+=delegate{SelectDraft(item);OpenEditor();};
            b.Click+=delegate{Run(delegate{SelectDraft(item);Activate(draft);ShowEditor(item.Id==Guid.Empty && item.Name=="Static");status.Text=PendingColor()?"Color edit pending.":"";});};
            list.Controls.Add(b);
        }
        }list.ResumeLayout();SizeRows();list.AutoScrollPosition=new Point(0,scroll);Buttons();
    }
    protected override void Dispose(bool disposing){if(disposing){Application.ThreadExit-=OnThreadExit;FlushBrightness();brightnessSave.Dispose();refresh.Dispose();tips.Dispose();}base.Dispose(disposing);}
}
