using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using System.Reflection;
using System.Reflection.Emit;
namespace Lolu.ESE;

internal static class Penetration
{
    internal static ReadOnlySpan<ArmourPiece> Adjust(ReadOnlySpan<ArmourPiece> pieces,World world,
        int slot,int generation,bool turret,in DamagePacket packet,int projectile=0,int victim=-1)
    {
        if(pieces.IsEmpty||!(packet.Pierce>0))return pieces;
        var table=world.Characters;
        var id=new CharacterId(slot,generation);
        if(!table.IsAlive(id)||!table.TryResolveNext(id,out _))return pieces;
        var c=table.Cold(slot);
        if(c?.Fighter?.Crossbow?.Data.StringId is not string bow)return pieces;
        if(victim>=0&&Critical.Shot(world,id,c,bow,projectile,victim))return [];
        if(turret||c.Gunning!=null)return pieces;
        float pen=Indoor.BoltPen(world,bow);
        if(pen==0)return pieces;
        float total=0;
        foreach(var piece in pieces)total+=piece.PierceDefence;
        if(!float.IsFinite(total*(1-pen)))return pieces;
        var copy=pieces.ToArray();
        for(int i=0;i<copy.Length;i++)
            copy[i]=copy[i] with {PierceDefence=copy[i].PierceDefence*(1-pen)};
        return copy;
    }
    static IEnumerable<CodeInstruction> Edit(IEnumerable<CodeInstruction> code,MethodBase original)
    {
        var shot=original.GetParameters()[1].ParameterType.GetElementType()!;
        int packet=original.GetMethodBody()!.LocalVariables.Single(v=>v.LocalType==typeof(DamagePacket)).LocalIndex;
        int hits=0;
        foreach(var ins in code){
            yield return ins;
            if(ins.operand is not MethodInfo m||m.Name!="Pieces"||m.ReturnType!=typeof(ReadOnlySpan<ArmourPiece>))continue;
            hits++;
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            foreach(string name in new[]{"Shooter","ShooterGeneration","Turret"}){
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(shot,name));
            }
            yield return new CodeInstruction(OpCodes.Ldloca,(short)packet);
            yield return new CodeInstruction(OpCodes.Ldarg_2);
            yield return new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(shot,"Id"));
            yield return new CodeInstruction(OpCodes.Ldarg_3);
            yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Penetration),nameof(Adjust)));
        }
        if(hits!=1)throw new InvalidOperationException($"Unexpected BoltHit layout: {hits}");
    }
    internal static void Install(Harmony h,Action<string> log){
        h.Patch(AccessTools.Method(typeof(CombatSystem),"BoltHit"),transpiler:new HarmonyMethod(typeof(Penetration),nameof(Edit)));
        log("[ESE9G] crossbow armour penetration installed");
    }
}
