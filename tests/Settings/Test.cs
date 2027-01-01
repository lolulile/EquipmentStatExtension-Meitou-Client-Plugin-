using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation.Population;
using Meitou.Localisation;
using System.Reflection;
using System.Text.Json;

const string id="Lolu_ESE_Meitou";
var (lang,mode,file)=(args[0],args[1],Path.GetFullPath(args[2]));
if(Path.GetFileName(file)!="meitou.user.json" || !file.StartsWith(Path.GetFullPath("tests/Settings/obj")+Path.DirectorySeparatorChar)) throw new Exception("Use isolated test directory");
void Check(bool ok,string note){if(!ok)throw new Exception(note);}
Loc.Use(GameLanguage.English with {Code=lang});
var type=typeof(ModHost).Assembly.GetType("Meitou.Game.Host.UserConfig",true)!;
var load=type.GetMethod("Load",BindingFlags.Static|BindingFlags.NonPublic,null,[typeof(string),typeof(bool)],null)!;
object Read()=>load.Invoke(null,[file,false])!;
Dictionary<string,Dictionary<string,string>> Data(object o)=>(Dictionary<string,Dictionary<string,string>>)type.GetProperty("ModSettings")!.GetValue(o)!;
var config=Read();
var saved=Data(config);
var dir=Path.GetFullPath("artifacts/"+id);
var path=Path.Combine(dir,id+".mod");
var manifest=CodeModManifest.Read(Path.Combine(dir,"meitou.json"));
Check(manifest.Id==id && manifest.Entry=="Lolu.ESE.Plugin" && manifest.Version==new CodeModVersion(0,0,45) && manifest.ApiVersion==11 && manifest.Assemblies.Single()==id+".dll","manifest");
Check(FcsReader.ReadFile(path).Records.Count==0,"mod records");
var order=new LoadOrder();
order.Entries.Add(new(id+".mod",path));
var db=GameDatabase.Load(order);
var pop=new PopulationData {Db=db,Factions=[],Sites=[]};
var host=ModHost.Load(new ModHostOptions([new ModInfo(id,path,ModSource.Local)],db,pop,()=>null,
    SavedSettings:k=>saved.GetValueOrDefault(k),GameVersion:new CodeModVersion(0,57,0)));
Check(host.Mods.Count==1 && host.Mods[0].Instance?.GetType().FullName==manifest.Entry,"Load failed "+string.Join(" | ",host.Notices));
var plugin=host.Mods[0].Instance!.GetType();
var options=plugin.GetProperty("Settings")!.GetValue(null)!;
var group=host.Settings.Single();
var keys=new[]{"ShowEseLabel","UseEseTextColors"};
Check(group.ModId==id && group.Settings.Select(s=>s.Key).SequenceEqual(keys) && group.Settings.All(s=>s.Kind==ModSettingKind.Switch),"group");
var texts=(ModTranslations)typeof(ModSettingsGroup).GetProperty("Texts",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(group)!;
var labels=group.Settings.Select(s=>texts.Tr(s.Label)).ToArray();
var english=new[]{"Show (ESE) labels","Use ESE text colors"};
if(lang is "en_GB" or "it_IT")Check(labels.SequenceEqual(english),"fallback");
else Check(labels.Distinct().Count()==2 && labels.All(s=>!english.Contains(s)&&!string.IsNullOrWhiteSpace(s)&&!s.Contains('�')),"translations");
if(lang=="ja_JP")Check(labels.SequenceEqual(["(ESE)を表示する","ESE独自の文字色を使用する"]),"Japanese");
void State(string bits){
 var ink=plugin.Assembly.GetType("Lolu.ESE.TextColors",true)!.GetMethod("Ink",BindingFlags.NonPublic|BindingFlags.Static)!;
 Check(Equals(ink.Invoke(null,[false]), bits[1]=='1'?"#bf4834":"#59231a"),"loaded color");
 var text=plugin.Assembly.GetType("Lolu.ESE.EseText",true)!;
 var suffix=text.GetProperty("Suffix",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null);
 var title=text.GetMethod("Label",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,["装備補正 (ESE):"]);
 Check(Equals(suffix,bits[0]=='1'?" (ESE)":"") && Equals(title,bits[0]=='1'?"装備補正 (ESE):":"装備補正:"),"loaded label");
 Check(group.Settings[0].Label.Contains("(ESE)"),"option text");

 for(int i=0;i<2;i++){
  bool value=bits[i]=='1';
  Check(Equals(group.Settings[i].Get(),value)&&Equals(options.GetType().GetProperty(keys[i])!.GetValue(options),value),"value "+keys[i]);
 }
}
int changes=0;
group.Changed+=s=>{type.GetMethod("KeepModSetting")!.Invoke(config,[s]);changes++;};
void Save(string bits){
 State(bits);
 type.GetMethod("Save")!.Invoke(config,null);
 var after=Data(Read());
 Check(after["Control"]["Other"]=="keep","unrelated");
 var map=after.GetValueOrDefault(id);
 Check((map==null)==(bits=="11"),"default group");
 for(int i=0;i<2;i++) Check(map?.GetValueOrDefault(keys[i])==(bits[i]=='1'?null:"false"),"serialized "+keys[i]);
}
if(mode=="initial"){
 Check(!File.Exists(file),"fresh"); State("11");
 saved["Control"]=new(){{"Other","keep"}};
 foreach(string bits in new[]{"01","00","10","11","01"}){
  for(int i=0;i<2;i++)group.Settings[i].Set(bits[i]=='1');
  Save(bits);
 }
 Check(changes==5,"events");
}else if(mode=="reset"){
 State("01");group.Settings[0].Reset(); Save("11");Check(changes==1,"reset");
}else if(mode=="invalid"){
 saved[id]=new(){{keys[0],"not-a-bool"},{keys[1],"false"}};
 type.GetMethod("Save")!.Invoke(config,null);
}else State(mode);
Console.WriteLine($"PASS ModHost {lang} {mode} {string.Join(" / ",labels)} changes={changes}");
