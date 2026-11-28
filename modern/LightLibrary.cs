using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;

public sealed class LightPreset {
    public Guid Id;
    public string Name, Builtin, Effect;
    public int Brightness;
    public bool Starter;
    public LightPreset Copy(){return (LightPreset)MemberwiseClone();}
    public static LightPreset Create(string name,string colors){
        return new LightPreset{Id=Guid.NewGuid(),Name=name,Effect="Wave;50;"+colors.Substring(2,6)+";"+colors,Brightness=65};
    }
}
public sealed class LightLibrary {
    public int Version;
    public List<LightPreset> Presets=new List<LightPreset>();
    public string ResumeMode="wave";
    static readonly Guid Applied=new Guid("fa8d9dc1-a993-4ca8-b7bb-78bc20ce7a84");
    static string PathName {get{return Path.Combine(Path.GetDirectoryName((string)Thermal.Call("ConfigPath")),"lighting-presets.xml");}}
    internal static object Field(object o,string n){return o.GetType().GetField(n,(BindingFlags)60).GetValue(o);}
    static void Set(string name,object value){Thermal.Engine.GetField(name,(BindingFlags)60).SetValue(null,value);}
    static readonly XmlSerializer Xml=new XmlSerializer(typeof(LightLibrary));
    internal static LightLibrary Load(){
        if(File.Exists(PathName)){
            LightLibrary stored;using(var input=File.OpenRead(PathName))stored=(LightLibrary)Xml.Deserialize(input);
            if(stored.Version==0 && stored.Presets.Count>=3 && stored.Presets.Take(3).Select(p=>p.Name).SequenceEqual(new[]{"Aurora","Ice blue","Sunset"}))
                foreach(var starter in stored.Presets.Take(3))starter.Starter=true;
            stored.Version=1;return stored;
        }
        var result=new LightLibrary{Version=1};
        foreach(var old in Thermal.Read<Array>("savedEffects")){
            if((Guid)Field(old,"Id")==Applied)continue;
            var effect=Field(old,"Effect");
            result.Presets.Add(new LightPreset{Id=(Guid)Field(old,"Id"),Name=(string)Field(old,"Name"),
                Effect=(string)effect.GetType().GetMethod("Serialize",(BindingFlags)60).Invoke(effect,null),Brightness=(int)Field(old,"Brightness")});
        }
        if(result.Presets.Count==0){
            result.Presets.Add(LightPreset.Create("Aurora","0:8435FF,50:5271FF,100:18E5E0"));
            result.Presets.Add(LightPreset.Create("Ice blue","0:C9E8FF,100:00D9EB"));
            result.Presets.Add(LightPreset.Create("Sunset","0:ED40BD,50:FF7774,100:FFC444"));
            foreach(var starter in result.Presets)starter.Starter=true;
        }
        return result;
    }
    internal void Persist(){
        string tmp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){Xml.Serialize(f,this);f.Flush(true);}
            if(File.Exists(PathName))File.Replace(tmp,PathName,null);else File.Move(tmp,PathName);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal int PersonalCount { get { return Presets.Count(p=>!p.Starter); } }
    internal void Save(LightPreset draft,bool create){
        string name=(draft.Name??"").Trim();
        if(!(bool)Thermal.Call("ValidEffectName",name))throw new ArgumentException("Enter a preset name of 1–40 characters.");
        if(create && PersonalCount>=10)throw new InvalidOperationException("Delete a preset to free a slot.");
        if(Presets.Any(p=>(create||p.Id!=draft.Id)&&String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Choose a different preset name.");
        var item=draft.Copy();item.Name=name;if(create){item.Id=Guid.NewGuid();item.Starter=false;}
        var next=new List<LightPreset>(Presets);
        if(create)next.Add(item);else{int index=next.FindIndex(p=>p.Id==item.Id);if(index<0)throw new ArgumentException("Choose a saved preset first.");next[index]=item;}
        Replace(next);draft.Id=item.Id;draft.Name=item.Name;draft.Starter=item.Starter;
    }
    void Replace(List<LightPreset> next){var before=Presets;Presets=next;try{Persist();}catch{Presets=before;throw;}}
    internal void Delete(Guid id){if(!Presets.Any(p=>p.Id==id && !p.Starter))throw new InvalidOperationException("Only personal presets can be deleted.");Replace(Presets.Where(p=>p.Id!=id).ToList());}
    static void Change(Action action){
        if(!(bool)Thermal.Call("SaveLightingChange",action))throw new IOException("Could not save the lighting settings.");
        Set("ledDirty",true);
    }
    internal void Apply(LightPreset draft){
        // Persist the full personal collection before the controller writes its active-effect snapshot.
        Persist();
        object effect=null;
        if(String.IsNullOrEmpty(draft.Builtin)){
            var type=Thermal.Engine.GetNestedType("CustomEffect",BindingFlags.NonPublic|BindingFlags.Public);
            effect=type.GetMethod("Parse",(BindingFlags)60).Invoke(null,new object[]{draft.Effect});
            if(effect==null)throw new ArgumentException("This gradient is incomplete.");
        }
        bool off=Thermal.Read<string>("led")=="off";
        string next=effect==null?draft.Builtin:"custom",previous=ResumeMode;
        if(off){ResumeMode=next;Persist();}
        try{Change(delegate {
            if(effect!=null){
                var old=Thermal.Read<Array>("savedEffects");
                var type=old.GetType().GetElementType();
                object active=Activator.CreateInstance(type,(BindingFlags)60,null,new object[]{Applied,"Applied lighting",effect,Thermal.Read<int>("bri")},null);
                // The native loader reads the first five entries. Keep the applied snapshot first.
                var entries=old.Cast<object>().Where(p=>(Guid)Field(p,"Id")!=Applied).ToList();entries.Insert(0,active);
                var array=Array.CreateInstance(type,entries.Count);for(int i=0;i<entries.Count;i++)array.SetValue(entries[i],i);
                Set("savedEffects",array);Set("selectedCustomId",Applied);
            }
            Set("led",off?"off":next);
        });}catch{if(off){ResumeMode=previous;Persist();}throw;}
    }
    internal static void SetLiveBrightness(int value){
        Thermal.Call("SetLightingBrightness",value);
        Set("ledDirty",true);
    }
    internal void TogglePower(){
        string mode=Thermal.Read<string>("led");
        if(mode!="off"){ResumeMode=mode;Persist();Change(delegate{Set("led","off");});}
        else{string restore=ResumeMode=="off"||String.IsNullOrEmpty(ResumeMode)?"wave":ResumeMode;
            Change(delegate{Set("led",restore);});}
    }
}
