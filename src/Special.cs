using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Weather;
using System.Numerics;
using System.Runtime.CompilerServices;
using W=Meitou.Data.World.WeatherAffecting;
namespace Lolu.ESE;

internal readonly record struct Special(FcsRecordType Type,Vector4 Weather,float Hunger,float Heal,float Dark,float Indoor,float Crit,float Pen)
{
    internal static readonly W[] Kinds=[W.Acid,W.Burning,W.DustStorm,W.Gas];
    static readonly string[] Keys=["ese acid protection","ese burning protection","ese duststorm protection","ese gas protection"];
    internal bool HasWeather=>Weather!=new Vector4(-1);
    internal bool Any=>HasWeather||Hunger!=1||Heal!=1||Dark!=0||Indoor!=1||Crit!=0||Pen!=0;
    internal static Special Read(FcsRecordType type,IReadOnlyDictionary<string,float> f)
    {
        float Get(string key,float fallback=0)=>f.TryGetValue(key,out var v)&&float.IsFinite(v)?v:fallback;
        float Mult(string key){float m=Get(key,1);return m>=0?m:1;}
        var p=new Vector4(-1);
        for(int i=0;i<4;i++){
            float v=Get(Keys[i],-1);
            if(v>=0&&v<=1)p[i]=v;
        }
        return new(type,p,Get("ese hunger rate mult",1),Mult("ese heal rate mult"),
            Math.Clamp(Get("ese darkness penalty reduction"),0,1),Mult("ese indoor combat speed mult"),
            Math.Clamp(Get("ese critical hit chance"),0,1),type==FcsRecordType.Crossbow?Math.Min(1,Get("armour penetration")):0);
    }
    internal IEnumerable<UiItemTooltipLine> Describe(bool ja,string after)
    {
        for(int i=0;i<4;i++){
            float v=Weather[i]; if(v<0)continue;
            var ink=(v>0?new Vector4(168,183,116,255):new Vector4(191,72,52,255))/255f;
            yield return new UiItemTooltipLine("-"+(i switch {0=>EseText.Acid,1=>EseText.Burn,2=>EseText.Dust,_=>EseText.Gas})[EseText.Lang(ja)]+EseText.Suffix,FormattableString.Invariant($"{v*100:0.##}%"))
                {After=after,Style=new UiLineStyle(Value:ink)};
        }
    }
}
// Weapon-specific effects remain in the per-record catalog until the attack is resolved.
internal struct SpecialSum
{
    internal Vector4 Configured,Removed;
    internal float Hunger,Heal,Dark,Indoor,Crit;
    internal bool Present,HasWeather;
    public SpecialSum(){Removed=Vector4.Zero;Hunger=Heal=Indoor=1;}
    internal void Include(Special x)
    {
        Present=true;HasWeather|=x.HasWeather;
        Configured+=Vector4.Max(Vector4.Zero,x.Weather);
        Hunger*=x.Hunger; Heal*=x.Heal; Dark=Math.Min(1,Dark+x.Dark);
        if(x.Type is not (FcsRecordType.Weapon or FcsRecordType.Crossbow)){
            Indoor*=x.Indoor;Crit=Math.Min(1,Crit+x.Crit);
        }
    }
    internal void RemoveNative(ArmourData a,Special x)
    {
        for(int i=0;i<4;i++)if(x.Weather[i]>=0&&a.Protects(Special.Kinds[i]))Removed[i]+=a.WeatherProtectionAmount;
    }
}
internal static class WeatherPatch
{
    sealed class State {internal SpecialSum Value;}
    static readonly ConditionalWeakTable<CharacterCold,State> States=new();
    static Func<string,Special?>? lookup;
    internal static void Update(CharacterCold c,SpecialSum sum,Action<string> log)
    {
        if(!sum.Present&&!States.TryGetValue(c,out _))return;
        var state=States.GetValue(c,_=>new State());
        if(c.IsPlayer && (state.Value.HasWeather!=sum.HasWeather||state.Value.Configured!=sum.Configured||state.Value.Removed!=sum.Removed))
            log($"[ESE9B] weather Acid/Burning/Dust/Gas configured={sum.Configured} replaced={sum.Removed}");
        if(!sum.Present){States.Remove(c);return;}
        if(!float.IsFinite(sum.Hunger))sum.Hunger=1;
        if(!float.IsFinite(sum.Heal))sum.Heal=1;
        if(!float.IsFinite(sum.Indoor))sum.Indoor=1;
        state.Value=sum;
    }
    internal static SpecialSum For(CharacterCold c)=>States.TryGetValue(c,out var s)?s.Value:new SpecialSum();
    static void Protection(CharacterCold __0,W __1,ref float __result)
    {
        int i=Array.IndexOf(Special.Kinds,__1);
        if(i<0||!States.TryGetValue(__0,out var state))return;
        var x=state.Value;
        if(x.Removed[i]==0&&x.Configured[i]==0)return;
        float result=(__result-x.Removed[i])+x.Configured[i];
        if(float.IsFinite(result))__result=Math.Max(0,result);
    }
    internal static bool Integrated;
    static System.Reflection.PropertyInfo? recordId;
    static void BeforeMods(List<TooltipLine> __0,object __1){
        if(recordId?.GetValue(__1) is string id && lookup?.Invoke(id) is Special s && s.HasWeather)Merge(__0,s);
    }
    internal static void Merge(List<TooltipLine> lines,Special s){
        string header="["+Meitou.Localisation.Loc.Tr("Weather Protections")+"]";
        string[] names=["Acid","Burning","Duststorms","Gas"];
        int h=lines.FindIndex(l=>l.Key==header);
        int end=h+1;
        var keys=names.Append("Rain").Select(n=>"-"+Meitou.Localisation.Loc.Tr(n)).ToArray();
        if(h>=0)while(end<lines.Count&&keys.Contains(lines[end].Key))end++;
        foreach(int i in new[]{2,0,1,3}){
            float fraction=s.Weather[i];if(fraction<0)continue;
            string key=keys[i];
            int at=h<0?-1:lines.FindIndex(h+1,end-h-1,l=>l.Key==key);
            if(fraction==0){
                if(at>=0){lines.RemoveAt(at);end--;}
                continue;
            }
            float value=fraction*100;
            int dp=Math.Abs(value-MathF.Round(value))<.00001f?0:1;
            string text=value.ToString(dp==0?"F0":"F1",System.Globalization.CultureInfo.InvariantCulture)+"%";
            var amount=TooltipAmount.One(value,dp,"%");
            if(at>=0){lines[at]=lines[at] with {Value=text,Amount=amount};continue;}
            if(h<0){h=lines.Count;lines.Add(new(header,"",TooltipTone.Main));end=h+1;}
            lines.Insert(end++,new TooltipLine(key,text,TooltipTone.Good,TooltipTone.Good){Amount=amount});
        }
        if(h>=0&&end==h+1)lines.RemoveAt(h);
    }
    internal static void Install(Harmony h,Func<string,Special?> read,Action<string> log){
        lookup=read;
        h.Patch(AccessTools.Method(typeof(WeatherSystem),"Protection"),postfix:new HarmonyMethod(typeof(WeatherPatch),nameof(Protection)));
        log("[ESE9B] WeatherSystem.Protection installed");
        try{
            var t=typeof(UiHost).Assembly.GetType("Meitou.Game.Ui.TooltipRuntime",true)!;
            var target=AccessTools.Method(t,"AddModRows");
            recordId=target.GetParameters()[1].ParameterType.GetProperty("Record")??throw new MissingMemberException("ItemTip.Record");
            if(target.GetParameters()[0].ParameterType!=typeof(List<TooltipLine>))throw new MissingMethodException("AddModRows(List<TooltipLine>, ItemTip)");
            h.Patch(target,prefix:new HarmonyMethod(typeof(WeatherPatch),nameof(BeforeMods)),
                postfix:new HarmonyMethod(typeof(TextColors),nameof(TextColors.AfterMods)));
            Integrated=true;
            log("[ESE9B] Armour tooltip override installed");
        }catch(Exception ex){log("[ESE9B] Native tooltip rows and item colors unavailable: "+ex.Message);}
    }
}
