using Meitou.Modding;

namespace Lolu.ESE;

public sealed class Options
{
    const string Label = "Show (ESE) labels";
    const string Colors = "Use ESE text colors";

    [Setting(Label)]
    public bool ShowEseLabel { get; set; } = true;

    [Setting(Colors)]
    public bool UseEseTextColors { get; set; } = true;

    internal static void RegisterTranslations(ModContext context)
    {
        void Add(string code, string label, string colors) =>
            context.AddTranslations(code, new Dictionary<string, string> { [Label] = label, [Colors] = colors });

        Add("ja_JP", "(ESE)を表示する", "ESE独自の文字色を使用する");
        Add("zh_CN", "显示 (ESE) 标记", "使用 ESE 专用文字颜色");
        Add("de_DE", "(ESE) anzeigen", "ESE-Textfarben verwenden");
        Add("fr_FR", "Afficher la mention (ESE)", "Utiliser les couleurs de texte d’ESE");
        Add("ru_RU", "Показывать пометку (ESE)", "Использовать цвета текста ESE");
        Add("pt_BR", "Mostrar a indicação (ESE)", "Usar as cores de texto do ESE");
        Add("es_ES", "Mostrar la etiqueta (ESE)", "Usar los colores de texto de ESE");
        Add("ko_KR", "(ESE) 표시", "ESE 전용 글자색 사용");
    }
}
