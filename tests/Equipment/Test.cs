using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Lolu.ESE;
using S=Meitou.Data.Gameplay.Bodies.StatsEnumerated;

Order.Install(new Harmony("ese.test10e"),Console.WriteLine);
var ordinary=new Dictionary<string,Lolu.ESE.Effect[]>();
var special=new Dictionary<string,Special>();
ItemInstance Make(string name,FcsRecordType type,string section,int points,int y=0){
 var f=new Dictionary<string,float>{{"ese strength bonus",points},{"ese heal rate mult",1+points/100f},{"ese critical hit chance",points/100f},{"ese indoor combat speed mult",1+points/100f},{"ese acid protection",points/100f}};
 ordinary[name]=Catalog.Read(f);special[name]=Special.Read(type,f);
 return new(){Record=name,Type=type,Section=section,Y=y};
}
var sys=new EquipmentSystem(ordinary,_=>{},special);
var w=new World(new WorldSettings(),new OpenGroundWalkability((x,y)=>0),new ITickSystem[]{sys});
var bag=new Inventory();var items=bag.Items;
var med=new MedicalState(Enumerable.Range(0,4).Select(i=>new HealthPart(new BodyPartTemplate{StringId="part"+i,Type=i<2?BodyPartType.Arm:BodyPartType.Leg,CollapsePart=i%2==0?4:2},100,100)).ToArray());
var c=new CharacterCold{Stats=new(),Inventory=bag,Medical=med};
c.Stats[S.Strength]=50;
var id=w.Characters.Spawn(new CharacterHot(),c,0);
var a=Make("A",FcsRecordType.Weapon,"back",2);
var b=Make("B",FcsRecordType.Weapon,"back",3,1);
var h=Make("H",FcsRecordType.Weapon,"hip",5);
var bow=Make("bow",FcsRecordType.Crossbow,"back",7);
WeaponInstance TestWeapon(string key,int indoor)=>new(new WeaponData{StringId=key,SkillCategory=1},default(WeaponStats) with{IndoorsMod=indoor});
var fighter=c.Fighter=new Fighter(TestWeapon("H",1)){BackWeapon=TestWeapon("A",-3)};
var sight=w.Sight;
AccessTools.Field(sight.GetType(),"_count").SetValue(sight,1);
AccessTools.Field(sight.GetType(),"_place").SetValue(sight,new[]{0});
AccessTools.Field(sight.GetType(),"_onTop").SetValue(sight,new[]{false});
void Near(float x,float y){if(!float.IsFinite(x)||Math.Abs(x-y)>.0001)throw new Exception($"{x} vs {y}");}
void Row(string name,int pts,float heal,float crit=0,float indoor=1){
 sys.Schedule(w);
 var x=WeatherPatch.For(c);
 Console.WriteLine($"{name}: STR={c.Stats.Strength} heal={x.Heal:F6} acid={x.Configured.X:F2} passiveCrit={x.Crit:F2} passiveIndoor={x.Indoor:F5}");
 Near(c.Stats.Strength,50+pts);Near(c.Stats.Stored(S.Strength),50);Near(x.Heal,heal);Near(x.Configured.X,pts/100f);Near(x.Crit,crit);Near(x.Indoor,indoor);
}
void Hand(bool right,bool left,bool inside,string expected,float bonus){
 fighter.SetHands(right,left,inside);
 string active=fighter.Weapon?.Data.StringId??"none";
 if(active!=expected)throw new Exception(active);
 var rate=(float)AccessTools.Method(typeof(Indoor),"Scale").Invoke(null,[1f,w,0,c])!;
 var chance=Indoor.WeaponCrit(w,active,FcsRecordType.Weapon);
 Console.WriteLine($"active={active} indoorRate={rate} weaponCrit={chance}");
 Near(rate,1+bonus);Near(chance,bonus);
}
items.Add(a);items.Add(h);Row("back+hip",7,1.02f*1.05f);
var markers=w.Modifiers.ForCharacter(id);
var target=ModifierTarget.Of(S.Strength);
markers.Remove("Lolu_ESE_Meitou.stats",target,ModifierOp.Multiply);
Row("marker restored",7,1.02f*1.05f);
if(!markers.All.Any(m=>m.Key=="Lolu_ESE_Meitou.stats"&&m.Target==target&&m.Amount==1))throw new Exception("missing marker");
markers.Set("Lolu_ESE_Meitou.stats",target,ModifierOp.Multiply,2);
sys.Schedule(w);
if(!markers.All.Any(m=>m.Key=="Lolu_ESE_Meitou.stats"&&m.Target==target&&m.Amount==1))throw new Exception("wrong marker");
items.Add(b);Row("back A+B and hip H",7,1.02f*1.05f);
Hand(true,true,false,"A",.02f);Hand(true,true,true,"H",.05f);Hand(false,false,false,"none",0);
Row("no usable arm",7,1.02f*1.05f);
items.Remove(a);Row("next B",8,1.03f*1.05f);
items.Insert(0,new ItemInstance{Type=FcsRecordType.Weapon,Record="plain",Section="back"});Row("plain first",5,1.05f);
items[0]=bow;Row("bow first",12,1.07f*1.05f);
items[0]=a;b.Section="hip";Row("second hip",7,1.02f*1.05f);
items.Remove(h);Row("hip promoted",5,1.02f*1.03f);
items.Insert(1,h);
b.Section="main";Row("B main",7,1.02f*1.05f);
b.Section="backpack_content";Row("B backpack_content",7,1.02f*1.05f);
items.Remove(b);var pack=new ItemInstance{Record="plain",Type=FcsRecordType.Container,Section="backpack_attach",Contents=new()};
pack.Contents.Items.Add(b);items.Add(pack);Row("B nested",7,1.02f*1.05f);
items.Clear();items.Add(bow);items.Add(h);Row("crossbow + hip",12,1.07f*1.05f);
items.Clear();items.Add(a);items.Add(a);Row("same reference twice",2,1.02f);
items.RemoveAt(1);items.Add(Make("A",FcsRecordType.Weapon,"back",2,1));Row("different instances same record",2,1.02f);
items.Clear();c.Fighter=new Fighter(null);
for(int i=0;i<4;i++){
 var key="limb"+i;
 var limb=Make(key,FcsRecordType.LimbReplacement,"main",10);
 items.Add(limb);Row(key+" spare",0,1);
 var data=new LimbReplacement{StringId=key,Slot=50+i,HpLow=100,HpHigh=100};
 limb.Section=LimbReplacement.SlotOf(i);
 if(!med.FitReplacement(data,limb))throw new Exception(key);
 Row(key+" fitted",10,1.1f,.1f,1.1f);
 items.Remove(limb);
 items.Add(new ItemInstance{Record=key,Section=limb.Section,Type=FcsRecordType.LimbReplacement});
 Row(key+" different instance same record",0,1);
 items.RemoveAt(items.Count-1);items.Add(limb);
 limb.Section=LimbReplacement.SlotOf((i+1)%4);Row(key+" wrong slot",0,1);
 limb.Section="belt";Row(key+" ordinary slot",0,1);
 limb.Section=LimbReplacement.SlotOf(i);
 c.Medical=null;Row(key+" missing medical",0,1);c.Medical=med;
 w.Commands.Enqueue(new TestPulse(){Tick=w.Tick});w.ApplyPausedInterfaceCommands();Near(c.Stats.Strength,60);
 if(med.RemoveReplacement(i)!=limb)throw new Exception("remove");
 w.Commands.Enqueue(new TestPulse(){Tick=w.Tick});w.ApplyPausedInterfaceCommands();Near(c.Stats.Strength,50);Near(WeatherPatch.For(c).Heal,1);
 Row(key+" stale section after removal",0,1);
 limb.Section="main";Row(key+" removed",0,1);
}
items.Clear();
var belt=Make("belt",FcsRecordType.Item,"belt",4);items.Add(belt);items.Add(Make("pack",FcsRecordType.Container,"backpack_attach",6));
Row("belt + pack",10,1.04f*1.06f,.10f,1.04f*1.06f);
items.Clear();Row("all removed",0,1);
for(int i=0;i<4;i++){
 var key="full"+i;
 var unit=Make(key,FcsRecordType.LimbReplacement,LimbReplacement.SlotOf(i),10);
 items.Add(unit);
 if(!med.FitReplacement(new LimbReplacement{StringId=key,Slot=50+i,HpLow=100,HpHigh=100},unit))throw new Exception(key);
}
Row("4 limbs",40,1.4641f,.4f,1.4641f);
items.Add(Make("reserve",FcsRecordType.LimbReplacement,"main",25));
Row("4 limbs plus spare",40,1.4641f,.4f,1.4641f);
var fitted=med.LimbPart(0)!.ReplacementItem!;
items.Remove(fitted);Row("INVALID fitted item absent from inventory",30,1.331f,.3f,1.331f);
items.Add(fitted);Row("restored inventory",40,1.4641f,.4f,1.4641f);
for(int i=0;i<4;i++)med.RemoveReplacement(i)!.Section="main";
Row("4 removed",0,1);
b.Section="back";items.Clear();items.Add(a);items.Add(b);items.Add(h);fighter.SetHands(true,true,false);c.Fighter=fighter;
w.Commands.Enqueue(new TestPulse(){Tick=w.Tick});w.ApplyPausedInterfaceCommands();Near(c.Stats.Strength,57);
a.Section="main";w.Commands.Enqueue(new TestPulse(){Tick=w.Tick});w.ApplyPausedInterfaceCommands();Near(c.Stats.Strength,58);
Console.WriteLine("Paused transfer 57 -> 58");
Console.WriteLine("PASS STEP 11-B equipment and marker restore");
sealed record TestPulse:SimCommand,IPausedCommand;
