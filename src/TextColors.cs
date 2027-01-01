using System.Runtime.CompilerServices;
using Meitou.Data.Fcs;
using Meitou.Game.Ui;

namespace Lolu.ESE;

internal static class TextColors
{
    // The HUD consumes the same leading tags as HudTips.Signed and HudTips.Penalty.
    internal static string Ink(bool positive) =>
        positive ? "#a8b774" : Plugin.Settings.UseEseTextColors ? "#bf4834" : "#59231a";

    // UiItemTooltipLine supports fixed colours only. TooltipRuntime.AddModRows retains
    // the value string of a short single-line number, but drops extension metadata.
    // A separate reference per value prevents matching identical native or third-party rows.
    sealed record Tones(TooltipTone Key, TooltipTone Value);
    static readonly ConditionalWeakTable<string,Tones> owners = new();

    internal static IEnumerable<UiItemTooltipLine> Native(IEnumerable<UiItemTooltipLine> rows,FcsRecordType type)
    {
        foreach(var row in rows)
        {
            if(row.Value is not {Length:>0} number || row.Style?.Value is not {} color){
                yield return row;
                continue;
            }
            var key=type switch {
                FcsRecordType.Armour or FcsRecordType.LimbReplacement => TooltipTone.Title,
                FcsRecordType.Container when number.Contains('x') => TooltipTone.Main,
                _ => TooltipTone.Ink
            };
            var value=new string(number.AsSpan());
            var tone=color==Good ? TooltipTone.Good : TooltipTone.Bad;
            owners.Add(value,new Tones(key,tone));
            yield return row with {Value=value,Style=null};
        }
    }
    static readonly System.Numerics.Vector4 Good=new System.Numerics.Vector4(168,183,116,255)/255f;

    // Leave palette and actual plate/parchment selection to the client at draw time.
    internal static void AfterMods(List<TooltipLine> __0)
    {
        if(Plugin.Settings.UseEseTextColors)return;
        for(int i=0;i<__0.Count;i++){
            var row=__0[i];
            if(row.Value is {Length:>0} && owners.TryGetValue(row.Value,out var tones))
                __0[i]=row with {KeyTone=tones.Key,ValueTone=tones.Value};
        }
    }
}
