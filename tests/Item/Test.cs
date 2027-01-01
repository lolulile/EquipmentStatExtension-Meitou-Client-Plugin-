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
using System.Diagnostics;
using Meitou.Game.Ui;
void B(string label,int n,Action f){
 for(int i=0;i<20;i++)f();
 double[] us=new double[7],bytes=new double[7];
 for(int j=0;j<7;j++){
 long a=GC.GetAllocatedBytesForCurrentThread(),t=Stopwatch.GetTimestamp();
 for(int i=0;i<n;i++)f();
 us[j]=Stopwatch.GetElapsedTime(t).TotalMicroseconds/n;
 bytes[j]=(GC.GetAllocatedBytesForCurrentThread()-a)/(double)n;
 }
 Array.Sort(us);Array.Sort(bytes);
 Console.WriteLine($"{label,-29} {us[3],10:F3} us {bytes[3],10:F1} B");
}
var cache=new ItemFields();
Meitou.Data.GameRecord Make(FcsRecordType t,int n){
 var r=new FcsRecord{StringId="same",RecordType=t,Name="item",Flags=1};
 foreach(var d in Catalog.All.Take(Math.Max(n,0))){r.Floats[d.Mult]=1.1f;r.Floats[d.Add]=n==1?-4:7;}
 if(n<0||n==28){
 foreach(var k in new[]{"acid protection","burning protection","gas protection","duststorm protection","heal rate mult","indoor combat speed mult","critical hit chance","darkness penalty reduction","hunger rate mult"})r.Floats["ese "+k]=n==-2?0:.35f;
 r.Floats["armour penetration"]=-.5f;
 }
 return Meitou.Data.GameRecord.Local(r,"local");
}
IEnumerable<UiItemTooltipLine> Old(Meitou.Data.GameRecord record){
        var effects=Catalog.Read(record.Floats);
        var special=Special.Read(record.Type,record.Floats);
        if(effects.Length==0&&!special.HasWeather&&special.Hunger==1&&special.Heal==1&&special.Dark==0&&special.Indoor==1&&special.Pen==0&&special.Crit==0)return [];
        string after = record.Type switch {
            FcsRecordType.Armour => "[Skills]",
            FcsRecordType.Weapon => "Blood loss",
            FcsRecordType.Crossbow => "Damage:",
            FcsRecordType.Container => "Dodge skill effect",
            _ => "Weight" };
        bool ja=EseText.Current==1;
        return Tips.ItemRows(effects,special,ja,after);
}
int count=0;
foreach(var t in new[]{FcsRecordType.Item,FcsRecordType.Weapon,FcsRecordType.Crossbow,FcsRecordType.Armour,FcsRecordType.Container,FcsRecordType.LimbReplacement}){
 var records=new[]{0,1,27,28,-1,-2}.Select(n=>Make(t,n)).ToArray();
 foreach(var lang in new[]{"en_GB","ja_JP","zh_CN","de_DE","fr_FR","ru_RU","pt_BR","es_ES","ko_KR"}){
 Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code=lang});
 foreach(bool integrated in new[]{false,true}){
 WeatherPatch.Integrated=integrated;
 foreach(var r in records){
 var data=cache.Get(r);
 if(!ReferenceEquals(data,cache.Get(r))||!Old(r).SequenceEqual(Tips.RowsFor(t,data))||data.Spec!=Special.Read(t,r.Floats))throw new Exception($"Mismatch {lang} {t}");
 var original=Tips.RowsFor(t,data).ToArray();
 foreach(bool colors in new[]{true,false}){
  Plugin.Settings.UseEseTextColors=colors;
  Plugin.Settings.ShowEseLabel=false;
  var expected=original.Select(l=>colors||!integrated?l:l with {Style=null}).ToArray();
  var want=expected.Select(l=>l with {Label=l.Label.Replace(" (ESE)","")}).ToArray();
  if(want.Any(l=>l.Label.Contains("(ESE)"))||!Tips.RowsFor(t,data).SequenceEqual(want)||!Tips.RowsFor(t,data).SequenceEqual(want))
   throw new Exception($"hidden item {lang} {t}");
  Plugin.Settings.ShowEseLabel=true;
  if(!expected.SequenceEqual(Tips.RowsFor(t,data)))throw new Exception("restore item");
 }
 Plugin.Settings.UseEseTextColors=true;
 count++;
 }
 }}
 var prev=cache.Get(records[1]);cache.Reset();
 if(ReferenceEquals(prev,cache.Get(records[1])))throw new Exception("reset failed");
}
Console.WriteLine($"PASS v0.0.45 item ON/OFF/OFF/ON both color options, STEP 11-E {count} comparisons, same ID, reload, weather, order, style");
Meitou.Localisation.Loc.Use(Meitou.Localisation.GameLanguage.English with {Code="ja_JP"});
int sink=0;
foreach(int n in new[]{0,1,27}){
 var r=Make(FcsRecordType.Item,n);
 B("old parse "+n,5000,()=>{sink+=Catalog.Read(r.Floats).Length+(Special.Read(r.Type,r.Floats).Any?1:0);});
 B("new lookup "+n,5000,()=>{var v=cache.Get(r);sink+=v.Effects.Length+(v.Spec.Any?1:0);});
 B("old rows "+n,1000,()=>{foreach(var row in Old(r))sink+=row.Label.Length;});
 B("new rows "+n,1000,()=>{foreach(var row in Tips.RowsFor(r.Type,cache.Get(r)))sink+=row.Label.Length;});
}
Console.WriteLine("sink="+sink);
