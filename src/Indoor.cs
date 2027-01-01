using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Data.Fcs;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
namespace Lolu.ESE;

internal static class Indoor
{
    static readonly ConditionalWeakTable<World,Dictionary<string,Special>> tables=new();
    internal static void Bind(World world,Dictionary<string,Special> table)
    {
        if(!tables.TryGetValue(world,out var old)||!ReferenceEquals(old,table))
            tables.AddOrUpdate(world,table);
    }
    internal static float WeaponCrit(World w,string id, FcsRecordType type)=>tables.TryGetValue(w,out var t)&&t.TryGetValue(id,out var s)&&s.Type==type?s.Crit:0;
    internal static float BoltPen(World world,string id)=>tables.TryGetValue(world,out var t)&&t.TryGetValue(id,out var s)&&s.Type==FcsRecordType.Crossbow?s.Pen:0;
    static float Factor(World world,int slot,CharacterCold cold)
    {
        if(!world.Sight.Inside(slot))return 1;
        float mult=WeatherPatch.For(cold).Indoor;
        // Meitou stores a carried crossbow separately from the weapon in melee use.
        if(cold.Fighter?.Weapon?.Data.StringId is string id &&
            tables.TryGetValue(world,out var table)&&table.TryGetValue(id,out var spec)&&
            spec.Type is FcsRecordType.Weapon or FcsRecordType.Crossbow)
            mult*=spec.Indoor;
        return float.IsFinite(mult)&&mult>=0?mult:1;
    }
    // MakeHud provides the real slot. HudTips' close-quarters flag is not the room test used by Rate.
    static void Hud(World __instance,CharacterId __0,CharacterCold __1,ref HudView __result)
    {
        float factor=Factor(__instance,__0.Slot,__1);
        if(factor==1f)return;
        var stats=__result.Stats;
        for(int i=0;i<stats.Count;i++){
            var row=stats[i];
            if(row.Stat!=Meitou.Data.Gameplay.Bodies.StatsEnumerated.Dexterity)continue;
            var label=EseText.Label(EseText.Indoor[EseText.Current])+":";
            var tip=row.Tip.ToList();
            var ink=TextColors.Ink(factor>1);
            tip.Insert(Math.Min(2,tip.Count),(label,ink+FormattableString.Invariant($"{factor:F2}x")));
            var copy=stats.ToArray();
            copy[i]=row with {Tip=tip};
            __result=__result with {Stats=Array.AsReadOnly(copy)};
            return;
        }
    }
    static float Scale(float speed,World world,int slot,CharacterCold cold)
    {
        float result=speed*Factor(world,slot,cold);
        return float.IsFinite(result)&&result>=0?result:speed;
    }
    static IEnumerable<CodeInstruction> Edit(IEnumerable<CodeInstruction> code)
    {
        var getter=AccessTools.PropertyGetter(typeof(Fighter),nameof(Fighter.CombatSpeed));
        int hits=0;
        foreach(var ins in code){
            yield return ins;
            if(!ins.Calls(getter))continue;
            hits++;
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Ldarg_2);
            yield return new CodeInstruction(OpCodes.Ldarg_3);
            yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Indoor),nameof(Scale)));
        }
        if(hits!=1)throw new InvalidOperationException($"Unexpected Rate layout: {hits}");
    }
    internal static void Install(Harmony h,Action<string> log)
    {
        h.Patch(AccessTools.Method(typeof(CombatSystem),"Rate"),transpiler:new HarmonyMethod(typeof(Indoor),nameof(Edit)));
        h.Patch(AccessTools.Method(typeof(World),"MakeHud"),postfix:new HarmonyMethod(typeof(Indoor),nameof(Hud)));
        log("[ESE10K] Dexterity indoor speed tooltip installed");
        log("[ESE9F] indoor combat speed installed");
    }
}
