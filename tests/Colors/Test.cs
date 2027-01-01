using HarmonyLib;
using Lolu.ESE;
using Meitou.Game.Ui;
using Meitou.Data.Ui;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Localisation;
using System.Runtime.CompilerServices;
using S=Meitou.Data.Gameplay.Bodies.StatsEnumerated;
using F=Meitou.Data.Fcs.FcsRecordType;
using T=Meitou.Game.Ui.TooltipTone;
void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var api=typeof(UiHost).Assembly;
var rt=api.GetType("Meitou.Game.Ui.TooltipRuntime",true)!;
var player=RuntimeHelpers.GetUninitializedObject(api.GetType("Meitou.Game.PlayerInterface",true)!);
var ui=new UiHost();
AccessTools.Field(player.GetType(),"_uiHost").SetValue(player,ui);
var runtime=Activator.CreateInstance(rt,player)!;
var add=AccessTools.Method(rt,"AddModRows");
var tip=Activator.CreateInstance(add.GetParameters()[1].ParameterType,["test","","test",1,1f,1f,"",50,0f,0f,0,null,null])!;
var tips=AccessTools.Property(typeof(UiHost),"ItemTips").GetValue(ui)!;
UiItemTooltipLine[] source=[];
Func<UiItemTooltipContext,IEnumerable<UiItemTooltipLine>> get=_=>source;
AccessTools.Method(tips.GetType(),"Add").Invoke(tips,["test",get]);
TipLimit.Apply(new Harmony("ese.45.limit"));
WeatherPatch.Install(new Harmony("ese.45.colors"),_=>null,Console.WriteLine);
Check(WeatherPatch.Integrated,"missing hook");
var draw=AccessTools.Method(rt,"AddTipText");
string Paint(string text,T tone,bool plate,string? ink=null){
 var controls=new List<UiControl>();
 draw.Invoke(null,[controls,"test","value",0,new UiRect(0,0,200,20),text,"Left Top",tone,plate,ink]);
 return controls.Single().Properties["TextColour"];
}
var native=AccessTools.Method(rt,"ArmourRow");
var hud=AccessTools.Method(typeof(World).Assembly.GetType("Meitou.Simulation.Bodies.HudTips"),"Signed");
string Signed(int n)=>(string)hud.Invoke(null,[n])!;
var file=Path.GetTempFileName();
int n=0,good=0,bad=0;
try{
 File.WriteAllText(file,"<MyGUI><Property key='Good' value='112233'/><Property key='Bad' value='cc7700'/><Property key='Title' value='aa9999'/><Property key='Secondary' value='223311'/></MyGUI>");
 foreach(bool custom in new[]{false,true}){
 MyGuiColours.LoadPalette(custom?file:null);
 foreach(bool plate in new[]{false,true}){
 foreach(bool colors in new[]{true,false,true}){
 Plugin.Settings.UseEseTextColors=colors;
 foreach(bool label in new[]{true,false}){
 Plugin.Settings.ShowEseLabel=label;
 foreach(string lang in new[]{"en_GB","ja_JP","zh_CN","de_DE","fr_FR","ru_RU","pt_BR","es_ES","ko_KR"}){
 Loc.Use(GameLanguage.English with {Code=lang});
 foreach(var type in new[]{F.Armour,F.Weapon,F.Crossbow,F.Container,F.LimbReplacement,F.Item}){
 var rec=new FcsRecord{RecordType=type,StringId="test",Name="test",Flags=1};
 rec.Floats[Catalog.All[0].Add]=-4;
 rec.Floats[Catalog.All[0].Mult]=1.1f;
 rec.Floats["ese hunger rate mult"]=.5f;rec.Floats["ese heal rate mult"]=.8f;
 rec.Floats["ese indoor combat speed mult"]=1.2f;rec.Floats["ese darkness penalty reduction"]=.2f;
 rec.Floats["ese critical hit chance"]=.2f;rec.Floats["armour penetration"]=-.4f;
 var data=new ItemFields.Parsed(Meitou.Data.GameRecord.Local(rec,"local"));
 var rows=Tips.RowsFor(type,data).ToArray();
 Check(rows.Length==(type==F.Crossbow?8:7),"item count "+rows.Length);
 var other=new UiItemTooltipLine(rows[0].Label,new string(rows[0].Value!.AsSpan()));
 source=[..rows,other];
 var lines=new List<TooltipLine>{new(other.Label,other.Value!,T.Grey,T.Cyan)};
 add.Invoke(runtime,[lines,tip]);
 Check(lines.Count==rows.Length+2 && lines[0].KeyTone==T.Grey && lines[^1]==new TooltipLine(other.Label,other.Value!),"foreign row "+type+" count="+lines.Count+" last="+lines[^1]);
 for(int i=0;i<rows.Length;i++){
 var row=lines[i+1];
 bool plus=i is 0 or 2 or 4 or 5 || i==rows.Length-1;
 var arm=(TooltipLine)native.Invoke(null,[new ArmourTooltip.Line("x","1",ArmourTooltip.LineKind.Effect,plus?1:-1)])!;
 var key=type switch{ F.Armour or F.LimbReplacement=>arm.KeyTone,F.Container when row.Value.Contains('x')=>T.Main,_=>T.Ink};
 Check(row.Key==rows[i].Label && row.Value==rows[i].Value && row.Key.Contains("(ESE)")==label,"content");
 var val=Paint(row.Value,row.ValueTone,plate,row.ValueColour);
 if(colors){
 Check(val==MyGuiColours.Named("UnusedTestName",plus?"a8b774":"bf4834")&&row.KeyTone==T.Default,"old color "+type+" "+i+" "+row+" "+val);
 }else{
 Check(row.KeyTone==key&&row.ValueTone==arm.ValueTone&&row.KeyColour==null&&row.ValueColour==null,"tones "+i+" "+row);
 Check(val==Paint("ref",arm.ValueTone,plate)&&Paint(row.Key,row.KeyTone,plate,row.KeyColour)==Paint("ref",key,plate),"native");
 if(plus)good++;else bad++;
 }
 }
 n++;
 }
 var detail=Order.Detail(new HudStatLine("test",51,50),S.Strength,new Lolu.ESE.Effect(0,-4,1.1f),50,51,false);
 string expected=colors?"#bf4834":Signed(-4)[..7];
 Check(detail[0].Value=="#a8b7741.10x "+expected+"-4"&&detail[1].Value==(colors?"#a8b77451":"51"),"HUD "+detail[0]);
 if(!colors){
 var minus=UiTooltips.SplitTag(expected+"-4");
 Check(Paint(minus.Text,minus.Tone,plate)==Paint("-4",T.Bad,plate),"HUD paint");
 }
 }
 }
 }
 Console.WriteLine($"PASS colors custom={custom} plate={plate} Good={Paint("test",T.Good,plate)} Bad={Paint("test",T.Bad,plate)}");
 }
 }
}finally{MyGuiColours.LoadPalette(null);File.Delete(file);}
Check(n==1296&&good>0&&bad>0,"coverage");
Console.WriteLine($"PASS v0.0.45 UI cases={n} nativeGood={good} nativeBad={bad} independent labels, foreign rows, HUD");
