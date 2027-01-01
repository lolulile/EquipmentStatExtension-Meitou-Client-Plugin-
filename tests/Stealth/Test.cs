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
void Probe(int b,float mult,float add,bool naked=false,bool remove=false){
 c.Stats![S.Stealth]=b;c.Fighter=naked?new Fighter(null):new Fighter(null,backpackStealth:1f);
 c.Inventory!.Items.Clear();eq.Schedule(w);
 float native=Orders.Stealth(c);
 var raw=b*(naked?1.2f:1);
 Near(native,Math.Clamp(raw/100,0,1));
 gear["gear"]=Catalog.Read(new Dictionary<string,float>{{"ese stealth mult",mult},{"ese stealth bonus",add}});
 if(!remove)c.Inventory.Items.Add(new ItemInstance{Record="gear",Type=FcsRecordType.Item,Section="belt"});
 else {mult=1;add=0;}
 eq.Schedule(w);
 float s=Orders.Stealth(c);
 Near(s,Math.Clamp((raw*mult+add)/100,0,1));
 Near(c.Stats.Stored(S.Stealth),b);
 Near(StatGetter.Get(c,S.Stealth,false),100*s);
 var hud=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w,[id,c,c.Medical,c.Race,c.Stats,new CharacterHot{MaxSpeed=30},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])!;
 var v=AggroSystem.SneakVisibility(Vector3.Zero,0,new Vector3(0,0,10),100,s);
 float noise=Orders.SneakNoise(s),hear=Orders.SneakHearChance(10,noise,s,true),speed=Orders.TopSpeed(30,c,true),spot=Orders.SpotSeconds(v,s,1);
 if(s==1){Near(v,.45f);Near(hear,0);Near(speed,30);Near(spot,3.25f);}
 var active=hud.Skill??throw new Exception("missing HUD");
 var ui=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.HudPanels"),"SkillLine");
 var row=ui.Invoke(null,[active,Activator.CreateInstance(ui.GetParameters()[1].ParameterType)])!;
 var shown=(string)AccessTools.Property(row.GetType(),"Value").GetValue(row)!;
 var rows=((IEnumerable<(string,string)>)AccessTools.Property(row.GetType(),"TooltipRows").GetValue(row)!).ToArray();
 Plugin.Settings.ShowEseLabel=false;
 var hidden=ui.Invoke(null,[active,Activator.CreateInstance(ui.GetParameters()[1].ParameterType)])!;
 var without=(IEnumerable<(string,string)>)AccessTools.Property(hidden.GetType(),"TooltipRows").GetValue(hidden)!;
 if(!without.SequenceEqual(rows.Select(r=>(r.Item1.Replace(" (ESE)",""),r.Item2))))throw new Exception("hidden stealth");
 Plugin.Settings.ShowEseLabel=true;
 bool has=mult!=1||add!=0;
 var before=(IReadOnlyList<float>)AccessTools.Method(typeof(World),"AllSkillsOf").Invoke(null,[c,c.Stats])!;
 var snap=new CharacterSnapshot(id,null,Vector3.Zero,0,[]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"AllSkills").Invoke(snap,[before]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(snap,[hud]);
 var reader=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.Hud.MeitouStatsWindow"),"ReadStat");
 var detail=((float BaseVal,int BaseInt,int Delta,float XpFrac,float RaceMult))reader.Invoke(null,[snap,S.Stealth])!;
 Near(detail.BaseVal,b);
 Near(detail.BaseInt+detail.Delta,MathF.Floor(hud.EffectiveSkills[(int)S.Stealth]));
 Near(hud.EffectiveSkills[(int)S.Stealth],s*100);
 Near(active.Base!.Value,b);Near(active.Stealth!.Value.Skill,b);Near(active.Stealth.Value.Total,active.Value);
 if(rows.Count(r=>r.Item1.Contains("(ESE)"))!=(has?1:0))throw new Exception("bad ESE count");
 if(has){
  var expected=(mult==1?"":(mult>1?"#a8b774":"#bf4834")+FormattableString.Invariant($"{mult:F2}x"))+(mult!=1&&add!=0?" ":"")+(add==0?"":(add>0?"#a8b774":"#bf4834")+FormattableString.Invariant($"{add:+0.##;-0.##;0}"));
  var key=Meitou.Localisation.Loc.Language.Code.StartsWith("ja")?"装備補正 (ESE):":"Equipment Modifier (ESE):";
  if(rows[^2]!=(key,expected))throw new Exception("bad ESE row "+rows[^2]);
  if(b==95&&add==25&&shown!="100 (+5)")throw new Exception(shown);
  if(b==100&&add==-25&&shown!="95 (-5)")throw new Exception(shown);
 }
 Console.WriteLine($"HUD {shown} panel={detail.BaseInt} delta={detail.Delta} "+string.Join(" ",rows));
 if(active.Stat!=S.Stealth)throw new Exception(active.Stat.ToString());
 Near(active.Value,has ? (int)MathF.Round(100*s,4) : (int)(100*s)); if(b==99&&add==1&&shown!="100 (+1)")throw new Exception(shown);
 float re=Math.Max(0,native*mult+add*.01f);
 Console.WriteLine($"base={b} nativeInput={raw:F2} mult={mult} add={add} RE_sameNativeInput={100*re:F2} stored={c.Stats.Stored(S.Stealth)} index={c.Stats[S.Stealth]:F2} panel={hud.EffectiveSkills[(int)S.Stealth]:F2} active={active.Value} hudBase={active.Base} total={active.Stealth?.Total} effective={s*100:F2} vision={v:F4} spot={spot:F4} noise={noise:F2} hearing={hear:F5} speed={speed:F3} tipSpeed={active.Stealth?.MaxSpeed}");
}
foreach(string language in new[]{"en_GB","ja_JP"}){
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=language});
foreach(int b in new[]{50,89,90,95,99,100,101,120})Probe(b,1,0);
Probe(95,1,5);Probe(95,1,25);Probe(95,1.1f,7);Probe(95,2,10);Probe(95,1,25,false,true);
Probe(100,1,0,true);Probe(100,1,-25,true);Probe(100,.5f,0,true);Probe(100,1,25,true);Probe(5,1,-10);
Probe(50,1.1f,7);Probe(99,1,1);Probe(95,1,25,false,true);
}
Console.WriteLine("PASS STEP 10-L-1 stealth HUD, detailed skills, tooltip, removal, vision, speed");
