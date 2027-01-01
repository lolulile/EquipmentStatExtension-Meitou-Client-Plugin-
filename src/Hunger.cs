using HarmonyLib;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
namespace Lolu.ESE;

internal static class HungerPatch
{
    sealed class Multiplier {public float Rate=1; public double Carry;}
    static readonly ConditionalWeakTable<MedicalState,Multiplier> active=new();
    internal static void Update(CharacterCold cold,float value,Action<string> log)
    {
        if(cold.Medical is not {} med)return;
        if(!float.IsFinite(value))value=1;
        if(!active.TryGetValue(med,out var state)){
            if(value==1)return;
            state=active.GetValue(med,_=>new Multiplier());
        }
        if(state.Rate==value)return;
        state.Rate=value;state.Carry=0;
        if(cold.IsPlayer)log($"[ESE9C] hunger mult={value} hunger={med.Hunger*100:F2} fed={med.Fed:F4}");
        if(value==1)active.Remove(med);
    }
    // Runs only inside the unfed branch. Return positive drain to Meitou for its floor logic.
    static float Drain(float native,MedicalState med)
    {
        if(!(native>0)||!active.TryGetValue(med,out var state))return native;
        float scaled=native*state.Rate;
        if(!float.IsFinite(scaled))return native;
        if(scaled>=0)return scaled;
        // Retain gains smaller than one float step at high hunger levels.
        double next=(double)med.Hunger-scaled+state.Carry;
        float capped=(float)Math.Min(MedicalState.MaxHunger,next);
        state.Carry=capped>=MedicalState.MaxHunger?0:next-capped;
        if(capped!=med.Hunger)med.Hunger=capped;
        return 0;
    }
    static IEnumerable<CodeInstruction> Edit(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();int hits=0;
        for(int i=0;i<code.Count;i++){
            yield return code[i];
            if(i>0&&code[i].opcode==OpCodes.Mul&&code[i-1].operand is MethodInfo m&&m.Name=="Hunger"&&m.DeclaringType?.Name=="NeedRateFilters"){
                hits++;
                yield return CodeInstruction.LoadArgument(0);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(HungerPatch),nameof(Drain)));
            }
        }
        if(hits!=1)throw new InvalidOperationException("Unexpected TickHunger layout");
    }
    static string Format(float m)=>FormattableString.Invariant($"{m:0.00##}x");
    internal static IEnumerable<UiItemTooltipLine> Rows(float m,bool ja,string after)
    {
        if(m==1)yield break;
        yield return new UiItemTooltipLine("-"+EseText.Label(EseText.Hunger[EseText.Lang(ja)]),Format(m)){
            After=after,Style=new UiLineStyle(Value:(m<1?new Vector4(168,183,116,255):new Vector4(191,72,52,255))/255f)};
    }
    internal static void Hud(MedicalState __2,ref HudView __result)
    {
        if(!active.TryGetValue(__2,out var state)||__result.Extended is not {} ext||!(ext.HungerRate>0))return;
        float rate=ext.HungerRate*state.Rate;
        if(!float.IsFinite(rate))return;
        var tips=__result.ExtendedTips;
        bool ja=Meitou.Localisation.Loc.Language.Code.StartsWith("ja",StringComparison.OrdinalIgnoreCase);
        if(tips!=null)tips=tips with {Hunger=[..tips.Hunger,(EseText.Label(EseText.Mod[EseText.Lang(ja)]),TextColors.Ink(state.Rate<1)+Format(state.Rate))]};
        __result=__result with {Extended=ext with {HungerRate=rate},ExtendedTips=tips};
    }
    // The medical row alone uses the recovery arrow. Keep actual Fed and malnutrition checks unchanged.
    static float Arrow(HudView? hud)=>hud?.Extended is {HungerRate:<0}?1:hud?.Fed??0;
    static IEnumerable<CodeInstruction> ArrowEdit(IEnumerable<CodeInstruction> instructions){
        int n=0;
        foreach(var ins in instructions){
            if(ins.operand is MethodInfo m&&m.DeclaringType==typeof(HudView)&&m.Name=="get_Fed"){
                ins.opcode=OpCodes.Call;ins.operand=AccessTools.Method(typeof(HungerPatch),nameof(Arrow));n++;
            }
            yield return ins;
        }
        if(n!=1)throw new InvalidOperationException("Unknown Fed display");
    }
    internal static void Install(Harmony h,Action<string> log){
        h.Patch(AccessTools.Method(typeof(MedicalState),"TickHunger"),transpiler:new HarmonyMethod(typeof(HungerPatch),nameof(Edit)));
        h.Patch(AccessTools.Method(typeof(World),"MakeHud"),postfix:new HarmonyMethod(typeof(HungerPatch),nameof(Hud)));
        log("[ESE9C] TickHunger + HUD installed");
        try{
            var t=typeof(UiHost).Assembly.GetType("Meitou.Game.Ui.HudPanels",true)!;
            h.Patch(AccessTools.Method(t,"AddHungerRow"),transpiler:new HarmonyMethod(typeof(HungerPatch),nameof(ArrowEdit)));
            log("[ESE9C] Recovery arrow installed");
        }catch(Exception ex){log("[ESE9C] Arrow unchanged: "+ex.Message);}
    }
}
