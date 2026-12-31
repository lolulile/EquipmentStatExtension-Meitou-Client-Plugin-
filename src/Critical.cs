using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using System.Reflection;
using System.Reflection.Emit;
namespace Lolu.ESE;

internal static class Critical
{
    internal static bool Roll(World w,CharacterId source,int victim,int seq,int blow,bool shot,float chance)
    {
        if(!(chance>0))return false;
        if(chance>=1)return true;
        ulong seed=Rng.Hash(w.Seed ^ 0x4553453948UL,Rng.Key(source),shot?RngPurpose.Ranged:RngPurpose.Combat,(ulong)w.Tick);
        ulong attack=((ulong)(uint)seq<<32)|(uint)blow;
        return Rng.Float(Rng.Hash(seed,Rng.Key(w.Characters.IdOf(victim)),RngPurpose.Combat,attack))<chance;
    }
    static Action<string>? trace;
    static int traced;
    static bool Decide(World w,CharacterId id,CharacterCold actor,int victim,int seq,int blow,bool shot,float chance)
    {
        bool pass=Roll(w,id,victim,seq,blow,shot,chance);
        if(actor.IsPlayer&&trace!=null&&traced<100&&System.Threading.Interlocked.Increment(ref traced)<=100)
            trace(FormattableString.Invariant($"[ESE9H] shot={shot} chance={Math.Min(1,chance):0.####} critical={pass}"));
        return pass;
    }
    internal static bool Shot(World w,CharacterId id,CharacterCold c,string bow,int projectile,int victim)
        =>Decide(w,id,c,victim,projectile,-1,true,WeatherPatch.For(c).Crit+Indoor.WeaponCrit(w,bow,FcsRecordType.Crossbow));

    internal static ReadOnlySpan<ArmourPiece> Melee(ReadOnlySpan<ArmourPiece> pieces, World world,
        in Meitou.Simulation.Effect hit, CharacterCold actor,ref DamagePacket packet)
    {
        if(pieces.IsEmpty||actor.Fighter is not {} fighter||
           !(packet.Cut>0||packet.Blunt>0||packet.Pierce>0||packet.Stun>0))return pieces;
        float chance=WeatherPatch.For(actor).Crit;
        if(!fighter.Unarmed&&fighter.Weapon is {} weapon)
            chance+=Indoor.WeaponCrit(world,weapon.Data.StringId,FcsRecordType.Weapon);
        if(!Decide(world,world.Characters.IdOf(hit.Source),actor,hit.Target,(int)hit.Amount,hit.Arg,false,chance))return pieces;
        // LandBlow owns this packet by value. Never alter the shared armour or weapon.
        packet=packet with {ArmourPenetration=1};
        return [];
    }
    static IEnumerable<CodeInstruction> Edit(IEnumerable<CodeInstruction> code,MethodBase original)
    {
        var args=original.GetParameters();
        int Index(string name)=>args.Single(p=>p.Name==name).Position+1;
        int hits=0;
        foreach(var ins in code){
            yield return ins;
            if(ins.operand is not MethodInfo m||m.Name!="Pieces"||m.ReturnType!=typeof(ReadOnlySpan<ArmourPiece>))continue;
            hits++;
            foreach(var n in new[]{"world","e","ac"})yield return CodeInstruction.LoadArgument(Index(n));
            yield return CodeInstruction.LoadArgument(Index("packet"),true);
            yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Critical),nameof(Melee)));
        }
        if(hits!=1)throw new InvalidOperationException($"Unexpected LandBlow layout: {hits}");
    }
    internal static void Install(Harmony h,Action<string> log)
    {
        if(Environment.GetEnvironmentVariable("LOLU_ESE_CRIT_TRACE")=="1")trace=log;
        h.Patch(AccessTools.Method(typeof(CombatSystem),"LandBlow"),transpiler:new HarmonyMethod(typeof(Critical),nameof(Edit)));
        log("[ESE9H] critical hit installed: melee, unarmed, projectile");
    }
}
