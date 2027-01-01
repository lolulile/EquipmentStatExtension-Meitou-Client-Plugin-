using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using S=Meitou.Data.Gameplay.Bodies.StatsEnumerated;
using static Lolu.ESE.EquipmentSystem;
namespace Lolu.ESE;

internal static class Order
{
    // Only bypass our own value adjustment for the native read performed at a
    // known calculation site. No world mutation and no cross-thread suppression.
    [ThreadStatic] static bool reading;
    static float Native(CharacterStats stats,S stat)
    {
        bool prev=reading;
        try { reading=true; return stats[stat]; }
        finally { reading=prev; }
    }
    static float NativeStrength(CharacterStats stats)=>Native(stats,S.Strength);
    static void Value(CharacterStats __instance,S __0,ref float __result)
    {
        if(!reading)__result=Adjust(__instance,__0,__result);
    }
    static MethodInfo M(string name)=>AccessTools.Method(typeof(Order),name);
    static Type Sim(string n)=>typeof(World).Assembly.GetType("Meitou.Simulation."+n,true)!;
    static void Get(CharacterCold __0,S __1,bool __2,ref float __result)
    {
        if(!__2 && __1!=S.Stealth)__result=Adjust(__0.Stats,__1,__result);
    }
    static void Work(CharacterCold __0,S __1,ref float __result)=>__result=Adjust(__0.Stats,__1,__result);
    static void Skill(CharacterStats __1,S __2,ref float __result)=>__result=Adjust(__1,__2,__result);
    // SkillOf already scales the base by 0.8 for self-care. Scale only the flat term here.
    static void Care(CharacterStats __0,bool __1,bool __2,ref float __result)
        =>__result=Adjust(__0,__2?S.Robotics:S.Medic,__result,__1?0.8f:1f);
    static float Stealth(float value,float min,float max,CharacterCold cold)
        =>Math.Clamp(Adjust(cold.Stats,S.Stealth,value,.01f),min,max);
    static void Lock(CharacterCold __0,ref float __result)=>__result=Adjust(__0.Stats,S.Lockpicking,__result);
    static void Theft(CharacterCold __0,ref float __result)=>__result=Adjust(__0.Stats,S.Thieving,__result);
    static void Dodge(CharacterCold __0,bool __2,ref float __result)
    { if(!__2)__result=Adjust(__0.Stats,S.Dodge,__result); }
    // RE v0.0.147 MartialArts_Hook: only change the skill contribution.
    static float Martial(CharacterStats stats,float original,float age,float enc)
    {
        if(!TryEffect(stats,S.MartialArts,out var e))return original;
        float skill=Native(stats,S.MartialArts);
        if(e.Add==0 && skill<=0)return original;
        float scale=age*(.2f+.8f*Math.Clamp(enc,0f,1f));
        float result=original+(Adjust(stats,S.MartialArts,skill)-skill)*scale;
        return scale>=0 && float.IsFinite(result)?result:original;
    }
    static float MartialHud(CharacterCold cold,MedicalState med,CharacterStats stats,bool inside)
    {
        var f=cold.Fighter;
        float enc=f?.EncumbranceFactor??1;
        int bonus=(int)(f?.UnarmedBonus??0);
        int mod=inside?(f?.FistsItem?.Stats.IndoorsMod??8):0;
        if(bonus>0 && mod<0)bonus=0;
        float age=cold.Animal==null?1:stats.Scale;
        // The native HUD row rounds to int. Use the unrounded input for the delta.
        float raw=(.2f+.8f*enc)*(bonus+mod-med.DustAttackPenalty+Native(stats,S.MartialArts))*age;
        return Martial(stats,raw,age,enc);
    }
    static void Melee(CharacterCold __2,Fighter __3,MethodBase __originalMethod,ref float __result)
    {
        if(__originalMethod.Name=="UnarmedRating")__result=Martial(__2.Stats!,__result,__2.Stats!.Scale,__3.EncumbranceFactor);
        else if(!__3.Unarmed)__result=Adjust(__2.Stats,__originalMethod.Name=="AttackRating"?S.MeleeAttack:S.MeleeDefence,__result);
    }
    static void Tough(CharacterStats __instance,ref float __result)=>__result=Adjust(__instance,S.Toughness,__result);
    static float ToughBase(CharacterStats stats)=>Native(stats,S.Toughness);
    static float Block(float value,CharacterCold c)=>Adjust(c.Stats,S.MeleeDefence,value);
    static float Carry(float value,float condition,CharacterCold c)=>Adjust(c.Stats,S.Strength,value*condition);
    static float BlockBase(CharacterStats stats,S stat)=>stat==S.MeleeDefence?Native(stats,stat):stats[stat];
    static void Preview(CharacterStats __2,S __3,ref (float Level,int Penalty) __result)
        =>__result.Level=Adjust(__2,__3,__result.Level);
    static float WithStat(float native,CharacterStats stats,S stat)=>Adjust(stats,stat,native);
    static float WithStrength(float native,CharacterStats stats)=>Adjust(stats,S.Strength,native);
    static IEnumerable<CodeInstruction> Display(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
    {
        string name=__originalMethod.Name;
        bool done=false,seenMedical=false;
        foreach(var code in instructions)
        {
            if(code.operand is MethodInfo medical && medical.Name=="StatMultiplier")seenMedical=true;
            if(code.operand is MethodInfo mi && mi.DeclaringType==typeof(CharacterStats) && mi.Name=="get_Item")
            {
                code.opcode=OpCodes.Call;code.operand=M(nameof(Native));
            }
            yield return code;
            if(name=="AddStrength" && code.operand is MethodInfo eff && eff.Name=="Eff")
            {
                yield return CodeInstruction.LoadArgument(0);
                yield return new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(eff.DeclaringType,"Stats"));
                yield return new CodeInstruction(OpCodes.Call,M(nameof(WithStrength)));
                done=true;
            }
            if(code.opcode!=OpCodes.Mul || done || name=="AddStrength")continue;
            if(!seenMedical)continue;
            done=true;
            if(name=="AttributeReadouts"){
                yield return CodeInstruction.LoadArgument(2);yield return new CodeInstruction(OpCodes.Call,M(nameof(WithStrength)));
            }else if(name=="Breakdown"){
                yield return CodeInstruction.LoadArgument(1);yield return CodeInstruction.LoadArgument(3);
                yield return new CodeInstruction(OpCodes.Call,M(nameof(WithStat)));
            }else{
                var statParam=__originalMethod.GetParameters().Single(x=>x.ParameterType==typeof(S));
                var field=__originalMethod.GetParameters()[1].ParameterType.GetElementType()!.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(x=>x.FieldType==typeof(CharacterStats));
                yield return CodeInstruction.LoadArgument(1);
                yield return new CodeInstruction(OpCodes.Ldfld,field);
                yield return CodeInstruction.LoadArgument(statParam.Position);
                yield return new CodeInstruction(OpCodes.Call,M(nameof(WithStat)));
            }
        }
        if(!done)throw new InvalidOperationException("Unexpected UI calculation "+name);
    }
    static void StartPanel(out bool __state){__state=reading;reading=true;}
    static void EndPanel(bool __state){reading=__state;}
    static void Skills(CharacterCold __0,MedicalState __1,CharacterStats __2,bool __6,float[] __result)
    {
        foreach(var d in Catalog.All)
            if(d.Stat!=S.Toughness && (int)d.Stat<__result.Length)
                __result[(int)d.Stat]=d.Stat==S.MartialArts && TryEffect(__2,d.Stat,out _)
                    ? MartialHud(__0,__1,__2,__6) : Adjust(__2,d.Stat,__result[(int)d.Stat]);
    }
    static void Lines(CharacterCold __0,MedicalState __1,CharacterStats __2,bool __6,List<HudStatLine> __result)
    {
        for(int i=0;i<__result.Count;i++)
        {
            var line=__result[i];
            if(line.Stat is not S stat || !TryEffect(__2,stat,out var effect)) continue;
            float before=stat==S.Toughness ? Native(__2,stat)*__2.Scale : line.Value;
            float after=stat==S.Toughness ? line.Value : stat==S.MartialArts ? MartialHud(__0,__1,__2,__6) : Adjust(__2,stat,before);
            bool ja=Meitou.Localisation.Loc.Language.Code.StartsWith("ja",StringComparison.OrdinalIgnoreCase);
            __result[i]=line with {Value=after,Base=stat==S.Toughness?before:line.Base,
                Tip=Detail(line,stat,effect,before,after,ja)};
        }
    }
    internal static List<(string Key,string Value)> Detail(HudStatLine line,S stat,Effect e,float before,float after,bool ja)
    {
        var rows=new List<(string Key,string Value)>(line.Tip.Count+2);
        rows.AddRange(line.Tip);
        // Native HUD creates these summaries before EquipmentSystem applies its terms.
        if(rows.Count>0 && stat is S.Dodge or S.Strength or S.Dexterity or S.Crossbows or S.FriendlyFire or S.Perception)
            rows.RemoveAt(rows.Count-1);
        if(stat==S.MeleeAttack && rows.Count>0)
            rows[^1]=(rows[^1].Key,((int)after).ToString()+"%");
        rows.Add(ModifierRow(e,ja));
        rows.Add((EseText.Total[EseText.Lang(ja)],(after==0||!Plugin.Settings.UseEseTextColors?"":Ink(after>0))+FormattableString.Invariant($"{after:0.##}")));
        return rows;
    }
    static string Ink(bool positive)=>TextColors.Ink(positive);
    static (string,string) ModifierRow(Effect e,bool ja)
    {
        string mult=e.Mult==1?"":Ink(e.Mult>1)+FormattableString.Invariant($"{e.Mult:F2}x");
        string add=e.Add==0?"":Ink(e.Add>0)+FormattableString.Invariant($"{e.Add:+0.##;-0.##;0}");
        return (EseText.Label(EseText.Mod[EseText.Lang(ja)]),mult+(mult!=""&&add!=""?" ":"")+add);
    }
    // CurrentSkillView is a struct. Give each modified snapshot its own non-interned
    // translation key (same text) to keep its tooltip terms isolated across frames.
    sealed record SneakTerms(Effect Value,bool Job=false,bool SelfCare=false);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string,SneakTerms> sneakTerms=new();
    // Published views own their data. Only the most recent view is retained per live stats object.
    readonly record struct Term(S Stat,Effect Bonus,float Base);
    sealed class SkillView : System.Collections.ObjectModel.ReadOnlyCollection<float>
    {
        readonly Term[] terms;
        internal SkillView(IReadOnlyList<float> source,ReadOnlySpan<Term> inputs):base(source.ToArray()){
            terms=inputs.ToArray();
        }
        internal bool Matches(IReadOnlyList<float> source,ReadOnlySpan<Term> inputs){
            if(Count!=source.Count||terms.Length!=inputs.Length)return false;
            for(int i=0;i<inputs.Length;i++){
                var a=terms[i];var b=inputs[i];
                if(a.Stat!=b.Stat||a.Bonus.Index!=b.Bonus.Index||Bits(a.Base)!=Bits(b.Base)||
                   Bits(a.Bonus.Add)!=Bits(b.Bonus.Add)||Bits(a.Bonus.Mult)!=Bits(b.Bonus.Mult))return false;
            }
            for(int i=0;i<Count;i++)if(Bits(this[i])!=Bits(source[i]))return false;
            return true;
        }
        static int Bits(float v)=>BitConverter.SingleToInt32Bits(v);
        internal bool Find(S stat,out Term item){
            foreach(var t in terms)if(t.Stat==stat){item=t;return true;}
            item=default;return false;
        }
    }
    sealed class Recent {internal SkillView? Last;}
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CharacterStats,Recent> views=new();
    // One last rendered fallback per catalog slot per UI thread. No snapshot references.
    struct TipSlot {
        internal int Base,Total,Lang,AddBits,MultBits;
        internal bool ShowLabel,UseColors;
        internal string? Text,NegativeSign;
    }
    [ThreadStatic] static TipSlot[]? detailSlots;
    static void MissingTooltip(CharacterSnapshot? __0,S __1,ref string? __result)
    {
        if(!string.IsNullOrEmpty(__result)||__0?.AllSkills is not SkillView list||!list.Find(__1,out var term)||
            __0.Hud?.EffectiveSkills is not {} eff||(uint)__1>=(uint)eff.Count)return;
        int i=(int)__1;
        float b=term.Base;var effect=term.Bonus;
        bool ja=Meitou.Localisation.Loc.Language.Code.StartsWith("ja",StringComparison.OrdinalIgnoreCase);
        int lang=EseText.Lang(ja), start=(int)MathF.Floor(b), total=(int)MathF.Floor(eff[i]);
        int add=BitConverter.SingleToInt32Bits(effect.Add), mult=BitConverter.SingleToInt32Bits(effect.Mult);
        string? sign=start<0||total<0?System.Globalization.NumberFormatInfo.CurrentInfo.NegativeSign:null;
        ref var slot=ref (detailSlots??=new TipSlot[Catalog.All.Length])[effect.Index];
        bool showLabel=Plugin.Settings.ShowEseLabel, useColors=Plugin.Settings.UseEseTextColors;
        if(slot.Text!=null && slot.ShowLabel==showLabel && slot.UseColors==useColors && slot.Base==start && slot.Total==total && slot.Lang==lang &&
            slot.AddBits==add && slot.MultBits==mult && slot.NegativeSign==sign){
            __result=slot.Text;
            return;
        }
        var row=ModifierRow(effect,ja);
        __result=EseText.Base[lang]+"\t"+start+"\n"+row.Item1+"\t"+row.Item2+"\n"+EseText.Total[lang]+"\t"+total;
        slot=new TipSlot{ShowLabel=showLabel,UseColors=useColors,Base=start,Total=total,Lang=lang,AddBits=add,MultBits=mult,NegativeSign=sign,Text=__result};
    }
    static void TrainedSkills(CharacterStats __1,ref IReadOnlyList<float> __result)
    {
        Span<Term> data=stackalloc Term[Catalog.All.Length];
        int count=0;
        foreach(var d in Catalog.All){
            int i=(int)d.Stat;
            if((uint)i<(uint)__result.Count&&TryEffect(__1,d.Stat,out var e))
                data[count++]=new(d.Stat,e,__1.Stored(d.Stat));
        }
        if(count==0)return;
        var recent=views.GetValue(__1,static _=>new Recent());
        var cached=System.Threading.Volatile.Read(ref recent.Last);
        if(cached==null||!cached.Matches(__result,data[..count])){
            cached=new SkillView(__result,data[..count]);
            System.Threading.Volatile.Write(ref recent.Last,cached);
        }
        __result=cached;
    }
    static void ReadTrainedDetail(CharacterSnapshot? __0,S __1,ref (float BaseVal,int BaseInt,int Delta,float XpFrac,float RaceMult) __result)
    {
        int i=(int)__1;
        if(__0?.AllSkills is not SkillView list || !list.Find(__1,out var term)
           ||(uint)i>=(uint)list.Count||term.Base==list[i]||!float.IsFinite(term.Base))return;
        float b=term.Base;
        int level=(int)MathF.Floor(b);
        var eff=__0.Hud?.EffectiveSkills;
        int delta=eff!=null&&i<eff.Count&&float.IsFinite(eff[i])?(int)MathF.Floor(eff[i])-level:0;
        __result=(b,level,delta,b-level,__result.RaceMult);
    }
    // Read the game's own skill inputs after all hooks have been installed.
    static readonly Lazy<Func<CharacterCold,S,float>> workSkill=new(()=>
        AccessTools.Method(Sim("Production.ProductionSystem"),"Effective").CreateDelegate<Func<CharacterCold,S,float>>());
    static readonly Lazy<Func<CharacterStats,bool,bool,float>> careSkill=new(()=>
        AccessTools.Method(Sim("FirstAid.FirstAidSystem"),"SkillOf").CreateDelegate<Func<CharacterStats,bool,bool,float>>());
    static float ActivityLevel(CharacterId id,CharacterCold c,CharacterStats stats,S stat,float fallback)
    {
        if(c.Operating && stat is not (S.Crossbows or S.Turrets))return workSkill.Value(c,stat);
        return stat switch{
            S.Labouring or S.Science or S.Farming or S.Cooking or S.SmithingWeapon or S.SmithingArmour or S.SmithingBow=>workSkill.Value(c,stat),
            S.Engineering=>stats[stat],
            S.Medic when c.TreatSplint=>stats[stat],
            S.Medic or S.Robotics=>careSkill.Value(stats,c.TreatTarget==id,stat==S.Robotics),
            S.Lockpicking=>Meitou.Simulation.Locks.Lockpicking.Skill(c),
            S.Turrets or S.Crossbows=>StatGetter.Get(c,stat,false),
            _=>fallback
        };
    }
    static void ActivityHud(CharacterId __0,CharacterCold __1,CharacterStats __4,ref HudView __result)
    {
        if(__result.Skill is not {} a||!TryEffect(__4,a.Stat,out var effect))return;
        float b=__4.Stored(a.Stat);
        string key=new string((a.Label??a.Stat.ToString()).AsSpan());
        if(a.Athletics is {} run)a=a with {Athletics=run with {Skill=b}};
        else if(a.Swim is {} swim)a=a with {Swim=swim with {Skill=b}};
        else if(a.Terms is {} terms){
            float total=ActivityLevel(__0,__1,__4,a.Stat,terms.Total);
            if(!float.IsFinite(total))return;
            a=a with {Value=MathF.Round(total),Terms=terms with {Base=b,Total=total}};
        }else return;
        sneakTerms.Add(key,new SneakTerms(effect,a.Label==null,!__1.Operating&&__1.TreatTarget==__0&&(a.Stat==S.Robotics||a.Stat==S.Medic&&!__1.TreatSplint)));
        __result=__result with {Skill=a with {Label=key}};
    }
    // Job names are normally resolved by EditorStatName, with a null label.
    static void JobLabel(ref CurrentSkillView __0)
    {
        if(__0.Label is {} key && sneakTerms.TryGetValue(key,out var t)&&t.Job)__0=__0 with {Label=null};
    }
    static void SneakHud(CharacterCold __1,CharacterStats __4,ref HudView __result)
    {
        int i=(int)S.Stealth;
        bool has=TryEffect(__4,S.Stealth,out var e);
        if(!has&&(__result.EffectiveSkills.Count<=i||__result.EffectiveSkills[i]<=100))return;
        float total=Meitou.Simulation.Player.Orders.Stealth(__1)*100;
        float nearest=MathF.Round(total);
        if(has&&Math.Abs(total-nearest)<.00001f)total=nearest;
        if(i<__result.EffectiveSkills.Count&&__result.EffectiveSkills[i]!=total){
            var values=__result.EffectiveSkills.ToArray();
            values[i]=total;
            __result=__result with {EffectiveSkills=Array.AsReadOnly(values)};
        }
        if(!has||__result.Skill is not {Stat:S.Stealth,Stealth:{} terms,Label:{} label} current)return;
        int trained=(int)__4.Stored(S.Stealth);
        string key=new string(label.AsSpan());
        sneakTerms.Add(key,new SneakTerms(e));
        __result=__result with {Skill=current with {Label=key,Base=trained,Value=(int)total,
            Stealth=terms with {Skill=trained,Total=(int)total}}};
    }
    static (string,string)[] SneakRows((string,string)[] rows,CurrentSkillView skill)
    {
        if(skill.Label==null||!sneakTerms.TryGetValue(skill.Label,out var terms))return rows;
        bool ja=Meitou.Localisation.Loc.Language.Code.StartsWith("ja",StringComparison.OrdinalIgnoreCase);
        var result=rows.ToList();
        if(skill.Terms!=null && result.Count>0)result[^1]=(result[^1].Item1,((int)skill.Value).ToString(System.Globalization.CultureInfo.InvariantCulture));
        result.Insert(skill.Athletics!=null||skill.Swim!=null?Math.Min(1,result.Count):Math.Max(0,result.Count-1),ModifierRow(terms.Value,ja));
        if(terms.SelfCare)result.Insert(result.Count-1,(EseText.Self[EseText.Lang(ja)],"0.80x"));
        return result.ToArray();
    }
    static IEnumerable<CodeInstruction> SneakUI(IEnumerable<CodeInstruction> code)
    {
        int hits=0;
        foreach(var ins in code){
            yield return ins;
            if(ins.operand is MethodInfo m&&m.Name is "StealthTip" or "SkillTip" or "AthleticsTip" or "SwimTip"){
                hits++;
                yield return CodeInstruction.LoadArgument(0);
                yield return new CodeInstruction(OpCodes.Call,M(nameof(SneakRows)));
            }
        }
        if(hits!=4)throw new InvalidOperationException("Unexpected activity tooltip layout");
    }
    static IEnumerable<CodeInstruction> Reads(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod,ILGenerator generator)
    {
        var method=__originalMethod;
        var name=method.Name;
        int count=0, clamps=0;
        var list=instructions.ToList();
        int arg=Array.FindIndex(method.GetParameters(),p=>p.ParameterType==typeof(CharacterCold))+(method.IsStatic?0:1);
        foreach(var code in list)
        {
            if(code.operand is MethodInfo mi)
            {
                if(mi.DeclaringType==typeof(CharacterStats) && (mi.Name=="get_Item" || mi.Name=="get_Strength" || mi.Name=="get_Toughness"))
                {
                    if(name=="InventoryViewOf" || name=="EncumbranceOf"){
                        if(mi.Name!="get_Strength"){yield return code;continue;}
                    }
                    code.opcode=OpCodes.Call;
                    code.operand=M(name=="ChooseDefence"?nameof(BlockBase):mi.Name=="get_Item"?nameof(Native):mi.Name=="get_Strength"?nameof(NativeStrength):nameof(ToughBase));
                    count++;
                }
                if(name=="Stealth" && mi.DeclaringType==typeof(Math) && mi.Name=="Clamp" && mi.ReturnType==typeof(float)){
                    yield return CodeInstruction.LoadArgument(arg).MoveLabelsFrom(code);
                    code.opcode=OpCodes.Call;code.operand=M(nameof(Stealth));clamps++;
                }
                if(mi.Name=="WeaponWeightStrengthFactor"){
                    yield return CodeInstruction.LoadArgument(arg);
                    yield return new CodeInstruction(OpCodes.Call,M(nameof(Carry)));
                    yield return new CodeInstruction(OpCodes.Ldc_R4,1f);
                }
                if(name=="ChooseDefence" && mi.Name=="Defence"){
                    yield return code;yield return CodeInstruction.LoadArgument(arg);yield return new CodeInstruction(OpCodes.Call,M(nameof(Block)));continue;
                }
                if((name=="InventoryViewOf"||name=="EncumbranceOf") && mi.DeclaringType==typeof(Encumbrance) && mi.Name is "WindowCapacity" or "Factor")
                {
                    var pars=mi.GetParameters();
                    var terms=generator.DeclareLocal(pars[^1].ParameterType);
                    var mods=generator.DeclareLocal(pars[^2].ParameterType);
                    yield return new CodeInstruction(OpCodes.Stloc,terms).MoveLabelsFrom(code);
                    yield return new CodeInstruction(OpCodes.Stloc,mods);
                    yield return CodeInstruction.LoadArgument(arg);
                    yield return new CodeInstruction(OpCodes.Call,M(nameof(Carry)));
                    yield return new CodeInstruction(OpCodes.Ldc_R4,1f);
                    yield return new CodeInstruction(OpCodes.Ldloc,mods);
                    yield return new CodeInstruction(OpCodes.Ldloc,terms);
                }
            }
            yield return code;
        }
        if(name=="Stealth" && clamps!=1)throw new InvalidOperationException("Unexpected stealth clamp");
        if(count==0)throw new InvalidOperationException("No native read in "+name);
    }
    internal static void Install(Harmony h,Action<string> log)
    {
        var patched=new List<MethodBase>();
        void Hook(MethodInfo m,string? post,bool reads=true)
        {
            h.Patch(m,postfix:post==null?null:new HarmonyMethod(M(post)),transpiler:reads?new HarmonyMethod(M(nameof(Reads))):null);
            patched.Add(m);
        }
        try {
            Hook(AccessTools.Method(typeof(CharacterStats),"Value"),nameof(Value),false);
            Hook(AccessTools.Method(typeof(StatGetter),"Get"),nameof(Get));
            Hook(AccessTools.Method(Sim("Production.ProductionSystem"),"Effective"),nameof(Work));
            Hook(AccessTools.Method(Sim("Player.Orders"),"Stealth"),null);
            Hook(AccessTools.Method(Sim("Locks.Lockpicking"),"Skill"),nameof(Lock));
            Hook(AccessTools.Method(Sim("Crime.CrimeSystem"),"Thievery"),nameof(Theft));
            Hook(AccessTools.Method(Sim("FirstAid.FirstAidSystem"),"SkillOf"),nameof(Care));
            foreach(var m in AccessTools.GetDeclaredMethods(Sim("Carrying.CarrySystem")).Where(m=>m.Name.Contains("g__Skill|")&&m.GetParameters().Length==3&&m.GetParameters()[1].ParameterType==typeof(CharacterStats)))
                Hook(m,nameof(Skill));
            foreach(var n in new[]{"UnarmedRating","AttackRating","DefenceRating"})Hook(AccessTools.Method(typeof(CombatSystem),n),nameof(Melee));
            Hook(AccessTools.Method(typeof(CombatSystem),"DodgeRating"),nameof(Dodge));
            Hook(AccessTools.Method(typeof(CombatSystem),"ChooseDefence"),null);
            Hook(AccessTools.PropertyGetter(typeof(CharacterStats),"ScaledToughness"),nameof(Tough));
            Hook(AccessTools.Method(typeof(World),"InventoryViewOf"),null);
            Hook(AccessTools.Method(typeof(BodySystem),"EncumbranceOf"),null);
            Hook(AccessTools.Method(typeof(World),"EffectiveSkill"),nameof(Preview));
            Hook(AccessTools.Method(typeof(CombatSystem),"Rate"),null);
            Hook(AccessTools.Method(typeof(CombatSystem),"StrengthFactor"),null);
            Hook(AccessTools.Method(typeof(BodySystem),"WithCombatMode"),null);
            foreach(string method in new[]{"EffectiveSkills","Lines"})
            {
                var target=AccessTools.Method(Sim("Bodies.HudTips"),method);
                h.Patch(target,prefix:new HarmonyMethod(M(nameof(StartPanel))),
                    postfix:new HarmonyMethod(M(method=="Lines"?nameof(Lines):nameof(Skills))),
                    finalizer:new HarmonyMethod(M(nameof(EndPanel))));
                patched.Add(target);
            }
            var hud=Sim("Bodies.HudTips");
            foreach(var t in new[]{AccessTools.Method(hud,"AddStrength"),AccessTools.Method(hud,"Breakdown"),AccessTools.Method(hud,"AttributeReadouts")}.Concat(
                AccessTools.GetDeclaredMethods(hud).Where(m=>m.Name.Contains("<AddSkillReadouts>g__Eff")&&m.IsStatic)))
            {
                h.Patch(t,transpiler:new HarmonyMethod(M(nameof(Display))));
                patched.Add(t);
            }
            Hook(AccessTools.Method(typeof(World),"AllSkillsOf"),nameof(TrainedSkills),false);
            var detail=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.Hud.MeitouStatsWindow",true)!,"ReadStat");
            h.Patch(detail,postfix:new HarmonyMethod(M(nameof(ReadTrainedDetail))));
            patched.Add(detail);
            var tip=AccessTools.Method(detail.DeclaringType,"HudLineTip");
            h.Patch(tip,postfix:new HarmonyMethod(M(nameof(MissingTooltip))));
            patched.Add(tip);
            log("[ESE10M2] detail tooltips installed");
            log("[ESE10M] detail display installed");
            Hook(AccessTools.Method(typeof(World),"MakeHud"),nameof(SneakHud),false);
            var ui=AccessTools.Method(typeof(Meitou.Game.Ui.UiHost).Assembly.GetType("Meitou.Game.Ui.HudPanels",true)!,"SkillLine");
            var label=AccessTools.Method(ui.DeclaringType,"SkillLabel");
            h.Patch(label,prefix:new HarmonyMethod(M(nameof(JobLabel))));
            patched.Add(label);
            Hook(AccessTools.Method(typeof(World),"MakeHud"),nameof(ActivityHud),false);
            log("[ESE10O] activity HUD installed");
            h.Patch(ui,transpiler:new HarmonyMethod(M(nameof(SneakUI))));
            patched.Add(ui);
            log("[ESE10L] stealth HUD installed");
            log("[ESE10] order hooks="+patched.Count);
        } catch {
            foreach(var m in patched)h.Unpatch(m,HarmonyPatchType.All,h.Id);
            throw;
        }
    }
}
