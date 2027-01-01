using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Aggro;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Fcs;
using S=Meitou.Data.Gameplay.Bodies.StatsEnumerated;
using Lolu.ESE;
using System.Numerics;
Order.Install(new Harmony("ese.10L"),Console.WriteLine);
var gear=new Dictionary<string,Lolu.ESE.Effect[]>();
var eq=new EquipmentSystem(gear,_=>{});
var w=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{eq});
var c=new CharacterCold{Stats=new(),Inventory=new(),Medical=new MedicalState([]),Race=new RaceData(),IsPlayer=true,Orders=CharacterOrders.Sneak};
var id=w.Characters.Spawn(new CharacterHot(),c,0);
w.RunTick(false);
void Near(float x,float y){if(!float.IsFinite(x)||Math.Abs(x-y)>.0001f)throw new Exception($"{x} != {y}");}
foreach(string lang in new[]{"ja_JP","en_GB"}){
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=lang});
foreach(float b in new[]{50f,50.5f})foreach(int step in new[]{0,1,2,3,4,5}){
var f=new Dictionary<string,float>();
foreach(var d in Catalog.All){c.Stats![d.Stat]=b;f[d.Add]=step==1?7:step==2?-10:step==3?70:step==4?-80:0;f[d.Mult]=step==1?1.1f:1;}
c.Fighter=new Fighter(null,backpackStealth:1f);
c.Inventory!.Items.Clear();
gear["gear"]=Catalog.Read(f);
if(step>0&&step<5)c.Inventory.Items.Add(new ItemInstance{Record="gear",Type=FcsRecordType.Item,Section="belt"});
eq.Schedule(w);
 var hud=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w,[id,c,c.Medical,c.Race,c.Stats,new CharacterHot{MaxSpeed=30},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])!;
 var before=(IReadOnlyList<float>)AccessTools.Method(typeof(World),"AllSkillsOf").Invoke(null,[c,c.Stats])!;
 var snap=new CharacterSnapshot(id,null,Vector3.Zero,0,[]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"AllSkills").Invoke(snap,[before]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[hud]);
 Plugin.Settings.ShowEseLabel=false;
 var hiddenHud=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w,[id,c,c.Medical,c.Race,c.Stats,new CharacterHot{MaxSpeed=30},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])!;
 if(hiddenHud.Stats.Count!=hud.Stats.Count)throw new Exception("HUD count");
 foreach(var (a,z) in hud.Stats.Zip(hiddenHud.Stats))
  if(!z.Tip.SequenceEqual(a.Tip.Select(r=>(r.Key.Replace(" (ESE)",""),r.Value))))throw new Exception("HUD "+a.Stat);
 Plugin.Settings.ShowEseLabel=true;
 Plugin.Settings.UseEseTextColors=false;
 var nativeHud=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w,[id,c,c.Medical,c.Race,c.Stats,new CharacterHot{MaxSpeed=30},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])!;
 Plugin.Settings.UseEseTextColors=true;
 foreach(var (orig,native) in hud.Stats.Zip(nativeHud.Stats)){
  if(orig.Tip.Count!=native.Tip.Count)throw new Exception("colors changed count");
  for(int r=0;r<orig.Tip.Count;r++){
   var (key,value)=orig.Tip[r];
   if(key.Contains("(ESE)")){
    if(native.Tip[r].Value!=value.Replace("#bf4834","#59231a"))throw new Exception("modifier ink");
    if(native.Tip[r+1].Value.Contains('#'))throw new Exception("total ink");
   }
  }
 }
 var reader=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.Hud.MeitouStatsWindow"),"ReadStat");
foreach(var d in Catalog.All){
 var detail=((float BaseVal,int BaseInt,int Delta,float XpFrac,float RaceMult))reader.Invoke(null,[snap,d.Stat])!;

float expected=step switch{1=>b*1.1f+7,2=>b-10,3=>b+70,4=>0,_=>b};
if(d.Stat==S.Stealth)expected=Math.Min(100,expected);
var tip=(string?)AccessTools.Method(reader.DeclaringType,"HudLineTip").Invoke(null,[snap,d.Stat]);
var method=AccessTools.Method(reader.DeclaringType,"HudLineTip");
string? ReadTip()=>(string?)method.Invoke(null,[snap,d.Stat]);
if(tip!=ReadTip())throw new Exception("repeat mismatch");
Plugin.Settings.ShowEseLabel=false;
AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[hiddenHud]);
if(ReadTip()!=tip?.Replace(" (ESE)","")||ReadTip()!=tip?.Replace(" (ESE)",""))throw new Exception("hidden detail "+d.Stat);
Plugin.Settings.ShowEseLabel=true;
AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[hud]);
if(ReadTip()!=tip)throw new Exception("restore detail");
Plugin.Settings.UseEseTextColors=false;
AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[nativeHud]);
var nativeTip=ReadTip();
AccessTools.Field(typeof(Order),"detailSlots").SetValue(null,null);
if(nativeTip!=ReadTip()||nativeTip?.Contains("#bf4834")==true)throw new Exception("stale detail color "+d.Stat);
Plugin.Settings.UseEseTextColors=true;
AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[hud]);
if(tip!=ReadTip())throw new Exception("restore color");
if(step==1){
 var field=AccessTools.Field(typeof(Order),"detailSlots");
 foreach(string code in new[]{"ja_JP","en_GB","zh_CN","de_DE","fr_FR","ru_RU","pt_BR","es_ES","ko_KR",lang}){
  Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=code});
  var cached=ReadTip();
  field.SetValue(null,null);
  var fresh=ReadTip();
  if(cached!=fresh||fresh!=ReadTip())throw new Exception("language mismatch "+code+" "+d.Stat);
 }
 if(ReadTip()!=tip)throw new Exception("language restore");
}
int count=(tip??"").Split("(ESE)").Length-1;
if(count!=(step>0&&step<5?1:0))throw new Exception($"{step} {d.Stat} count={count} {tip}");
if(count==1&&d.Stat==S.Stealth&&!tip!.EndsWith("\t"+(int)expected))throw new Exception(tip);
Near(detail.BaseVal,b);Near(detail.BaseInt,50);Near(detail.XpFrac,b-50);
Near(detail.Delta,MathF.Floor(expected)-50);Near(c.Stats.Stored(d.Stat),b);
Near(hud.EffectiveSkills[(int)d.Stat],expected);
}
Console.WriteLine($"PASS 27 skills base={b} step={step} XP={b-50}");
}
}
Console.WriteLine("PASS STEP 11-C cache, language switching, tooltips ja/en, stats, delta, XP, floor, stealth cap, removal");
