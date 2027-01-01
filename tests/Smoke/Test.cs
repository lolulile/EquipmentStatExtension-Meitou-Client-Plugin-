using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Fcs;
using W=Meitou.Data.World.WeatherAffecting;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Bodies;
using S=Meitou.Data.Gameplay.Bodies.StatsEnumerated;
using Meitou.Game.Ui;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Lolu.ESE;
Lolu.ESE.Effect[] Gear(float a,float m){
 var f=new Dictionary<string,float>();
 foreach(var d in Catalog.All){f[d.Add]=a;f[d.Mult]=m;}
 return Catalog.Read(f);
}
var pack=Gear(2,1.1f);
var one=Catalog.Read(new Dictionary<string,float>{{"ese dexterity add",3},{"ese cooking mult",1.5f}});
if(pack.Length!=27||Tips.Describe(pack,true,"Weight").Count()!=27||Tips.Describe(one,true,"Weight").Count()!=2)throw new Exception();
foreach(bool ja in new[]{true,false}) foreach(var gear in new[]{pack,Gear(5,1)}) {var lines=Tips.Describe(gear,ja,"Weight").ToArray();if(!lines.Select(l=>l.Label).SequenceEqual(Catalog.All.Select(d=>"-"+(ja?d.Ja:d.En)+" (ESE)")))throw new Exception();Console.WriteLine($"PASS {lines.Length} individual labels ja={ja}");}
Order.Install(new Harmony("ese.order"),Console.WriteLine);
HungerPatch.Install(new Harmony("ese.hunger"),Console.WriteLine);
Healing.Install(new Harmony("ese.healing"),Console.WriteLine);
WeatherPatch.Install(new Harmony("ese.weather"),_=>null,Console.WriteLine);
var sys=new EquipmentSystem(new(){{"pack",pack},{"blade",Gear(5,1)},{"minus",Gear(-4,.8f)},{"one",one},{"debuff",Gear(-25,1)}},_=>{});
var w = new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{sys});
var inv = new Inventory();
var id = w.Characters.Spawn(new CharacterHot(),new CharacterCold { Stats=new(), Inventory=inv, IsPlayer=true },0);
var stats=w.Characters.Cold(0)!.Stats!;
foreach(var d in Catalog.All) stats[d.Stat]=50;
void Check(float want,bool partial=false){
 w.Commands.Enqueue(new Pulse(){Tick=w.Tick});
 w.ApplyPausedInterfaceCommands();
 for(int n=0;n<2;n++){
 foreach(var d in Catalog.All){
 var expected=partial? d.Ja=="器用さ"?53:d.Ja=="料理"?75:50:want;
 if(!float.IsFinite(stats[d.Stat])||Math.Abs(stats[d.Stat]-expected)>.0001||stats.Stored(d.Stat)!=50)throw new Exception($"{d.Stat} got {stats[d.Stat]} expected {expected}");
 }
 sys.Schedule(w);
 }
 Console.WriteLine($"PASS 27 x {want} partial={partial}");
}
var bag=new ItemInstance{Record="pack",Section="main"};
inv.Items.Add(bag);Check(50);
bag.Section="backpack_attach";Check(57);
inv.Items.Add(new(){Record="blade",Section="back"});Check(62);Check(62);
bag.Section="main";Check(55);
inv.Items.Clear();Check(50);
inv.Items.Add(new(){Record="minus",Section="belt"});Check(36);
inv.Items.Clear();inv.Items.Add(new(){Record="one",Section="head"});Check(50,true);
inv.Items.Clear();Check(50);
if(w.Tick!=0||w.Modifiers.ForCharacter(id).All.Count!=0) throw new Exception();
var cold=w.Characters.Cold(0)!;
var st=Meitou.Data.Gameplay.Bodies.StatsEnumerated.Strength;
void Near(float got,float want){if(!float.IsFinite(got)||Math.Abs(got-want)>.001)throw new Exception($"{got} expected {want}");}
inv.Items.Add(new(){Record="pack",Section="backpack_attach"});
inv.Items.Add(new(){Record="blade",Section="back"});
sys.Schedule(w);
stats.Scale=.5f;
Near(Meitou.Simulation.Bodies.StatGetter.Get(cold,st,false),34.5f);
Near(Meitou.Simulation.Bodies.StatGetter.Get(cold,st,true),25);
Near(stats.ScaledToughness,34.5f);
Near(stats.ToEffectiveArray()[(int)st],62);
stats.Scale=1;
cold.Medical=new Meitou.Simulation.Bodies.MedicalState([]){Hunger=1.5f};
float sm=cold.Medical.StatMultiplier(st);
Console.WriteLine($"Condition {sm} value={Meitou.Simulation.Bodies.StatGetter.Get(cold,st,false)}");
Near(Meitou.Simulation.Bodies.StatGetter.Get(cold,st,false),50*sm*1.1f+7);
var prod=AccessTools.Method(typeof(Meitou.Simulation.Production.ProductionSystem),"Effective");
foreach(var d in Catalog.All){
 float p=(float)prod.Invoke(null,[cold,d.Stat])!;
 Near(p,50*cold.Medical.StatMultiplier(d.Stat)*1.1f+7);
}
var ar=(float[])AccessTools.Method(typeof(World).Assembly.GetType("Meitou.Simulation.Bodies.HudTips"),"EffectiveSkills").Invoke(null,[cold,cold.Medical,stats,null,null,false,false,null])!;
Near(ar[(int)st],50*sm*1.1f+7);
Near(stats.Strength,62);
Console.WriteLine("PASS order: age, hunger, HUD, 27 production reads");
var gc=Meitou.Data.Gameplay.GameConstants.Default;
var hud=typeof(World).Assembly.GetType("Meitou.Simulation.Bodies.HudTips");
var view=AccessTools.Method(typeof(World),"InventoryViewOf").Invoke(w,[cold,inv,null,gc,null,new Meitou.Simulation.Player.PlayerState()]);
float capacity=(float)view!.GetType().GetProperty("CarryCapacity")!.GetValue(view)!;
Near(capacity,MathF.Floor(50*sm*1.1f+7+gc.EncumbranceBase));
Console.WriteLine($"PASS inventory capacity={capacity}");
var hudLines=(List<HudStatLine>)AccessTools.Method(hud,"Lines").Invoke(null,[cold,cold.Medical,stats,null,gc,false,false,0,null])!;
Near(hudLines.Single(l=>l.Stat==st).Value,50*sm*1.1f+7);
void TestTips(bool enabled,int mode=0){
 var list=(List<HudStatLine>)AccessTools.Method(hud,"Lines").Invoke(null,[cold,cold.Medical,stats,null,gc,false,false,mode,null])!;
 foreach(var l in list.Where(x=>x.Stat!=null)){
  if(l.Tip.Count(x=>x.Key.Contains("(ESE)"))!=(enabled?1:0)) throw new Exception("missing "+l.Label);
  if(enabled && l.Tip.Single(x=>x.Key.Contains("(ESE)")).Value.Contains("(= ")) throw new Exception("unexpected inline change");
  if(enabled && !l.Tip.Last().Value.EndsWith(FormattableString.Invariant($"{l.Value:0.##}")))throw new Exception("total");
  if(l.Stat==Meitou.Data.Gameplay.Bodies.StatsEnumerated.Dodge)Console.WriteLine("Dodge "+string.Join(" ",l.Tip));
 }
}
TestTips(true);TestTips(true,1);
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code="ja_JP"}); TestTips(true);
void ToughHud(float baseline,float expected)
{
 var list=(List<HudStatLine>)AccessTools.Method(hud,"Lines").Invoke(null,[cold,cold.Medical,stats,null,gc,false,false,0,null])!;
 var row=list.Single(l=>l.Stat==Meitou.Data.Gameplay.Bodies.StatsEnumerated.Toughness);
 Near(row.Value,expected); Near(row.Base,baseline);
 Console.WriteLine($"PASS Toughness HUD base={row.Base} value={row.Value} delta={row.Value-row.Base}");
}
ToughHud(50,62);stats.Scale=.5f;ToughHud(25,34.5f);stats.Scale=1;
Console.WriteLine("PASS HUD Lines");

inv.Items.Clear();
foreach(var d in Catalog.All) stats[d.Stat]=10;
inv.Items.Add(new(){Record="debuff",Section="belt"});
sys.Schedule(w);
foreach(var d in Catalog.All){Near(stats[d.Stat],0);Near(stats.Stored(d.Stat),10);Near((float)prod.Invoke(null,[cold,d.Stat])!,0);}
ToughHud(10,0);TestTips(true);inv.Items.Clear();sys.Schedule(w);ToughHud(10,10);TestTips(false);
foreach(var d in Catalog.All)Near(stats[d.Stat],10);
Console.WriteLine("PASS 27 floor and restore");
var npcInv=new Inventory();
var npc=new CharacterCold{Stats=new(),Inventory=npcInv,IsPlayer=false};
var nid=w.Characters.Spawn(new CharacterHot(),npc,0);
foreach(var d in Catalog.All)npc.Stats[d.Stat]=50;
npcInv.Items.Add(new(){Record="pack",Section="backpack_attach"});
npcInv.Items.Add(new(){Record="blade",Section="back"});
sys.Schedule(w);
foreach(var d in Catalog.All){
 Near(npc.Stats.Stored(d.Stat),50);
 Near(npc.Stats[d.Stat],62);
 Near(StatGetter.Get(npc,d.Stat,true),50);
 Near(StatGetter.Get(npc,d.Stat,false),62);
}
Console.WriteLine("PASS NPC slot "+nid.Slot+" all 27 first schedule, raw and modified");
float Call(string t,string method,params object[] a)=>(float)AccessTools.Method(typeof(World).Assembly.GetType("Meitou.Simulation."+t),method).Invoke(null,a)!;
float Eff(S stat)=>Call("Combat.CombatSystem","Eff",npc,stat);
Near(Call("Combat.RangedFormulas","SkillBlend",Eff(S.Crossbows),Eff(S.Dexterity)),.62f);
Near(Call("Combat.RangedFormulas","FriendlyAvoidance",Eff(S.FriendlyFire)),.93f);
Near(Eff(S.Turrets),62); Near(Eff(S.Perception),62);
Near(Call("Construction.ConstructionSystem","Engineering",npc),62);
foreach(var robot in new[]{false,true}){
 Near(Call("FirstAid.FirstAidSystem","SkillOf",npc.Stats,false,robot),62);
 Near(Call("FirstAid.FirstAidSystem","SkillOf",npc.Stats,true,robot),49.6f);
}
Near(Meitou.Simulation.Locks.Lockpicking.Skill(npc),62);
Near(Meitou.Simulation.Crime.CrimeSystem.Thievery(npc),62);
var victim=new CharacterCold{Stats=new()};
foreach(var d in Catalog.All)victim.Stats[d.Stat]=50;
Near(Meitou.Simulation.Carrying.CarrySystem.StealthKoChance(npc,victim),70);
var race=new Meitou.Data.Gameplay.Bodies.RaceData();
Near(Speed.RunValue(race,npc.Stats),101);
Near(Speed.SwimBase(race,npc.Stats),6+19*1.24f);
Console.WriteLine("PASS ranged, construction, first aid/robotics, lockpicking, theft, KO, run, swim");
float Sneak()=>Meitou.Simulation.Player.Orders.Stealth(npc);
Near(Sneak(),.62f);
npc.Stats[S.Stealth]=95; Near(Sneak(),1);
npcInv.Items.Clear();sys.Schedule(w);
Near(Sneak(),.95f);
npc.Stats[S.Stealth]=50;
foreach(var d in Catalog.All)Near(npc.Stats[d.Stat],50);
npc.Medical=new MedicalState([]){Hunger=2};
npc.Fighter=new Meitou.Simulation.Combat.Fighter(null);
npc.Stats[S.Stealth]=100;
npcInv.Items.Add(new(){Record="debuff",Section="belt"});sys.Schedule(w);
Near(Sneak(),.95f);
Console.WriteLine("PASS stealth 0.62, cap 1, NPC restore, 1.2 - .25 = .95");
npcInv.Items.Clear();sys.Schedule(w);
npc.Stats[S.Stealth]=50;
void CombatCheck(bool armed){
 npc.Fighter=new Fighter(armed?new WeaponInstance(new Meitou.Data.Gameplay.Combat.WeaponData{StringId="probe",SkillCategory=1},default):null);
 if(armed==npc.Fighter.Unarmed)throw new Exception("weapon");
 float[] Read()=>[CombatSystem.AttackSkill(w,nid.Slot)!.Value,CombatSystem.MeleeDefence(w,nid.Slot,false)!.Value,CombatSystem.EffectiveDodge(w,nid.Slot,false)!.Value];
 var start=Read();
 npcInv.Items.Add(new(){Record="pack",Section="backpack_attach"});
 npcInv.Items.Add(new(){Record="blade",Section="back"});
 sys.Schedule(w);var boosted=Read();
 Console.WriteLine($"combat armed={armed} {string.Join(",",start)} -> {string.Join(",",boosted)}");
 for(int j=0;j<3;j++) Near(boosted[j],start[j]*1.1f+7);
 npcInv.Items.Clear();sys.Schedule(w);
 for(int j=0;j<3;j++) Near(Read()[j],start[j]);
}
CombatCheck(false);CombatCheck(true);
npc.Fighter=null;
float Smith()=> (float)prod.Invoke(null,[npc,S.SmithingArmour])!;
int Quality()=>Meitou.Data.Gameplay.Construction.CraftBench.ArmourQuality(Smith(),false);
var q0=Quality();Near(Smith(),50);
npcInv.Items.Add(new(){Record="pack",Section="backpack_attach"});
npcInv.Items.Add(new(){Record="blade",Section="back"});
sys.Schedule(w);Near(Smith(),62);
if(Quality()<=q0)throw new Exception("quality");
Console.WriteLine($"PASS armour quality {q0} -> {Quality()}");
foreach(var skill in new[]{S.SmithingWeapon,S.SmithingArmour,S.SmithingBow,S.Robotics,S.Cooking,S.Labouring,S.Farming,S.Science}){
 var actual=(float)prod.Invoke(null,[npc,skill])!;
 var preview=((float Level,int Penalty))AccessTools.Method(typeof(World),"EffectiveSkill").Invoke(null,[npc,npc.Medical,npc.Stats,skill])!;
 Near(actual,62);Near(preview.Level,actual);
}
Console.WriteLine("PASS production preview and work");
var ty=TipLimit.TypeOfLines;
int Rows(){var obj=Activator.CreateInstance(ty); Func<UiItemTooltipContext,IEnumerable<UiItemTooltipLine>> cb=_=>Tips.Describe(pack,true,"Weight");ty.GetMethod("Add")!.Invoke(obj,["test",cb]);var rows=(IReadOnlyList<UiItemTooltipLine>)ty.GetMethod("For")!.Invoke(obj,[new UiItemTooltipContext("test","","",1,1,1),null])!;Console.WriteLine($"Rows {rows.Count} last={rows.Last().Label}");return rows.Count;}
if(Rows()!=8)throw new Exception();TipLimit.Apply(new Harmony("ese.test"));if(Rows()!=27)throw new Exception();
var raw=new Dictionary<string,float>{{"ese acid protection",.8f},{"ese burning protection",0},{"ese duststorm protection",.6f},{"ese gas protection",.5f},
 {"ese hunger rate mult",-.5f},{"ese heal rate mult",1.5f},{"ese darkness penalty reduction",.6f},{"ese critical hit chance",.2f},{"ese indoor combat speed mult",1.2f}};
var file=new FcsFile();
var rec=new FcsRecord{StringId="wx",RecordType=FcsRecordType.Armour,Name="WX",Flags=1};
foreach(var pair in raw)rec.Floats[pair.Key]=pair.Value;
file.Records.Add(rec);
using var mem=new MemoryStream();FcsWriter.Write(file,mem);mem.Position=0;
var parsed=FcsReader.Read(mem).Records.Single();
var testFolder=Directory.CreateTempSubdirectory("ese9b-");
try {
 var order18=new Meitou.Data.LoadOrder();
 void AddFile(string name,FcsFile data){
  string path=Path.Combine(testFolder.FullName,name);
  using(var fs=File.Create(path))FcsWriter.Write(data,fs);
  order18.Entries.Add(new(name,path));
 }
 var src18=new FcsFile();
 var base18=new FcsRecord{StringId="wx",RecordType=FcsRecordType.Armour,Name="WX",Flags=0};
 base18.Floats["ese burning protection"]=.9f;
 base18.Floats["weather protection amount"]=.3f;
 src18.Records.Add(base18);
 AddFile("Base18.mod",src18);AddFile("Override18.mod",file);
 var db18=Meitou.Data.GameDatabase.Load(order18);
 var merged18=db18.Records["wx"].Floats;
 Near(merged18["ese burning protection"],0);Near(merged18["weather protection amount"],.3f);
 Near(merged18["ese acid protection"],.8f);
 Console.WriteLine("PASS GameDatabase.Load original + override, explicit zero and inherited native amount");
}finally{testFolder.Delete(true);}
var hat=Special.Read(parsed.RecordType,parsed.Floats);
Near(hat.Weather.Y,0);
var invalid=Special.Read(FcsRecordType.Armour,new Dictionary<string,float>{{"ese acid protection",-1},{"ese gas protection",1.2f},{"ese burning protection",float.NaN}});
if(invalid.Any)throw new Exception("invalid defaults");
foreach(bool ja in new[]{true,false})if(hat.Describe(ja,"Weight").Count()!=4)throw new Exception("weather tooltip");
var bonus=Special.Read(FcsRecordType.LimbReplacement,new Dictionary<string,float>{{"ese acid protection",.2f},{"ese gas protection",.6f},{"ese darkness penalty reduction",.7f},{"ese heal rate mult",2}});
var bow=Special.Read(FcsRecordType.Crossbow,new Dictionary<string,float>{{"armour penetration",-.5f},{"ese critical hit chance",.5f},{"ese indoor combat speed mult",2}});
var wx=new EquipmentSystem(new(){{"wx",pack}},msg=>{if(msg.Contains("ESE9B"))Console.WriteLine(msg);},new(){{"wx",hat},{"limb",bonus},{"bow",bow}});
var ww=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{wx});
var wi=new Inventory();var who=new CharacterCold{Stats=new(),Inventory=wi,IsPlayer=true};
ww.Characters.Spawn(new CharacterHot(),who,0);
var native=new ArmourData{StringId="wx",WeatherProtection=[W.Acid,W.Burning,W.Rain],WeatherProtectionAmount=.3f};
if(!WeatherPatch.Integrated) throw new Exception("UI patch");
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English);
var ui=new List<TooltipLine>{new("[Weather Protections]"),new("-Duststorms","100%"),new("-Gas","100%"),new("-Price","10"),new("[Skills]")};
WeatherPatch.Merge(ui,Special.Read(FcsRecordType.Armour,new Dictionary<string,float>{{"ese acid protection",.3f},{"ese burning protection",.3f}}));
Console.WriteLine(string.Join(" ",ui.Select(l=>l.Key+l.Value)));
if(ui.Count!=7||ui[3].Value!="30%"||ui[4].Value!="30%"||ui[5].Key!="-Price")throw new Exception("grouping");
WeatherPatch.Merge(ui,hat);
if(ui.Count!=6||ui[1].Value!="60%"||ui[2].Value!="50%"||ui[3].Value!="80%")throw new Exception("replace");
var empty=new List<TooltipLine>();WeatherPatch.Merge(empty,hat);
if(empty.Count!=4)throw new Exception("new weather");
Console.WriteLine("PASS Weather group, zero removal, replace, append");
var piece=new ArmourPiece(native,1,0,0,0,0);
who.Fighter=new Fighter(null,[piece]);
var helmet=new ItemInstance{Section="main",Record="wx"};
wi.Items.Add(helmet);
float Prot(W k)=>Meitou.Simulation.Weather.WeatherSystem.Protection(who,k);
wx.Schedule(ww);Near(Prot(W.Acid),.3f);
helmet.Section="head";
ww.Commands.Enqueue(new Pulse(){Tick=ww.Tick});ww.ApplyPausedInterfaceCommands();
Near(Prot(W.Acid),.8f); Near(Prot(W.Burning),0); Near(Prot(W.DustStorm),.6f);Near(Prot(W.Gas),.5f);Near(Prot(W.Rain),.3f);
var hp=new HealthPart(new BodyPartTemplate{StringId="torso",Type=BodyPartType.Torso},10,100){Flesh=100};
var med=new MedicalState([hp]);
float loss(Action hit){float x=hp.Flesh-hp.Stun;hit();return x-hp.Flesh+hp.Stun;}
Near(loss(()=>med.AcidRain(10,Prot(W.Acid),gc)),.16f);
Near(loss(()=>med.Burning(1,Prot(W.Burning))),10);
Near(loss(()=>med.Gas(1,Prot(W.Gas),gc)),2);
med.DustStorm(1,Prot(W.DustStorm));Near(med.DustInEffect,.4f);
Near(loss(()=>med.AcidWater(1,gc)),.25f);
Console.WriteLine("PASS FCS roundtrip, tooltip, paused, rain unchanged, acid .16, burning 10, gas 2, dust .4, acid water .25");
var arms=new MedicalState(Enumerable.Range(0,2).Select(k=>new HealthPart(new BodyPartTemplate{StringId="arm"+k,Type=BodyPartType.Arm,CollapsePart=k==0?4:2},100,100)).ToArray());
who.Medical=arms;
ItemInstance FitArm(int k){
 var unit=new ItemInstance{Record="limb",Type=FcsRecordType.LimbReplacement,Section=LimbReplacement.SlotOf(k)};
 if(!arms.FitReplacement(new LimbReplacement{StringId="limb",Slot=50+k,HpLow=100,HpHigh=100},unit))throw new Exception("fit");
 wi.Items.Add(unit);return unit;
}
var leftUnit=FitArm(0);
wi.Items.Add(new(){Record="bow",Section="back"});
wi.Items.Add(helmet);
wx.Schedule(ww); Near(Prot(W.Acid),1);Near(Prot(W.Gas),1.1f);
var agg=WeatherPatch.For(who);Near(agg.Hunger,-.5f);Near(agg.Heal,3);Near(agg.Dark,1);Near(agg.Indoor,1.2f);Near(agg.Crit,.2f);Near(bow.Pen,-.5f);
FitArm(1);wx.Schedule(ww);Near(Prot(W.Acid),1.2f);
wi.Items.Clear();who.Fighter=new Fighter(null);wx.Schedule(ww);Near(Prot(W.Acid),0);Near(WeatherPatch.For(who).Heal,1);
wi.Items.Add(leftUnit);wx.Schedule(ww);Near(Prot(W.Acid),.2f);
Console.WriteLine("PASS special-only limb, stacking >100%, duplicate references, unequip, passive special totals");
var tests=new Dictionary<string,Special>();
foreach(float m in new[]{0f,.5f,2f,-.5f,-1f,1f,-.001f}){
 var v=Special.Read(FcsRecordType.Armour,new Dictionary<string,float>{{"ese hunger rate mult",m}});
 tests[m.ToString()]=v;
 if(HungerPatch.Rows(v.Hunger,true,"Weight").Count()!=(m==1?0:1))throw new Exception("hunger tip");
}
var hungerSystem=new EquipmentSystem(new(),_=>{},tests);
var hw=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{hungerSystem});
var hm=new MedicalState([]){Hunger=2};
var hc20=new CharacterCold{Stats=new(),Medical=hm,IsPlayer=true,Inventory=new()};
var hid=hw.Characters.Spawn(new CharacterHot(),hc20,0);
var ctx20=new MedicalContext(gc,new BodyOptions(),new RaceData{HungerRate=1});
var tick20=AccessTools.Method(typeof(MedicalState),"TickHunger");
void Wear(params float[] factors){
 hc20.Inventory.Items.Clear();
 for(int i=0;i<factors.Length;i++)hc20.Inventory.Items.Add(new(){Record=factors[i].ToString(),Section=i==0?"head":"belt"});
 hw.Commands.Enqueue(new Pulse(){Tick=hw.Tick});hw.ApplyPausedInterfaceCommands();
}
void Step20(float hours,MedicalContext ctx)=>tick20.Invoke(hm,[hours,ctx]);
foreach(float m in new[]{1f,.5f,2f,0f,-.5f,-1f}){
 Wear(m);hm.Hunger=2;Step20(gc.StarvationTime*.1f,ctx20);Near(hm.Hunger,2-.1f*m);
 var hv=new HudView(0,0,0,1,[],new ExtendedStats(0,0,0,0,0,0,.8f)){ExtendedTips=new([],[],[],[],0,1,1,null)};
 var gameHud=hv;
 Plugin.Settings.UseEseTextColors=false;
 HungerPatch.Hud(hm,ref gameHud);
 Plugin.Settings.UseEseTextColors=true;
 var altHud=hv;
 Plugin.Settings.ShowEseLabel=false;
 HungerPatch.Hud(hm,ref altHud);
 Plugin.Settings.ShowEseLabel=true;
 HungerPatch.Hud(hm,ref hv);
 if(!altHud.ExtendedTips!.Hunger.SequenceEqual(hv.ExtendedTips!.Hunger.Select(r=>(r.Item1.Replace(" (ESE)",""),r.Item2))))throw new Exception("hidden hunger");
 Near(hv.Extended!.Value.HungerRate,.8f*m);
 if(!gameHud.ExtendedTips!.Hunger.SequenceEqual(hv.ExtendedTips!.Hunger.Select(r=>(r.Item1,r.Item2.Replace("#bf4834","#59231a")))))throw new Exception("hunger native color");
 if(hv.ExtendedTips!.Hunger.Count!=(m==1?0:1)) throw new Exception("HUD breakdown");
 Console.WriteLine($"PASS rate={m} level=200 -> {hm.Hunger*100:F2} HUD={hv.Extended.Value.HungerRate*100:F1}%");
}
Wear(-1,-.5f);hm.Hunger=2;Step20(gc.StarvationTime*.1f,ctx20);Near(hm.Hunger,1.95f);
Wear(-1,0);Step20(gc.StarvationTime*.1f,ctx20);Near(hm.Hunger,1.95f);
Wear(-1);hm.Hunger=2.99f;Step20(gc.StarvationTime*.1f,ctx20);Near(hm.Hunger,3);
hm.Hunger=2;Step20(1,ctx20 with {HungerStopped=true});Near(hm.Hunger,2);
Step20(1,new MedicalContext(gc,new BodyOptions(),new RaceData{HungerRate=0}));Near(hm.Hunger,2);
Step20(gc.StarvationTime*.1f,ctx20 with {Resting=true});Near(hm.Hunger,2+.1f*gc.BedHungerRate);
float Meal(){hm.Hunger=2;hm.Fed=.5f;Step20(.1f,ctx20);return hm.Hunger;}
float fed20=Meal();Wear();Near(Meal(),fed20);if(fed20<=2)throw new Exception("meal");hm.Fed=0;
hm.Hunger=2;Step20(gc.StarvationTime*.1f,ctx20);Near(hm.Hunger,1.9f);
Wear(-.001f);hm.Hunger=2;for(int j=0;j<1000;j++)Step20(gc.StarvationTime*.00001f,ctx20);
if(hm.Hunger<=2)throw new Exception("sub-ulp");
Console.WriteLine("PASS stack, cap, stopped, robot, sleep, meal, unequip, tiny recovery");
Wear(-1);hm.Hunger=2;hm.Blood=100;
hm.Tick(1,ctx20);if(!(hm.Hunger>2))throw new Exception("full Tick");
hc20.Extended=new ExtendedStats(0,0,0,0,0,100,.8f);
HudView H20()=>(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(hw,[hid,hc20,hm,ctx20.Race,hc20.Stats,new CharacterHot(),null,gc,false,false,null])!;
Near(H20().Extended!.Value.HungerRate,-.8f);
Wear();Near(H20().Extended!.Value.HungerRate,.8f);
Console.WriteLine("PASS MedicalState.Tick and World.MakeHud with paused unequip");
Special HealSpec(float m)=>Special.Read(FcsRecordType.Armour,new Dictionary<string,float>{{"ese heal rate mult",m}});
Near(HealSpec(-1).Heal,1);Near(HealSpec(float.NaN).Heal,1);
var healGear=new Dictionary<string,Special>();
foreach(float m in new[]{0f,.5f,1f,2f,5f,10f})healGear[m.ToString()]=HealSpec(m);
var system21=new EquipmentSystem(new(),_=>{},healGear);
var w21=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{system21});
var c21=new CharacterCold{Inventory=new(),Stats=new(),IsPlayer=true,Medical=new MedicalState([])};
w21.Characters.Spawn(new CharacterHot(),c21,0);
void Equip21(params float[] gear){
 c21.Inventory.Items.Clear();
 foreach(var m in gear)c21.Inventory.Items.Add(new(){Record=m.ToString(),Section=c21.Inventory.Items.Count==0?"head":"belt"});
 w21.Commands.Enqueue(new Pulse(){Tick=w21.Tick});w21.ApplyPausedInterfaceCommands();
}
var constants21=gc with {HealRateMult=1,StunRecoveryRate=1,BloodRecoveryRate=.1f,RestingHealRateMult=2};
var ctx21=new MedicalContext(constants21,new BodyOptions(),new RaceData{MinBlood=100,MaxBlood=100,HealRate=1,BleedRate=1}){HungerStopped=true};
HealthPart NewPart()=>new HealthPart(new BodyPartTemplate{StringId="test",Type=BodyPartType.Torso},100,100){Flesh=60,Bandage=40,Stun=20};
foreach(float m in new[]{1f,.5f,0f,2f,5f,10f}){
 var part=NewPart();var b=new MedicalState([part]){Blood=50};c21.Medical=b;Equip21(m);
 b.Tick(10,ctx21);
 Console.WriteLine($"heal {m}x: flesh {part.Flesh}, stun {part.Stun}, blood {b.Blood}");
 Near(part.Flesh,60+.5f*m);Near(part.Stun,20-.5f*m);Near(b.Blood,50+m);
 Equip21();b.Tick(10,ctx21);Near(b.Blood,51+m);Near(part.Flesh,60.5f+.5f*m);
}
foreach(bool robot in new[]{false,true}){
 var part=NewPart();var b=new MedicalState([part]){Blood=50};c21.Medical=b;Equip21(2,2);
 var bed=new MedicalContext(constants21,new BodyOptions(),ctx21.Race with {IsRobot=robot}){HungerStopped=true,Bed=robot?BedKind.RepairBed:BedKind.Bed,BedFactor=3,Resting=true};
 float dt=robot?.04f:10f;b.Tick(dt,bed);Near(part.Flesh,66);Near(b.Blood,50+dt*.8f);
}
var pristine=new MedicalState([]){Blood=99.5f};c21.Medical=pristine;Equip21(.5f);pristine.Tick(10,ctx21);Near(pristine.Blood,99.75f);
Equip21(10);pristine.Tick(10,ctx21);Near(pristine.Blood,100);
float Loss21(float m){
 var b=new MedicalState([]){Blood=50};c21.Medical=b;Equip21(m);
 ((List<float>)b.Wounds).Add(.8f);b.Tick(1,ctx21);return 50-b.Blood;
}
float loss21=Loss21(1);if(loss21<=0)throw new Exception("bleed");Near(Loss21(0),loss21);Near(Loss21(10),loss21);
float Untreated21(float m){
 var p=NewPart();p.Bandage=0;var b=new MedicalState([p]){Blood=50};c21.Medical=b;Equip21(m);b.Tick(10,ctx21);return p.Flesh;
}
Near(Untreated21(0),Untreated21(10));
(float part,float blood) CatchUp21(float m){
 var p=NewPart();var b=new MedicalState([p]){Blood=50};c21.Medical=b;Equip21(m);b.Recover(.01f,ctx21);return(p.Flesh-60,b.Blood-50);
}
var norm21=CatchUp21(1);var double21=CatchUp21(2);Near(double21.part,norm21.part*2);Near(double21.blood,norm21.blood*2);
Console.WriteLine("PASS organic, robotic, stun, bed, repair bed, stack, pristine, cap, bleed, untreated, offscreen, unequip");
Darkness.Install(new Harmony("ese.dark"),Console.WriteLine);
var med22=new MedicalState([]){Light=0,Hunger=2};c21.Medical=med22;
foreach(float f in new[]{0,.25f,.5f,.75f,1f})
 healGear[f.ToString()]=Special.Read(FcsRecordType.Armour,new Dictionary<string,float>{{"ese darkness penalty reduction",f}});
float Dark22(S stat=S.Labouring)=>med22.StatMultiplier(stat,StatUse.Light);
Equip21();float base22=Dark22();Near(base22,.4375f);
foreach(float f in new[]{0,.25f,.5f,.75f,1f}){
 Equip21(f);Near(Dark22(),base22+(1-base22)*f);Near(Dark22(S.Stealth),1);Near(Dark22(S.Strength),1);
 Console.WriteLine($"Reduction {f} labour {Dark22()}");
 med22.Light=.4f;Near(Dark22(),1);med22.Light=0;
}
Equip21(.75f,.5f);Near(Dark22(),1);
med22.Hunger=1;med22.Light=.15f;
float Science22(StatUse flags)=>med22.StatMultiplier(S.Science,flags);
Equip21();var flags22=StatUse.Hunger|StatUse.Limbs|StatUse.Light;
var dark22=Science22(flags22);var lit22=Science22(flags22&~StatUse.Light);
if(!(dark22<lit22 && lit22<1))throw new Exception("bad fixture");
Equip21(.5f);Near(Science22(flags22),(dark22+lit22)/2);Near(Science22(flags22&~StatUse.Light),lit22);
Equip21();Near(Science22(flags22),dark22);
Console.WriteLine("PASS darkness stack, cap, stealth, light, hunger, paused removal");
Equip21(1); Near(StatMultiplier.Compute(med22,S.Science,StatUse.Limbs|StatUse.Light,StatFactors.None,new BodyAggregates(1,.5f,1,false,false),0),.775f);Console.WriteLine("PASS head injury retained");
Indoor.Install(new Harmony("ese.indoor"),Console.WriteLine);
var combat23=new CombatSystem([],new CombatConstants(),gc,new BodyOptions(),null!);
var sight23=w21.Sight;
var roomList23=(System.Collections.IList)AccessTools.Field(sight23.GetType(),"_rooms").GetValue(sight23)!;
var roomType23=roomList23.GetType().GetGenericArguments()[0];
roomList23.Add(Activator.CreateInstance(roomType23,"big",null,false,true));
roomList23.Add(Activator.CreateInstance(roomType23,"small",null,false,false));
int[] place23=[-1];bool[] roof23=[false];
void Set23(string n,object v)=>AccessTools.Field(sight23.GetType(),n).SetValue(sight23,v);
Set23("_count",1);Set23("_place",place23);Set23("_onTop",roof23);
Special Indoor23(float f,FcsRecordType type=FcsRecordType.Armour)=>Special.Read(type,new Dictionary<string,float>{{"ese indoor combat speed mult",f}});
foreach(float f in new[]{0,.5f,.75f,1f,1.1f,1.5f,20f})healGear[f.ToString()]=Indoor23(f);
c21.Fighter=new Fighter(null);
HudCombat Hud23()=>(HudCombat)AccessTools.Method(typeof(CombatSystem),"HudNumbers").Invoke(combat23,[w21,0,c21])!;
float Rate23()=>combat23.AttackRate(w21,0,c21);
Equip21();var native23=Hud23();if(!(native23.AttackRate>0&&native23.BlockRate>0))throw new Exception("base speed");
Equip21(.5f);Near(Rate23(),native23.AttackRate);
place23[0]=0;
foreach(float f in new[]{0,.5f,.75f,1f,1.1f,1.5f,20f}){
 Equip21(f);var h=Hud23();Near(Rate23(),Math.Min(1.2f,native23.AttackRate*f));Near(h.AttackRate,Rate23());Near(h.BlockRate,Math.Min(4,native23.BlockRate*f));
 Console.WriteLine($"indoor {f} attack={h.AttackRate} block={h.BlockRate}");
}
Equip21(.5f,.75f);Near(Rate23(),native23.AttackRate*.375f);
roof23[0]=true;Near(Rate23(),native23.AttackRate);roof23[0]=false;
place23[0]=1;Equip21();float small23=Rate23();Equip21(.5f);Near(Rate23(),small23*.5f);
place23[0]=0;Equip21();
Fighter Sword23(string id)=>new Fighter(new WeaponInstance(new WeaponData{StringId=id,SkillCategory=1},default));
c21.Fighter=Sword23("plain");float sword23=Rate23();
healGear["slow"]=Indoor23(.5f,FcsRecordType.Weapon);
c21.Fighter=Sword23("slow");Near(Rate23(),sword23*.5f);Equip21(.5f);Near(Rate23(),sword23*.25f);
c21.Fighter=Sword23("plain");Near(Rate23(),sword23*.5f);Equip21();Near(Rate23(),sword23);
Console.WriteLine("PASS indoor, roof, outdoor, cavernous, small, attack, block, caps, HUD, weapon switch, stacking, removal");
{
c21.Stats![S.Dexterity]=50;
healGear["2"]=Indoor23(2f);
var dexGearK=new Dictionary<string,Lolu.ESE.Effect[]>();
var eqK=new EquipmentSystem(dexGearK,_=>{},healGear);
foreach(bool jaK in new[]{false,true}){
 Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=jaK?"ja_JP":"en_GB"});
 void VerifyK(string label,int room,bool roof,float expected,bool dex=false,string sword="plain",params float[] factors){
  place23[0]=room;roof23[0]=roof;c21.Fighter=Sword23(sword);
  Equip21(factors);
  if(dex){
   dexGearK["dex"]=Catalog.Read(new Dictionary<string,float>{{"ese dexterity bonus",7}});
   c21.Inventory!.Items.Add(new(){Section="shirt",Record="dex",Type=FcsRecordType.Armour});
  }
  eqK.Schedule(w21);
  var h=Hud23();Near(Rate23(),h.AttackRate);
  var viewK=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w21,[w21.Characters.IdOf(0),c21,c21.Medical,new RaceData(),c21.Stats,new CharacterHot(),combat23,gc,room>=0,room==1&&!roof,null])!;
  var tip=viewK.Stats.Single(l=>l.Stat==S.Dexterity);
  var rows=tip.Tip;
  Plugin.Settings.UseEseTextColors=false;
  var nativeK=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w21,[w21.Characters.IdOf(0),c21,c21.Medical,new RaceData(),c21.Stats,new CharacterHot(),combat23,gc,room>=0,room==1&&!roof,null])!;
  Plugin.Settings.UseEseTextColors=true;
  var nr=nativeK.Stats.Single(l=>l.Stat==S.Dexterity).Tip;
  if(nr.Count!=rows.Count)throw new Exception("indoor row count");
  for(int j=0;j<rows.Count;j++)if(rows[j].Key.Contains("(ESE)")&&nr[j].Value!=rows[j].Value.Replace("#bf4834","#59231a"))throw new Exception("indoor native color");
  Plugin.Settings.ShowEseLabel=false;
  var hiddenK=(HudView)AccessTools.Method(typeof(World),"MakeHud").Invoke(w21,[w21.Characters.IdOf(0),c21,c21.Medical,new RaceData(),c21.Stats,new CharacterHot(),combat23,gc,room>=0,room==1&&!roof,null])!;
  Plugin.Settings.ShowEseLabel=true;
  if(!hiddenK.Stats.Single(l=>l.Stat==S.Dexterity).Tip.SequenceEqual(rows.Select(r=>(r.Key.Replace(" (ESE)",""),r.Value))))throw new Exception("hidden indoor");
  var speed=rows.Where(x=>x.Key.Contains("屋内")||x.Key.Contains("Indoor",StringComparison.OrdinalIgnoreCase)).ToList();
  if(!rows[0].Value.Contains(FormattableString.Invariant($"{h.AttackRate:F2}"))||!rows[1].Value.Contains(FormattableString.Invariant($"{h.BlockRate:F2}")))throw new Exception("speed mismatch");
  if(speed.Count!=(expected==1?0:1))throw new Exception("indoor count "+label);
  if(expected!=1){
   string key=jaK?"屋内戦闘速度 (ESE):":"Indoor combat speed (ESE):";
   string val=(expected>1?"#a8b774":"#bf4834")+FormattableString.Invariant($"{expected:F2}x");
   if(rows[2]!=(key,val))throw new Exception("unexpected indoor tip "+rows[2]);
  }
  if(rows.Count(x=>x.Key.Contains("(ESE)"))!=speed.Count+(dex?1:0))throw new Exception("dex count");
  Console.WriteLine($"K {label} ja={jaK} factor={expected} attack={h.AttackRate} block={h.BlockRate} indoorRows={speed.Count} expectedRows={(expected==1?0:1)} "+string.Join(" ",rows));
 }
 VerifyK("outdoor",-1,false,1,false,"plain",1.5f);
 VerifyK("indoor",0,false,1.5f,false,"plain",1.5f);
 VerifyK("small",1,false,.5f,false,"plain",.5f);
 VerifyK("roof",0,true,1,false,"plain",1.5f);
 VerifyK("zero",0,false,0,false,"plain",0);
 VerifyK("stack",0,false,.25f,false,"slow",.5f);
 VerifyK("combined",0,false,1.5f,true,"plain",1.5f);
 VerifyK("cap",0,false,20f,false,"plain",20f);
 VerifyK("weaponOnly",0,false,.5f,false,"slow");
 VerifyK("cancel",0,false,1f,false,"slow",2f);
 VerifyK("neutral",0,false,1f,false,"plain",1f);
 VerifyK("removed",0,false,1);
}
Console.WriteLine("PASS STEP 10-K-1 MakeHud");
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English);
}
Penetration.Install(new Harmony("ese.pen"),Console.WriteLine);
Critical.Install(new Harmony("ese.critical"),Console.WriteLine);
var gear24=new Dictionary<string,Special>();
var world24=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{new EquipmentSystem(new(),_=>{},gear24)});
var shooter24=new CharacterCold{IsPlayer=true,Stats=new(),Inventory=new(),Medical=new MedicalState([])};
var sid24=world24.Characters.Spawn(new CharacterHot(),shooter24,0);
world24.RunTick(false);
float bowCrit25=0;
void Bow24(float pen){
 var key="bow"+pen;
 gear24[key]=Special.Read(FcsRecordType.Crossbow,new Dictionary<string,float>{{"armour penetration",pen},{"ese critical hit chance",bowCrit25}});
 shooter24.Fighter=new Fighter(null){Crossbow=new CrossbowInstance(new CrossbowData{StringId=key},1,default)};
}
ArmourPiece[] pieces24=[piece with {PierceDefence=10},piece with {PierceDefence=30}];
float Flat24(int generation=0,bool turret=false,bool both=true,float damage=100,int slot=0){
 var pkt=new DamagePacket(0,0,damage,0,2,0);
 var parts=Penetration.Adjust(pieces24,world24,slot,generation,turret,pkt);
 var effect=ArmourStack.Stack(parts,[true,both],0);
 if(damage==100)Near(HitResolver.Absorbed(pkt,effect).Pierce,effect.PierceFlat);
 return effect.PierceFlat;
}
foreach(var (p24,f24) in new[]{(0f,40f),(.5f,20f),(1f,0f),(-.5f,60f),(2f,0f),(float.NaN,40f)}){
 Bow24(p24);Console.WriteLine($"AP {p24} flat {Flat24()}");Near(Flat24(),f24);
}
Bow24(.5f);Near(Flat24(both:false),5);Near(Flat24(turret:true),40);Near(Flat24(1),40);Near(Flat24(slot:-1),40);Near(Flat24(slot:100),40);Near(Flat24(damage:0),40);
shooter24.Gunning="gun";Near(Flat24(),40);shooter24.Gunning=null;
shooter24.Fighter=new Fighter(null);Near(Flat24(),40);Near(pieces24[0].PierceDefence,10);
Console.WriteLine("PASS crossbow penetration, coverage, turret, gunner, invalid shooter, generation, unequip, original armour");
var sim24=new CombatSystem([],new CombatConstants(),gc,new BodyOptions(),null!,new CombatOptions{RecordLog=true});
var plate24=native with {Coverage=[new PartCoverage("torso",100)]};
var victim24=new CharacterCold{Stats=new(),Race=new RaceData(),Fighter=new Fighter(null,[piece with{Data=plate24,PierceDefence=40}])};
var vid24=world24.Characters.Spawn(new CharacterHot(),victim24,0);
world24.RunTick(false);
sim24.Schedule(world24);
var bolt24=AccessTools.Method(typeof(CombatSystem),"BoltHit");
float Impact24(float ap,bool turret=false,bool intended=true,int gen=0){
 var pt=bolt24.GetParameters()[1].ParameterType.GetElementType()!;
 var bolt=Activator.CreateInstance(pt)!;
 void Set(string key,object x)=>AccessTools.Field(pt,key).SetValue(bolt,x);
 Set("Mesh","");Set("Shooter",sid24.Slot);Set("ShooterGeneration",gen);Set("Damage",100f);Set("Turret",turret);Set("Target",vid24.Slot);
 Bow24(ap);
 victim24.Medical=new MedicalState([new HealthPart(new BodyPartTemplate{StringId="torso",Type=BodyPartType.Torso},100,1000){Flesh=1000}]){Blood=100};
 bolt24.Invoke(sim24,[world24,bolt,vid24.Slot,intended]);
 var value=sim24.Log.Last().Pierce;
 Console.WriteLine($"BoltHit AP={ap} turret={turret} intended={intended} generation={gen} pierce={value}");
 return value;
}
float full24=Impact24(1);if(!(full24>0))throw new Exception("impact");
Near(Impact24(0),full24*.6f);Near(Impact24(.5f),full24*.8f);Near(Impact24(-.5f),full24*.4f);
Near(Impact24(1,true),full24*.6f);Near(Impact24(1,false,false),full24);Near(Impact24(1,false,true,1),full24*.6f);
Console.WriteLine("PASS STEP 9-G BoltHit");
Special Crit25(float v,FcsRecordType type=FcsRecordType.Armour)=>Special.Read(type,new Dictionary<string,float>{{"ese critical hit chance",v}});
Near(Crit25(-1).Crit,0);Near(Crit25(2).Crit,1);Near(Crit25(float.NaN).Crit,0);
shooter24.Race=new RaceData();
gear24["spare"]=Crit25(1,FcsRecordType.Weapon);
gear24["crit"]=Crit25(.6f,FcsRecordType.Weapon);
void Wear25(float n){
 gear24["cap"]=Crit25(n);shooter24.Inventory!.Items.Clear();
 shooter24.Inventory.Items.Add(new(){Record="cap",Section="head"});
 shooter24.Inventory.Items.Add(new(){Record="spare",Section="back"});
 world24.Commands.Enqueue(new Pulse{Tick=world24.Tick});world24.ApplyPausedInterfaceCommands();
 Near(WeatherPatch.For(shooter24).Crit,n);
}
Wear25(0);Near(Impact24(.5f),80);Wear25(1);Near(Impact24(-.5f),100);Near(Impact24(.5f),100);
Near(Impact24(0,false,false),100);Near(Impact24(0,false,true,1),60);Near(Impact24(0,true),100);
Wear25(.4f);bowCrit25=.6f;Near(Impact24(-.5f),100);bowCrit25=0;
var layer25=piece with {Data=plate24,CutDefence=.5f,BluntDefence=.5f,PierceDefence=20};
var land25=AccessTools.Method(typeof(CombatSystem),"LandBlow");
float Strike25(string sword,float n){
 shooter24.Fighter=sword==""?new Fighter(null):Sword23(sword);Wear25(n);
 victim24.Fighter=new Fighter(null,[layer25,layer25]);
 victim24.Medical=new MedicalState([new HealthPart(new BodyPartTemplate{StringId="torso",Type=BodyPartType.Torso},100,1000){Flesh=1000}]){Blood=100};
 var e=new Meitou.Simulation.Effect{Source=sid24.Slot,Target=vid24.Slot,Amount=12,Arg=0};
 land25.Invoke(sim24,[world24,e,new CombatSlot(),new CombatSlot(),shooter24,victim24,new CombatTechnique{StringId="test"},6,new DamagePacket(40,40,0,0,1,0)]);
 var entry=sim24.Log.Last();Console.WriteLine($"Melee weapon={sword} gear={n} cut={entry.Cut} blunt={entry.Blunt}");
 return entry.Cut+entry.Blunt;
}
Near(Strike25("plain",0),20);Near(Strike25("spare",0),80);Near(Strike25("crit",.4f),80);
Near(Strike25("",1),80);Near(Strike25("",0),20);
sim24=new CombatSystem([],new CombatConstants{DamageResistanceMax=.5f},gc,new BodyOptions(),null!,new CombatOptions{RecordLog=true});sim24.Schedule(world24);victim24.Stats![S.Toughness]=50;Near(Strike25("plain",1),60);victim24.Stats=new();victim24.Stats[S.Toughness]=50;Near(Strike25("plain",0),15);victim24.Stats=new();victim24.Stats[S.Toughness]=50;Wear25(1);Near(Impact24(0),75);Console.WriteLine("PASS retained toughness resistance 25%");
int Count25()=>Enumerable.Range(0,10000).Count(i=>Critical.Roll(world24,sid24,vid24.Slot,i,0,false,.25f));
int rolls25=Count25();if(rolls25!=Count25()||Math.Abs(rolls25-2500)>200)throw new Exception("critical roll");
Console.WriteLine($"PASS STEP 9-H melee, unarmed, crossbow, layering, spare, AP, stacking. 25% rolls: {rolls25}/10000");
var gear26=new Dictionary<string,Lolu.ESE.Effect[]>();
var sys26=new EquipmentSystem(gear26,_=>{});
c21.Medical=new MedicalState([]){Hunger=2};
c21.Stats![S.MartialArts]=50;
void Case26(float age,float enc,bool inside,float dust,float mult,float add,float expected){
 c21.Fighter=new Fighter(null,[piece with{Data=native with{UnarmedBonus=10}}]){EncumbranceFactor=enc};
 c21.Animal=age==1?null:new AnimalData{StringId="test"};
 c21.Stats!.Scale=age;
 place23[0]=inside?1:-1;
 c21.Medical!.ClearDust();if(dust>0)c21.Medical.DustStorm(dust,0);
 gear26["ma"]=Catalog.Read(new Dictionary<string,float>{{"ese martial arts mult",mult},{"ese martial arts bonus",add}});
 c21.Inventory!.Items.Clear();c21.Inventory.Items.Add(new(){Record="ma",Section="belt"});sys26.Schedule(w21);
 float attack=CombatSystem.AttackSkill(w21,0)!.Value;
 var skills=(float[])AccessTools.Method(hud,"EffectiveSkills").Invoke(null,[c21,c21.Medical,c21.Stats,null,gc,inside,inside,null])!;
 Console.WriteLine($"MA age={age} enc={enc} indoors={inside} dust={dust} mult={mult} add={add} attack={attack} HUD={skills[(int)S.MartialArts]}");
 Near(attack,expected);Near(CombatSystem.MeleeDefence(w21,0)!.Value,expected);Near(skills[(int)S.MartialArts],expected);
 if(age==1){
  var rows=(List<HudStatLine>)AccessTools.Method(hud,"Lines").Invoke(null,[c21,c21.Medical,c21.Stats,null,gc,inside,inside,1,null])!;
  var ma=rows.Single(x=>x.Stat==S.MartialArts);Near(ma.Value,expected);
  if(ma.Tip.Count(x=>x.Key.Contains("(ESE)"))!=1)throw new Exception("MA tooltip");
 }
 Near(c21.Stats.Stored(S.MartialArts),50);
 c21.Inventory.Items.Clear();sys26.Schedule(w21);
 Near(CombatSystem.AttackSkill(w21,0)!.Value,(60+(inside?8:0)-(int)(dust*10))*(.2f+.8f*enc)*age);
}
Case26(1,1,false,0,1.5f,10,95);
Case26(1,.375f,false,0,1.5f,10,47.5f);
Case26(.5f,1,false,0,1.5f,10,47.5f);
Case26(1,.5f,true,.3f,1.5f,10,60);
Case26(1,1,false,0,1,-70,10);
Case26(1,1,true,0,0,0,18);
Console.WriteLine("PASS STEP 10-B martial arts");
var gear27=new Dictionary<string,Lolu.ESE.Effect[]>();
var system27=new EquipmentSystem(gear27,_=>{});
var w27=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{system27});
var doctor27=new CharacterCold{Stats=new(),Inventory=new(),IsPlayer=true};
w27.Characters.Spawn(new CharacterHot(),doctor27,0);
void Care27(float level,float bonus,float multiplier,float other,float self,bool robot){
 var skill=robot?S.Robotics:S.Medic;
 var key=robot?"ese robotics":"ese medic";
 doctor27.Stats![S.Medic]=doctor27.Stats[S.Robotics]=level;
 gear27["kit"]=Catalog.Read(new Dictionary<string,float>{{key+" bonus",bonus},{key+" mult",multiplier}});
 doctor27.Inventory!.Items.Add(new(){Record="kit",Section="belt"});
 system27.Schedule(w27);
 float Skill27(bool me,bool repair)=>Call("FirstAid.FirstAidSystem","SkillOf",doctor27.Stats,me,repair);
 Near(Skill27(false,robot),other);Near(Skill27(true,robot),self);
 Near(Skill27(true,!robot),level*.8f);Near(Skill27(false,!robot),level);
 Near(doctor27.Stats.Stored(skill),level);
 Console.WriteLine($"Care {skill} base={level} mult={multiplier} add={bonus} other={other} self={self}");
 doctor27.Inventory.Items.Clear();system27.Schedule(w27);
 Near(Skill27(true,robot),level*.8f);Near(Skill27(false,robot),level);
}
foreach(bool repair27 in new[]{false,true}){
 Care27(50,7,1.1f,62,49.6f,repair27);
 Care27(50,10,1,60,48,repair27);
 Care27(50,0,1.5f,75,60,repair27);
 Care27(50,-10,1,40,32,repair27);
 Care27(5,-10,1,0,0,repair27);
 Care27(0,10,1,10,8,repair27);
}
Console.WriteLine("PASS STEP 10-C self-treatment, self-repair, other, isolation, floor, unequip");
Wear25(0);bowCrit25=0;
victim24.Inventory=new();
victim24.Fighter=new Fighter(null,[piece with{Data=plate24,PierceDefence=40}]);
var stats28=victim24.Stats=new CharacterStats();
var effects28=new Dictionary<string,Lolu.ESE.Effect[]>();
var sys28=new EquipmentSystem(effects28,_=>{});
Lolu.ESE.Effect[] Tough28(float m,float a)=>Catalog.Read(new Dictionary<string,float>{{"ese toughness mult",m},{"ese toughness bonus",a}});
effects28["combined"]=Tough28(1.1f,7);
effects28["plus"]=Tough28(1,7);effects28["minus"]=Tough28(1,-7);
effects28["mult"]=Tough28(1.1f,0);effects28["floor"]=Tough28(1,-70);
effects28["other"]=Catalog.Read(new Dictionary<string,float>{{"ese strength bonus",7}});
void Test28(float age,string gear,float expected,bool turret=false,bool critical=false,float ap=1){
 stats28.Scale=age;stats28[S.Toughness]=50;
 victim24.Inventory.Items.Clear();
 if(gear!="none")victim24.Inventory.Items.Add(new(){Record=gear,Section="head"});
 if(gear=="cancel"){
  victim24.Inventory.Items.Add(new(){Record="plus",Section="belt"});
  victim24.Inventory.Items.Add(new(){Record="minus",Section="boots"});
 }
 sys28.Schedule(world24);
 Near(stats28[S.Toughness],expected); if(gear=="combined")Near(stats28.ScaledToughness,50*age*1.1f+7);
 bowCrit25=critical?1:0;
 float pierce=Impact24(ap,turret);
 float raw=critical?100:100-40*(1-(turret?0:ap));
 float want=raw*(1-.005f*expected);
 Console.WriteLine($"10D scale={age} gear={gear} toughness={expected} pierce={pierce} expected={want}");
 Near(pierce,want);
}
foreach(float scale28 in new[]{.5f,1f,1.2f}){
 Test28(scale28,"none",50);Test28(scale28,"other",50);Test28(scale28,"cancel",50);
 Test28(scale28,"combined",62);Test28(scale28,"plus",57);Test28(scale28,"minus",43);
 Test28(scale28,"none",50);
}
Test28(.5f,"mult",55);Test28(.5f,"floor",0);
Test28(.5f,"combined",62,turret:true);
Test28(.5f,"combined",62,ap:.5f);
Test28(.5f,"combined",62,critical:true,ap:0);
Console.WriteLine("PASS STEP 10-D2 Meitou ranged toughness, neutral, other, cancel, removal, cap, turret, AP, critical");
sealed record Pulse:SimCommand,IPausedCommand;
