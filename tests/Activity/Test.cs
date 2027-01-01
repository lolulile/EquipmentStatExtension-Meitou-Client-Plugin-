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
Order.Install(new Harmony("ese.10O"),Console.WriteLine);
var gear=new Dictionary<string,Lolu.ESE.Effect[]>();
var eq=new EquipmentSystem(gear,_=>{});
var w=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{eq});
var c=new CharacterCold{Stats=new(),Inventory=new(),Medical=new MedicalState([]),Race=new RaceData(),IsPlayer=true,Fighter=new Fighter(null)};
var id=w.Characters.Spawn(new CharacterHot(),c,0);
w.RunTick(false);
void Near(float x,float y){if(!float.IsFinite(x)||Math.Abs(x-y)>.0001f)throw new Exception($"{x} != {y}");}

var prod=AccessTools.Method(typeof(Meitou.Simulation.Production.ProductionSystem),"Effective");
var codes=new[]{"en_GB", "ja_JP", "zh_CN", "de_DE", "fr_FR", "ru_RU", "pt_BR", "es_ES", "ko_KR"};
foreach(var lang in codes){
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=lang});
int langIndex=Array.IndexOf(codes,lang);
if(EseText.Current!=langIndex||EseText.Code(lang.Replace('_','-'))!=langIndex||EseText.Code("it_IT")!=0)throw new Exception("language selection");
var effects=Enumerable.Range(0,27).Select(i=>new Lolu.ESE.Effect(i,7,1.1f)).ToArray();
var sp=new Special(FcsRecordType.Crossbow,new Vector4(.3f),.5f,2,.25f,1.5f,.1f,.4f);
var labels=Tips.ItemRows(effects,sp,langIndex==1,"Weight").Select(row=>row.Label).ToArray();
if(labels.Length!=37||labels.Distinct().Count()!=37||labels.Any(l=>l.Length>80||l.Contains("�")||!l.EndsWith(" (ESE)")))throw new Exception("invalid item rows "+lang+" "+string.Join(" ",labels));
Console.WriteLine("ITEM "+lang+" "+string.Join(" | ",labels));
foreach(var step in new[]{"off","on","dark","self","minus","remove"}){
var f=new Dictionary<string,float>();
foreach(var d in Catalog.All){c.Stats![d.Stat]=50;f[d.Add]=step=="minus"?-10:7;f[d.Mult]=step=="minus"?1:1.1f;}
c.Inventory!.Items.Clear();
gear["gear"]=Catalog.Read(f);
if(step!="off"&&step!="remove")c.Inventory.Items.Add(new ItemInstance{Record="gear",Type=FcsRecordType.Item,Section="belt"});
c.Medical!.Light=step=="dark"?0:1;
eq.Schedule(w);
foreach(var st in new[]{S.Athletics,S.Swimming,S.Labouring,S.Science,S.Farming,S.Cooking,S.SmithingWeapon,S.SmithingArmour,S.SmithingBow,S.Engineering,S.Medic,S.Robotics,S.Lockpicking,S.Turrets,S.Crossbows}){
c.TreatTarget=step=="self"?id:CharacterId.None;
c.UseSkill(st==S.Athletics||st==S.Swimming?S.None:st,w.Tick);
c.WaterState=(byte)(st==S.Swimming?3:0);
c.SwimSpeed=Speed.Swim(c.Race!,c.Stats!,c.Medical,1);
 var hud=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w,[id,c,c.Medical,c.Race,c.Stats,new CharacterHot{Velocity=new Vector3(20,0,0),MaxSpeed=Speed.RunValue(c.Race!,c.Stats!)},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])!;
 var active=hud.Skill??throw new Exception("missing HUD");
 var ui=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.HudPanels"),"SkillLine");
 var row=ui.Invoke(null,[active,Activator.CreateInstance(ui.GetParameters()[1].ParameterType)])!;
 var shown=(string)AccessTools.Property(row.GetType(),"Value").GetValue(row)!;
 var rows=((IEnumerable<(string,string)>)AccessTools.Property(row.GetType(),"TooltipRows").GetValue(row)!).ToArray();

Plugin.Settings.ShowEseLabel=false;
var hiddenRow=ui.Invoke(null,[active,Activator.CreateInstance(ui.GetParameters()[1].ParameterType)])!;
var hiddenRows=(IEnumerable<(string,string)>)AccessTools.Property(hiddenRow.GetType(),"TooltipRows").GetValue(hiddenRow)!;
if(!hiddenRows.SequenceEqual(rows.Select(r=>(r.Item1.Replace(" (ESE)",""),r.Item2))))throw new Exception("hidden activity "+st);
Plugin.Settings.ShowEseLabel=true;
if(active.Stat!=st)throw new Exception(active.Stat.ToString());
var actual=st is S.SmithingWeapon or S.SmithingArmour or S.SmithingBow or S.Labouring or S.Science or S.Cooking or S.Farming?(float)prod.Invoke(null,[c,st])!:float.NaN;
bool has=step!="off"&&step!="remove";
if(rows.Count(r=>r.Item1.Contains("(ESE)"))!=(has?1:0)||rows[0].Item2!="50")throw new Exception(st+" tooltip");
if(has){
 var rowE=rows.Single(r=>r.Item1.Contains("(ESE)"));
 if(rowE.Item1!=EseText.Mod[langIndex]||rowE.Item2!=(step=="minus"?"#bf4834-10":"#a8b7741.10x #a8b774+7"))throw new Exception(rowE.ToString());
}
float raw=!has?50:step=="minus"?40:62;
if(st==S.Swimming){
 Near(active.Value,c.SwimSpeed);Near(active.Swim!.Value.MaxSpeed,Speed.SwimBase(c.Race!,c.Stats!));
 if(shown!=rows[^1].Item2)throw new Exception(shown);
}else if(st==S.Athletics){Near(active.Value,raw);Near(active.Athletics!.Value.MaxSpeed,Speed.RunValue(c.Race!,c.Stats!));}
else{
 float expected=float.IsFinite(actual)?actual:st switch{
 S.Turrets or S.Crossbows=>StatGetter.Get(c,st,false),
 S.Lockpicking=>Meitou.Simulation.Locks.Lockpicking.Skill(c),
 S.Medic or S.Robotics=>raw*(step=="self"?.8f:1),
 _=>raw};
 Near(active.Terms!.Value.Total,expected);Near(active.Value,MathF.Round(expected));
 if(shown!=rows[^1].Item2||shown!=((int)active.Value).ToString())throw new Exception(st+" "+shown);
 if(step=="self"&&st is S.Medic or S.Robotics&&rows[^2].Item2!="0.80x")throw new Exception("self");
 if(step=="dark"&&float.IsFinite(actual))Near(actual,31.0625f);
}
if(step=="self"&&st==S.Medic&&rows[^2].Item1!=EseText.Self[langIndex])throw new Exception("self label");
if(langIndex<2)Console.WriteLine($"{lang} {step} {st} shown={shown} work={actual} panel={hud.EffectiveSkills[(int)st]} total={active.Terms?.Total} ese={rows.Count(r=>r.Item1.Contains("(ESE)"))} "+string.Join(" ",rows));
}}}
Console.WriteLine("PASS STEP 10-O-1 activity HUD 810 cases + 333 item labels (9 locales)");
