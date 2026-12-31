using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Data.Gameplay.Bodies;
using System.Runtime.CompilerServices;
namespace Lolu.ESE;

internal static class Darkness
{
    sealed class State { public float Reduction; }
    static readonly ConditionalWeakTable<MedicalState,State> reductions=new();
    internal static void Update(CharacterCold c,float reduction,Action<string> log)
    {
        if(c.Medical is not {} med)return;
        if(reduction<=0){
            if(!reductions.Remove(med))return;
        }else{
            var state=reductions.GetValue(med,_=>new State());
            if(state.Reduction==reduction)return;
            state.Reduction=reduction;
        }
        if(c.IsPlayer)log(FormattableString.Invariant($"[ESE9E] reduction={reduction:P0} light={med.Light:F3}"));
    }
    static void After(MedicalState medical,StatsEnumerated stat,StatUse use,in StatFactors factors,in BodyAggregates agg,float light,ref float __result)
    {
        if((use&StatUse.Light)==0||light>=.4f||stat==StatsEnumerated.Stealth||
            !reductions.TryGetValue(medical,out var state))return;
        // Removing only Light also terminates the nested call here.
        float lit=StatMultiplier.Compute(medical,stat,use & ~StatUse.Light,factors,agg,light);
        if(lit>__result)__result+=(lit-__result)*state.Reduction;
    }
    internal static void Install(Harmony h,Action<string> log){
        h.Patch(AccessTools.Method(typeof(StatMultiplier),nameof(StatMultiplier.Compute)),
            postfix:new HarmonyMethod(typeof(Darkness),nameof(After)));
        log("[ESE9E] darkness installed");
    }
}
