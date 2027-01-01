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
var npc=new CharacterCold{Stats=new(),Inventory=new(),Medical=new MedicalState([]),Race=new RaceData(),IsPlayer=false,Fighter=new Fighter(null)};
var nid=w.Characters.Spawn(new CharacterHot(),npc,0);
c.Fighter=new Fighter(null);
w.RunTick(false);
var stat=S.Cooking;
var d=Catalog.All.Single(x=>x.Stat==stat);
gear["flat"]=Catalog.Read(new Dictionary<string,float>{{d.Add,10}});
gear["ratio"]=Catalog.Read(new Dictionary<string,float>{{d.Mult,1.2f}});
gear["fixed"]=Catalog.Read(new Dictionary<string,float>{{d.Mult,0},{d.Add,60}});
void Set(CharacterCold ch,string key,float b){
 ch.Stats![stat]=b;ch.Inventory!.Items.Clear();
 if(key!="")ch.Inventory.Items.Add(new ItemInstance{Record=key,Section="belt",Type=FcsRecordType.Item});
 eq.Schedule(w);
}
var type=typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.Hud.MeitouStatsWindow");
var read=AccessTools.Method(type,"ReadStat");
var tip=AccessTools.Method(type,"HudLineTip");
var all=AccessTools.Method(typeof(World),"AllSkillsOf");
var hud=AccessTools.Method(typeof(World),"MakeHud");
CharacterSnapshot Snap(CharacterCold ch,CharacterId who){
 var s=new CharacterSnapshot(who,null,Vector3.Zero,0,[]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"AllSkills").Invoke(s,[all.Invoke(null,[ch,ch.Stats])]);
 AccessTools.PropertySetter(typeof(CharacterSnapshot),"Hud").Invoke(s,[hud.Invoke(w,[who,ch,ch.Medical,ch.Race,ch.Stats,new CharacterHot{MaxSpeed=30},null,Meitou.Data.Gameplay.GameConstants.Default,false,false,null])]);
 return s;
}
void Check(CharacterSnapshot s,float b,string term){
 var t=(string?)tip.Invoke(null,[s,stat])??"";
 var v=((float,int,int,float,float))read.Invoke(null,[s,stat])!;
 if(v.Item1!=b||v.Item4!=b-MathF.Floor(b)||(term==""?t.Contains("(ESE)"):!t.Contains(term)||!t.EndsWith("\t60")))throw new Exception($"{b} {term} {t} {v}");
}
Set(c,"flat",50);Set(npc,"ratio",50);
var a=Snap(c,id);var b=Snap(npc,nid);
if(ReferenceEquals(a.AllSkills,b.AllSkills)||!ReferenceEquals(a.AllSkills,Snap(c,id).AllSkills))throw new Exception("identity");
Set(c,"ratio",50);var swapped=Snap(c,id);
Set(npc,"",50);var off=Snap(npc,nid);
Set(c,"fixed",40.25f);var early=Snap(c,id);
Set(c,"fixed",40.75f);var late=Snap(c,id);
Set(c,"",50);
for(int i=0;i<100;i++){
 Check(a,50,"+10");Check(b,50,"1.20x");Check(off,50,"");Check(swapped,50,"1.20x");
 Check(early,40.25f,"+60");Check(late,40.75f,"+60");
}
Console.WriteLine("PASS STEP 11-D player/NPC, retained snapshots, same total, unequip, fractional XP, 600 checks");
