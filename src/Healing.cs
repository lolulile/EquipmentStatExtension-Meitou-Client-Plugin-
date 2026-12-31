using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace Lolu.ESE;

internal static class Healing
{
    sealed class State { public float Rate=1; }
    static readonly ConditionalWeakTable<MedicalState,State> rates=new();
    internal static void Update(CharacterCold c,float mult,Action<string> log)
    {
        if(c.Medical is not {} med)return;
        if(!float.IsFinite(mult)||mult<0)mult=1;
        if(mult==1){
            if(!rates.Remove(med))return;
        }else{
            var state=rates.GetValue(med,_=>new State());
            if(state.Rate==mult)return;
            state.Rate=mult;
        }
        if(c.IsPlayer)log(FormattableString.Invariant($"[ESE9D] heal mult={mult} blood={med.Blood:F4} bleeding={med.Bleeding:F4}"));
    }
    static float Part(float rate,MedicalState med)
    {
        if(rate<=0||!rates.TryGetValue(med,out var s))return rate;
        float adjusted=rate*s.Rate;
        return float.IsFinite(adjusted)?adjusted:rate;
    }
    // Scale only the positive gain left after the game's cap. This runs before KO checks.
    static float Blood(float cap,float candidate,MedicalState med)
    {
        float after=MathF.Min(cap,candidate),before=med.Blood;
        if(!(after>before)||!float.IsFinite(before)||!float.IsFinite(after)||!float.IsFinite(cap)||!rates.TryGetValue(med,out var s))return after;
        return (float)Math.Min(cap,before+((double)after-before)*s.Rate);
    }
    static IEnumerable<CodeInstruction> Edit(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
    {
        var code=instructions.ToList();
        int parts=0,blood=0;
        bool bloodTerm=false,rateSeen=false;
        foreach(var ins in code){
            var m=ins.operand as MethodInfo;
            if(m?.Name=="get_BloodRecoveryRate")bloodTerm=true;
            if(bloodTerm&&rateSeen&&m?.DeclaringType==typeof(MathF)&&m.Name=="Min"){
                yield return CodeInstruction.LoadArgument(0).MoveLabelsFrom(ins);
                ins.opcode=OpCodes.Call;ins.operand=AccessTools.Method(typeof(Healing),nameof(Blood));
                blood++;bloodTerm=false;rateSeen=false;
            }
            yield return ins;
            if(m?.DeclaringType==typeof(MedicalState)&&m.Name=="HealRate"){
                if(bloodTerm){rateSeen=true;continue;}
                yield return CodeInstruction.LoadArgument(0);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Healing),nameof(Part)));
                parts++;
            }
        }
        string name=__originalMethod.Name;
        if(parts!=(name=="Recover"?2:name=="PartTickRates"?1:0)||blood!=(name=="PartTickRates"?0:1))
            throw new InvalidOperationException($"Unexpected healing layout in {name}: {parts}/{blood}");
    }
    internal static void Install(Harmony h,Action<string> log)
    {
        var installed=new List<MethodInfo>();
        try{
            foreach(var n in new[]{"PartTickRates","TickBlood","TickBloodPristine","Recover"}){
                var m=AccessTools.Method(typeof(MedicalState),n);
                h.Patch(m,transpiler:new HarmonyMethod(typeof(Healing),nameof(Edit)));
                installed.Add(m);
            }
            log("[ESE9D] healing installed: parts, blood, pristine, recover");
        }catch{
            foreach(var m in installed)h.Unpatch(m,HarmonyPatchType.Transpiler,h.Id);
            throw;
        }
    }
}
