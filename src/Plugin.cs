using HarmonyLib;
using System.Reflection.Emit;
using Meitou.Game.Ui;
using Meitou.Data.Fcs;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Bodies;
using Meitou.Data.Gameplay.Bodies;
using System.Runtime.CompilerServices;

namespace Lolu.ESE;

public sealed class Plugin : IMod
{
    public static Options Settings { get; private set; } = new();
    public void Initialize(ModContext context)
    {
        Settings = new();
        Options.RegisterTranslations(context);
        context.AddSettings(Settings);
        context.Log($"[ESE] v0.0.45 settings ShowEseLabel={Settings.ShowEseLabel} UseEseTextColors={Settings.UseEseTextColors}");
        try { TipLimit.Apply(context.Harmony); context.Log("[ESE8] Item tooltip limit 8 -> 64"); }
        catch(Exception ex) { context.Log("[ESE8] Tooltip limit unchanged: "+ex.Message); }
        Order.Install(context.Harmony,context.Log);
        HungerPatch.Install(context.Harmony,context.Log);
        Healing.Install(context.Harmony,context.Log);
        Darkness.Install(context.Harmony,context.Log);
        Indoor.Install(context.Harmony,context.Log);
        Penetration.Install(context.Harmony,context.Log);
        Critical.Install(context.Harmony,context.Log);
        var itemCache=new ItemFields();
        WeatherPatch.Install(context.Harmony,id=>context.Data.Records.TryGetValue(id,out var r)?itemCache.Get(r).Spec:null,context.Log);
        context.AddUi(new Tips(context,itemCache));
        context.AddSystem("EquipmentStats", build =>
        {
            itemCache.Reset();
            var specials=new Dictionary<string,Special>(StringComparer.Ordinal);
            var values = new Dictionary<string,Effect[]>(StringComparer.Ordinal);
            foreach (var r in build.Data.Db.Records.Values)
            {
                if (r.Type is not (FcsRecordType.Weapon or FcsRecordType.Armour or FcsRecordType.Crossbow or FcsRecordType.Item or FcsRecordType.Container or FcsRecordType.LimbReplacement)) continue;
                var spec=Special.Read(r.Type,r.Floats);
                if(spec.Any)specials[r.StringId]=spec;
                var effects=Catalog.Read(r.Floats);
                if(effects.Length>0) values[r.StringId]=effects;
            }
            context.Log($"[ESE8] READY records={values.Count} stats={Catalog.All.Length}");
            context.Log($"[ESE9B] READY special={specials.Count} weather={specials.Values.Count(x=>x.HasWeather)}");
            return new EquipmentSystem(values,context.Log,specials);
        }, SystemAnchor.End);
    }
}
internal record Definition(StatsEnumerated Stat,string Stem,string Ja,string En)
{
    public readonly ModifierTarget Target=ModifierTarget.Of(Stat);
    public readonly string Add=Stem+" bonus", Mult=Stem+" mult";
}
internal readonly record struct Effect(int Index,float Add,float Mult);
internal static class Catalog
{
    internal static readonly Definition[] All=[
        new(StatsEnumerated.Strength,"ese strength","筋力","Strength"),
        new(StatsEnumerated.Toughness,"ese toughness","打たれ強さ","Toughness"),
        new(StatsEnumerated.Dexterity,"ese dexterity","器用さ","Dexterity"),
        new(StatsEnumerated.Perception,"ese perception","知覚","Perception"),
        new(StatsEnumerated.MeleeAttack,"ese melee attack","近接攻撃","Melee attack"),
        new(StatsEnumerated.MeleeDefence,"ese melee defence","近接防御","Melee defence"),
        new(StatsEnumerated.Dodge,"ese dodge","回避","Dodge"),
        new(StatsEnumerated.MartialArts,"ese martial arts","武術","Martial arts"),
        new(StatsEnumerated.Turrets,"ese turrets","砲台","Turrets"),
        new(StatsEnumerated.Crossbows,"ese crossbows","クロスボウ","Crossbows"),
        new(StatsEnumerated.FriendlyFire,"ese friendly fire avoidance","高精度射撃","Precision shooting"),
        new(StatsEnumerated.Stealth,"ese stealth","隠密","Stealth"),
        new(StatsEnumerated.Lockpicking,"ese lockpicking","ピッキング","Lockpicking"),
        new(StatsEnumerated.Thieving,"ese thieving","窃盗","Thievery"),
        new(StatsEnumerated.Assassination,"ese assassination","暗殺","Assassination"),
        new(StatsEnumerated.Athletics,"ese athletics","運動能力","Athletics"),
        new(StatsEnumerated.Swimming,"ese swimming","水泳","Swimming"),
        new(StatsEnumerated.Medic,"ese medic","医療","Field medic"),
        new(StatsEnumerated.Engineering,"ese engineering","エンジニア","Engineer"),
        new(StatsEnumerated.Robotics,"ese robotics","ロボット工学","Robotics"),
        new(StatsEnumerated.Science,"ese science","科学","Science"),
        new(StatsEnumerated.SmithingWeapon,"ese weapon smithing","鍛冶 (武器)","Weapon smith"),
        new(StatsEnumerated.SmithingArmour,"ese armour smithing","鍛冶 (防具)","Armour smith"),
        new(StatsEnumerated.SmithingBow,"ese bow smithing","クロスボウ鍛冶","Crossbow smith"),
        new(StatsEnumerated.Labouring,"ese labouring","労働","Labouring"),
        new(StatsEnumerated.Farming,"ese farming","農作","Farming"),
        new(StatsEnumerated.Cooking,"ese cooking","料理","Cooking"),
    ];
    public static Effect[] Read(IReadOnlyDictionary<string,float> fields)
    {
        List<Effect>? rows=null;
        for(int i=0;i<All.Length;i++)
        {
            var d=All[i];
            if(!fields.TryGetValue(d.Add,out float a) && d.Stat is StatsEnumerated.Strength or StatsEnumerated.Dexterity)
                fields.TryGetValue(d.Stem+" add",out a);
            if(!float.IsFinite(a)) a=0;
            if(!fields.TryGetValue(d.Mult,out float m)||!float.IsFinite(m)||m<0) m=1;
            if(a!=0||m!=1) (rows??=[]).Add(new(i,a,m));
        }
        return rows?.ToArray()??[];
    }
}
internal sealed class EquipmentSystem(Dictionary<string,Effect[]> values,Action<string> log,Dictionary<string,Special>? specials=null):IPausedCommandHandler
{
    const string Key="Lolu_ESE_Meitou.stats";
    sealed class Entry { public readonly Effect[] Last=new Effect[Catalog.All.Length]; public uint Mask; }
    static readonly ConditionalWeakTable<CharacterStats,Entry> active=new();
    static readonly Dictionary<StatsEnumerated,int> index=Catalog.All.Select((d,i)=>(d.Stat,i)).ToDictionary(x=>x.Stat,x=>x.i);
    internal static bool TryEffect(CharacterStats stats,StatsEnumerated stat,out Effect e)
    {
        e=default;
        if(!active.TryGetValue(stats,out var st)||!index.TryGetValue(stat,out var k)||(st.Mask&(1u<<k))==0)return false;
        e=st.Last[k];
        return e.Add!=0 || e.Mult!=1;
    }
    internal static float Adjust(CharacterStats? stats,StatsEnumerated stat,float native,float unit=1)
    {
        if(stats==null || !active.TryGetValue(stats,out var st)||!index.TryGetValue(stat,out var k)||(st.Mask&(1u<<k))==0)return native;
        var e=st.Last[k];
        float result=native*e.Mult+e.Add*unit;
        if(!float.IsFinite(result))return native;
        return e.Add!=0 && result<0 ? 0 : result;
    }
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        // SystemAnchor.End: vanilla inventory commands have already been applied.
        if (world.ApplyingPausedInputs) Refresh(world);
    }

    public void Schedule(World world) => Refresh(world);

    // Reused only in the serial equipment pass. Equal records can occupy different slots.
    readonly HashSet<ItemInstance> seen=new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<string,int> worn=new(StringComparer.Ordinal);
    // Recheck the live set every pass, including after a load or external removal.
    static readonly uint[] statBits=BuildBits();
    static uint[] BuildBits(){
        var bits=new uint[1+Catalog.All.Max(d=>(int)d.Stat)];
        for(int i=0;i<Catalog.All.Length;i++)bits[(int)Catalog.All[i].Stat]=1u<<i;
        return bits;
    }
    static bool MarkersPresent(ModifierSet set,uint mask){
        var list=set.All;
        if(list.Count!=BitOperations.PopCount(mask))return false;
        for(int i=0;i<list.Count;i++){
            var m=list[i];
            uint k=(uint)m.Target.Stat;
            if(k>=statBits.Length || m.Key!=Key || m.Op!=ModifierOp.Multiply || m.Amount!=1 || m.Priority!=0)return false;
            mask &= ~statBits[k];
        }
        return mask==0;
    }
    void Refresh(World world)
    {
        if(specials!=null)Indoor.Bind(world,specials);
        Span<Effect> totals=stackalloc Effect[Catalog.All.Length];
        string? ignored=null; // Only valid during this serial pass. Includes mod slot checks.
        var table = world.Characters;
        for (int i = 0; i < table.HighWater; i++)
        {
            var cold = table.Cold(i);
            if (cold?.Stats is not {} stats) continue;
            var id = table.IdOf(i);
            if (!table.TryResolveNext(id, out _)) continue;

            bool backTaken=false, hipTaken=false;
            uint mask=0;
            var sum=new SpecialSum();
            seen.Clear(); worn.Clear();
            if(cold.Inventory is {} inv)
                foreach(var item in inv.Items)
                {
                    // Reserve the first weapon even when it has no ESE fields.
                    if(item.Type is FcsRecordType.Weapon or FcsRecordType.Crossbow)
                    {
                        if(item.Section=="back"){ if(backTaken) continue; backTaken=true; }
                        else if(item.Section=="hip"){ if(hipTaken) continue; hipTaken=true; }
                    }
                    if(item.Section==ignored)continue;
                    int slot=InventoryCommands.LimbSlotOf(item.Section);
                    if(slot<0 && !InventoryCommands.IsEquipmentSection(item.Section)){
                        ignored=item.Section;
                        continue;
                    }
                    bool basic=values.TryGetValue(item.Record,out var rows);
                    Special spec=default;
                    bool special=specials!=null&&specials.TryGetValue(item.Record,out spec);
                    if(!basic&&!special)continue;
                    // A limb section can lag a detach. Match the live body part and the exact fitted instance.
                    if(slot>=0 || item.Type==FcsRecordType.LimbReplacement)
                    {
                        if(slot<0 || item.Type!=FcsRecordType.LimbReplacement) continue;
                        var part=cold.Medical?.LimbPart(slot);
                        if(part is not { Limb:LimbState.Replaced, Replacement:{} model }
                            || model.LimbSlot!=slot || model.StringId!=item.Record
                            || !ReferenceEquals(part.ReplacementItem,item)) continue;
                    }

                    if(!seen.Add(item))continue;
                    if(special){
                        sum.Include(spec);
                        if(spec.Type==FcsRecordType.Armour&&spec.HasWeather)
                            worn[item.Record]=worn.GetValueOrDefault(item.Record)+1;
                    }
                    if(rows!=null)
                        foreach(var e in rows)
                        {
                            uint bit=1u<<e.Index;
                            var prior=totals[e.Index];
                            totals[e.Index]=(mask&bit)==0?e:new(e.Index,prior.Add+e.Add,prior.Mult*e.Mult);
                            mask|=bit;
                        }
                }
            // Only subtract native contributions counted by WeatherSystem, once per worn piece.
            if(specials!=null){
                if(worn.Count>0&&cold.Fighter is {} fighter)
                    foreach(var piece in fighter.Armour)
                        if(worn.TryGetValue(piece.Data.StringId,out int left)&&left>0){
                            var spec=specials[piece.Data.StringId];
                            worn[piece.Data.StringId]=left-1;
                            sum.RemoveNative(piece.Data,spec);
                        }
                WeatherPatch.Update(cold,sum,log);
                HungerPatch.Update(cold,sum.Hunger,log);
                Healing.Update(cold,sum.Heal,log);
                Darkness.Update(cold,sum.Dark,log);
            }
            if(!active.TryGetValue(stats,out var state))
            {
                if(mask==0) continue;
                state=active.GetValue(stats,_=>new Entry());
            }
            var set=world.Modifiers.ForCharacter(id);
            bool intact=mask==state.Mask && MarkersPresent(set,mask);
            for(uint bits=mask|state.Mask; bits!=0; bits&=bits-1)
            {
                int k=BitOperations.TrailingZeroCount(bits);
                var d=Catalog.All[k];
                uint bit=1u<<k;
                var e=(mask&bit)==0?new Effect(k,0,1):totals[k];
                float m=float.IsFinite(e.Mult)?e.Mult:1, a=float.IsFinite(e.Add)?e.Add:0;
                bool changed=(state.Mask&bit)==0 || state.Last[k]!=e || (mask&bit)==0;
                if(intact && !changed)continue;
                state.Last[k]=new(k,a,m);
                state.Mask=(state.Mask&~bit)|(mask&bit);
                // Neutral marker keeps Meitou's effective array and its cache on the Value path.
                if((mask&bit)==0)set.Remove(Key,d.Target,ModifierOp.Multiply);
                else if(!intact)set.Set(Key,d.Target,ModifierOp.Multiply,1);
                if(cold.IsPlayer && changed)
                    log($"[ESE10] tick={world.Tick} slot={i} stat={d.Stat} mult={m} bonus={a} stored={stats.Stored(d.Stat)} effective={stats[d.Stat]}");
            }
            state.Mask=mask;
            if(mask==0) active.Remove(stats);
        }
    }
}
// GameRecord is the merged read-only data published by Meitou. IDs alone
// are not unique across databases. Never retain a record in the value.
internal sealed class ItemFields
{
    internal sealed class Parsed(Meitou.Data.GameRecord record)
    {
        internal readonly Effect[] Effects=Catalog.Read(record.Floats);
        internal readonly Special Spec=Special.Read(record.Type,record.Floats);
    }
    volatile ConditionalWeakTable<Meitou.Data.GameRecord,Parsed> table=new();
    internal Parsed Get(Meitou.Data.GameRecord record)=>table.GetValue(record,static r=>new Parsed(r));
    internal void Reset()=>table=new();
}

internal sealed class Tips(ModContext context,ItemFields itemCache) : IUiExtension
{
    public string Id => "Lolu_ESE_Meitou";
    public void Register(UiRegistration ui)
    {
        ui.AddItemTooltipLines(Lines);
        context.Log($"[ESE8] UI registered language={context.Language} palette=Meitou");
    }

    IEnumerable<UiItemTooltipLine> Lines(UiItemTooltipContext tip)
    {
        if (!context.Data.Records.TryGetValue(tip.Record, out var record)) return [];
        var fields=itemCache.Get(record);
        if(tip.First && (fields.Effects.Length>0||fields.Spec.Any))
            context.Log($"[ESE8] TIP {tip.Record} stats={fields.Effects.Length}");
        return RowsFor(record.Type,fields);
    }
    internal static IEnumerable<UiItemTooltipLine> RowsFor(FcsRecordType type,ItemFields.Parsed fields)
    {
        var effects=fields.Effects;
        var special=fields.Spec;
        if(effects.Length==0&&!special.HasWeather&&special.Hunger==1&&special.Heal==1&&special.Dark==0&&special.Indoor==1&&special.Pen==0&&special.Crit==0)return [];
        string after = type switch {
            FcsRecordType.Armour => "[Skills]",
            FcsRecordType.Weapon => "Blood loss",
            FcsRecordType.Crossbow => "Damage:",
            FcsRecordType.Container => "Dodge skill effect",
            _ => "Weight" };
        bool ja=EseText.Current==1;
        var rows=ItemRows(effects,special,ja,after);
        return Plugin.Settings.UseEseTextColors || !WeatherPatch.Integrated ? rows : TextColors.Native(rows,type);
    }
    internal static IEnumerable<UiItemTooltipLine> ItemRows(Effect[] effects,Special special,bool ja,string after)
    {
        var lines=Describe(effects,ja,after).Concat(HungerPatch.Rows(special.Hunger,ja,after));
        if(special.Heal!=1)lines=lines.Concat(Format("-"+EseText.Label(EseText.Heal[EseText.Lang(ja)]),after,special.Heal,0));
        if(special.Dark>0)lines=lines.Append(new UiItemTooltipLine("-"+EseText.Label(EseText.Dark[EseText.Lang(ja)]),FormattableString.Invariant($"{special.Dark*100:0.##}%")){After=after,Style=new UiLineStyle(Value:new Vector4(168,183,116,255)/255f)});
        if(special.Indoor!=1)lines=lines.Concat(Format("-"+EseText.Label(EseText.Indoor[EseText.Lang(ja)]),after,special.Indoor,0));
        if(special.Pen!=0)lines=lines.Append(new UiItemTooltipLine("-"+EseText.Label(EseText.Pen[EseText.Lang(ja)]),FormattableString.Invariant($"{special.Pen*100d:0.##}%")){After=after,Style=new UiLineStyle(Value:(special.Pen>0?new Vector4(168,183,116,255):new Vector4(191,72,52,255))/255f)});
        if(special.Crit>0)lines=lines.Append(new UiItemTooltipLine("-"+EseText.Label(EseText.Crit[EseText.Lang(ja)]),FormattableString.Invariant($"{special.Crit*100:0.##}%")){After=after,Style=new UiLineStyle(Value:new Vector4(168,183,116,255)/255f)});
        if(WeatherPatch.Integrated)return lines;
        return lines.Concat(special.Describe(ja,after));
    }
    internal static IEnumerable<UiItemTooltipLine> Describe(Effect[] effects,bool ja,string after)
    {
        foreach(var e in effects)
        {
            var d=Catalog.All[e.Index];
            string name=EseText.Stat(e.Index,EseText.Lang(ja));
            foreach(var row in Format("-"+name+EseText.Suffix,after,e.Mult,e.Add))yield return row;
        }
    }
    internal static UiItemTooltipLine[] Format(string label,string after,float mult,float add)
    {
        UiItemTooltipLine Row(string text,bool good)
        {
            int rgb=good ? 0xa8b774 : 0xbf4834;
            var ink=new Vector4(rgb>>16,(rgb>>8)&255,rgb&255,255)/255f;
            return new(label,text){ After=after, Style=new UiLineStyle(Value:ink) };
        }
        var m=FormattableString.Invariant($"{mult:F2}x");
        var a=FormattableString.Invariant($"{add:+0.00;-0.00;+0.00}");
        if (add==0) return [Row(m,mult>1)];
        if (mult==1) return [Row(a,add>0)];
        if ((mult>1)==(add>0)) return [Row(m+" "+a,add>0)];
        return [Row(m,mult>1),Row(a,add>0)];
    }
}

internal static class TipLimit
{
    internal static Type TypeOfLines => typeof(UiHost).Assembly.GetType("Meitou.Game.Ui.ItemTooltipLines",true)!;
    internal static void Apply(Harmony harmony)
    {
        var t=TypeOfLines;
        if(t.GetField("MaxLines")?.GetRawConstantValue() is not 8)
            throw new InvalidOperationException("Unexpected tooltip API");
        harmony.Patch(AccessTools.Method(t,"For"),transpiler:new HarmonyMethod(typeof(TipLimit),nameof(Expand)));
    }

    static IEnumerable<CodeInstruction> Expand(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToArray();
        var limit=code.Single(c=>c.opcode==OpCodes.Ldc_I4_8);
        if(!code.Any(c=>c.operand is System.Reflection.MethodInfo m && m.Name=="Collect"))
            throw new InvalidOperationException("Unknown tooltip collector");
        limit.opcode=OpCodes.Ldc_I4_S;
        limit.operand=(sbyte)64;
        return code;
    }
}


// Rows follow Catalog.All. Locale columns follow RE_Kenshi ESE 0.0.147.
internal static class EseText
{
    // Only ESE's own resource strings carry our marker. Keep punctuation and native names intact.
    internal static string Suffix => Plugin.Settings.ShowEseLabel ? " (ESE)" : "";
    internal static string Label(string marked) => Plugin.Settings.ShowEseLabel
        ? marked : marked.Replace(" (ESE)", "", StringComparison.Ordinal);

    internal static int Code(string? code) => code switch { "en_GB"=>0,"ja_JP"=>1,"zh_CN"=>2,"de_DE"=>3,"fr_FR"=>4,"ru_RU"=>5,"pt_BR"=>6,"es_ES"=>7,"ko_KR"=>8,_=>Short(code)};
    static int Short(string? code)=>code?.Split('_','-')[0].ToLowerInvariant() switch {
        "ja"=>1,"zh"=>2,"de"=>3,"fr"=>4,"ru"=>5,"pt"=>6,"es"=>7,"ko"=>8,_=>0};
    internal static int Current=>Code(Meitou.Localisation.Loc.Language.Code);
    internal static int Lang(bool ja)=>ja?1:Current==1?0:Current;
    internal static readonly string[] Indoor=["Indoor combat speed (ESE)", "屋内戦闘速度 (ESE)", "室内战斗速度 (ESE)", "Kampfgeschwindigkeit in Innenräumen (ESE)", "Vitesse de combat en intérieur (ESE)", "Скорость боя в помещении (ESE)", "Velocidade de combate em interiores (ESE)", "Velocidad de combate en interiores (ESE)", "실내 전투 속도 (ESE)"];
    internal static readonly string[] Hunger=["Hunger rate (ESE)", "空腹速度 (ESE)", "饥饿速度 (ESE)", "Hungerrate (ESE)", "Taux de faim (ESE)", "Скорость роста голода (ESE)", "Taxa de fome (ESE)", "Tasa de hambre (ESE)", "허기 증가율 (ESE)"];
    internal static readonly string[] Heal=["Heal rate (ESE)", "回復速度 (ESE)", "恢复速度 (ESE)", "Heilungsrate (ESE)", "Vitesse de guérison (ESE)", "Скорость восстановления (ESE)", "Taxa de recuperação (ESE)", "Tasa de curación (ESE)", "회복 속도 (ESE)"];
    internal static readonly string[] Crit=["Critical Hit Chance (ESE)", "クリティカル率 (ESE)", "暴击率 (ESE)", "Kritische Trefferchance (ESE)", "Chance de coup critique (ESE)", "Шанс критического удара (ESE)", "Chance de acerto crítico (ESE)", "Probabilidad de golpe crítico (ESE)", "치명타 확률 (ESE)"];
    internal static readonly string[] Dark=["Darkness Penalty Reduction (ESE)", "暗闇ペナルティ軽減 (ESE)", "黑暗惩罚减免 (ESE)", "Verringerung des Dunkelheitsmalus (ESE)", "Réduction du malus d’obscurité (ESE)", "Снижение штрафа за темноту (ESE)", "Redução da penalidade por escuridão (ESE)", "Reducción de penalización por oscuridad (ESE)", "어둠 페널티 감소 (ESE)"];
    internal static readonly string[] Pen=["Armour penetration (ESE)", "装甲貫通率 (ESE)", "护甲穿透 (ESE)", "Rüstungsdurchdringung (ESE)", "Pénétration d’armure (ESE)", "Пробивание брони (ESE)", "Penetração de armadura (ESE)", "Penetración de armadura (ESE)", "방어구 관통 (ESE)"];
    internal static readonly string[] Mod=["Equipment Modifier (ESE):", "装備補正 (ESE):", "装备修正 (ESE)：", "Ausrüstungsmodifikator (ESE):", "Modificateur d’équipement (ESE) :", "Модификатор экипировки (ESE):", "Modificador de equipamento (ESE):", "Modificador de equipo (ESE):", "장비 보정 (ESE):"];
    internal static readonly string[] Acid=["Acid", "酸", "酸", "Säure", "Acide", "Кислота", "Ácido", "Ácido", "산성"];
    internal static readonly string[] Burn=["Burning", "火傷", "烧伤", "Verbrennungen", "Brûlures", "Ожоги", "Queimaduras", "Quemaduras", "화상"];
    internal static readonly string[] Dust=["Duststorms", "砂嵐", "沙尘暴", "Sandstürme", "Tempêtes de sable", "Пыльные бури", "Tempestades de areia", "Tormentas de arena", "모래폭풍"];
    internal static readonly string[] Gas=["Gas", "ガス", "毒气", "Gas", "Gaz", "Газ", "Gás", "Gas", "가스"];
    internal static readonly string[] Base=["Base level:", "基礎値:", "基础值:", "Grundwert:", "Niveau de base :", "Базовое значение:", "Nível base:", "Nivel base:", "기본 수치:"];
    internal static readonly string[] Total=["-End total:", "-最終合計:", "-最终合计:", "-Gesamtwert:", "-Total final :", "-Итого:", "-Total final:", "-Total final:", "-최종 합계:"];
    internal static readonly string[] Self=["Self-treatment/repair:", "自己治療・修理:", "自我治疗与修理:", "Selbstbehandlung/-reparatur:", "Soins et réparations sur soi :", "Самолечение и саморемонт:", "Autotratamento e autorreparo:", "Autocuración y autorreparación:", "자가 치료 및 수리:"];
    internal static readonly string[] Native=["Strength", "Toughness", "Dexterity", "Perception", "Attack", "Defence", "Dodging", "Martial arts", "Turrets", "Crossbows", "Precision Shooting", "Stealth", "Lockpicking", "Thievery", "Assassination", "Athletics", "Swimming", "First Aid", "Engineering", "Robotics", "Science", "Weapon Smithing", "Armour Smithing", "Crossbow Smithing", "Labouring", "Farming", "Cooking"];
    static readonly string[][] Names=[
        ["Strength", "Toughness", "Dexterity", "Perception", "Melee attack", "Melee defence", "Dodge", "Martial arts", "Turrets", "Crossbows", "Precision shooting", "Stealth", "Lockpicking", "Thievery", "Assassination", "Athletics", "Swimming", "Field medic", "Engineer", "Robotics", "Science", "Weapon smith", "Armour smith", "Crossbow smith", "Labouring", "Farming", "Cooking"],
        ["筋力", "打たれ強さ", "器用さ", "知覚", "近接攻撃", "近接防御", "回避", "武術", "砲台", "クロスボウ", "高精度射撃", "隠密", "ピッキング", "窃盗", "暗殺", "運動能力", "水泳", "医療", "エンジニア", "ロボット工学", "科学", "鍛冶 (武器)", "鍛冶 (防具)", "クロスボウ鍛冶", "労働", "農作", "料理"],
        ["力量", "韧性", "灵巧性", "知觉", "近战攻击", "近战防御", "躲闪", "武术", "炮塔", "十字弩", "精准射击", "潜行", "撬锁", "偷窃", "暗杀", "奔跑", "游泳", "战地医生", "工程师", "机器人学", "科学", "武器工匠", "盔甲工匠", "十字弩工匠", "劳动", "耕作", "烹饪"],
        ["Stärke", "Zähigkeit", "Geschicklichkeit", "Wahrnehmung", "Nahkampfangriff", "Nahkampfverteidigung", "Ausweichen", "Kampfkünste", "Geschütze", "Armbrüste", "Präzisionsschießen", "Schleichen", "Schlösserknacken", "Diebstahl", "Meucheln", "Athletik", "Schwimmen", "Erste Hilfe", "Ingenieurskunst", "Robotik", "Wissenschaft", "Waffenschmieden", "Rüstungsschmieden", "Armbrustbau", "Arbeit", "Landwirtschaft", "Kochen"],
        ["Force", "Robustesse", "Dextérité", "Perception", "Attaque en mêlée", "Défense en mêlée", "Esquive", "Arts martiaux", "Tourelles", "Arbalètes", "Tir de précision", "Furtivité", "Crochetage", "Vol", "Assassinat", "Athlétisme", "Natation", "Premiers soins", "Ingénierie", "Robotique", "Science", "Forge d’armes", "Forge d’armures", "Fabrication d’arbalètes", "Travail", "Agriculture", "Cuisine"],
        ["Сила", "Стойкость", "Ловкость", "Восприятие", "Атака в ближнем бою", "Защита в ближнем бою", "Уклонение", "Боевые искусства", "Турели", "Арбалеты", "Точная стрельба", "Скрытность", "Взлом замков", "Воровство", "Убийство", "Атлетика", "Плавание", "Первая помощь", "Инженерия", "Робототехника", "Наука", "Ковка оружия", "Ковка брони", "Изготовление арбалетов", "Труд", "Земледелие", "Кулинария"],
        ["Força", "Resistência", "Destreza", "Percepção", "Ataque corpo a corpo", "Defesa corpo a corpo", "Esquiva", "Artes marciais", "Torretas", "Bestas", "Tiro de precisão", "Furtividade", "Arrombamento", "Furto", "Assassinato", "Atletismo", "Natação", "Primeiros socorros", "Engenharia", "Robótica", "Ciência", "Forja de armas", "Forja de armaduras", "Fabricação de bestas", "Trabalho", "Agricultura", "Culinária"],
        ["Fuerza", "Dureza", "Destreza", "Percepción", "Ataque cuerpo a cuerpo", "Defensa cuerpo a cuerpo", "Esquiva", "Artes marciales", "Torretas", "Ballestas", "Tiro de precisión", "Sigilo", "Ganzúas", "Robo", "Asesinato", "Atletismo", "Natación", "Primeros auxilios", "Ingeniería", "Robótica", "Ciencia", "Forja de armas", "Forja de armaduras", "Fabricación de ballestas", "Trabajo", "Agricultura", "Cocina"],
        ["근력", "강인함", "민첩성", "인지력", "근접 공격", "근접 방어", "회피", "무술", "포탑", "석궁", "정밀 사격", "은신", "자물쇠 따기", "도둑질", "암살", "운동 능력", "수영", "응급 처치", "공학", "로봇 공학", "과학", "무기 제작", "방어구 제작", "석궁 제작", "노동", "농사", "요리"]
    ];
    internal static string Stat(int index,int lang){
        if(lang>=2 && lang==Current){
            string key=Native[index],tr=Meitou.Localisation.Loc.Tr(key);
            if(!string.IsNullOrWhiteSpace(tr)&&tr!=key)return tr;
        }
        return Names[lang][index];
    }
}
