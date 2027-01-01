using Lolu.ESE;
using Meitou.Data.Fcs;
using System.Globalization;
using System.Security.Cryptography;
using System.Numerics;
using System.Text.RegularExpressions;
const string digest="7E3C1A709DA97594981B2EF36EE424BEA1B04B56D7A4FA24730831830FD316B8";
const string shared="[ARMOUR,WEAPON,CROSSBOW,CONTAINER,ITEM,LIMB_REPLACEMENT]";
var path=args.Single();
var defaults=new Dictionary<string,float>(StringComparer.Ordinal);
string section="",group="";
void Check(bool ok,string what){if(!ok)throw new InvalidDataException(what);}
foreach(var raw in File.ReadLines(path)){
 var line=raw.Trim();
 if(line=="")continue;
 if(line.StartsWith('[')){section=line;group="";continue;}
 if(line.EndsWith(':')){group=line;continue;}
 var m=Regex.Match(line,"^([^:]+): +(-?[0-9]+[.][0-9]+) +\".*\"$");
 Check(m.Success,line);
 string key=m.Groups[1].Value;
 float value=float.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
 Check(defaults.TryAdd(key,value),"Duplicate "+key);
 bool ap=key=="armour penetration";
 Check(ap?section=="[CROSSBOW]"&&group=="damage:":section==shared&&group.StartsWith("ESE "),key+" scope");
 Check(value==(key.EndsWith(" protection")?-1:key.EndsWith(" mult")?1:0),key+" default");
}
Check(defaults.Count==64&&Catalog.All.Length==27,"Field count");
var types=new[]{FcsRecordType.Armour,FcsRecordType.Weapon,FcsRecordType.Crossbow,FcsRecordType.Container,FcsRecordType.Item,FcsRecordType.LimbReplacement};
int tests=0;
string[] extra=["ese acid protection","ese burning protection","ese duststorm protection","ese gas protection","ese hunger rate mult","ese heal rate mult","ese darkness penalty reduction","ese indoor combat speed mult","ese critical hit chance","armour penetration"];
foreach(var type in types){
 var idle=Special.Read(type,defaults);
 Check(!idle.Any&&Catalog.Read(defaults).Length==0,"Non-neutral defaults");
 foreach(var key in defaults.Keys){
  var f=new Dictionary<string,float>(defaults){[key]=.25f};
  var rows=Catalog.Read(f);
  var spec=Special.Read(type,f);
  int idx=Array.IndexOf(extra,key);
  if(idx<0){
   int n=Array.FindIndex(Catalog.All,d=>d.Mult==key||d.Add==key);
   Check(n>=0&&rows.Length==1&&!spec.Any&&rows[0]==(Catalog.All[n].Mult==key?new Lolu.ESE.Effect(n,0,.25f):new Lolu.ESE.Effect(n,.25f,1)),key);
  }else{
   var v=new Vector4(-1);if(idx<4)v[idx]=.25f;
   var expected=idx switch{
    <4=>idle with{Weather=v},4=>idle with{Hunger=.25f},5=>idle with{Heal=.25f},
    6=>idle with{Dark=.25f},7=>idle with{Indoor=.25f},8=>idle with{Crit=.25f},
    _=>idle with{Pen=type==FcsRecordType.Crossbow?.25f:0}};
   Check(rows.Length==0&&spec==expected,key+" "+type);
  }
  tests++;
 }
 Console.WriteLine($"PASS {type}: 63 common fields, AP enabled={type==FcsRecordType.Crossbow}");
}
Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))==digest,"Expected exact ESE 0.0.147 definition");
Console.WriteLine($"PASS STEP 10-R-1 64 fields, {tests} reader checks, exact v0.0.147");
