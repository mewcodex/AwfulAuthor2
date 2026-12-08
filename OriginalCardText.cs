using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace AwfulAuthor2;

[HarmonyPatch]
internal static class OriginalCardText
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForPile), [typeof(PileType), typeof(Creature)]),
        AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview))
    ];

    // 「文本错误」和「原版套皮」刻意隐藏部分关键词。其他牌由原版排关键词行。
    private static void Postfix(CardModel __instance, ref string __result)
    {
        var originalKeywords = GetKeywordsToSuppress(__instance);
        if (originalKeywords.IsEmpty)
            return;

        List<string>? lines = null;
        foreach (var keyword in originalKeywords)
        {
            if (!__instance.Keywords.Contains(keyword))
                continue;

            lines ??= __result.Split('\n').ToList();
            var title = new LocString("card_keywords", keyword.ToString().ToUpperInvariant() + ".title").GetFormattedText();
            var period = new LocString("card_keywords", "PERIOD").GetRawText();
            string nativeLine = $"[gold]{title}[/gold]{period}";
            // 原生消耗排在效果后面，虚无和不能被打出排在效果前面。
            int index = keyword == CardKeyword.Exhaust ? lines.LastIndexOf(nativeLine) : lines.IndexOf(nativeLine);
            if (index >= 0)
                lines.RemoveAt(index);
        }

        if (lines != null)
            __result = string.Join('\n', lines);
    }

    private static ReadOnlySpan<CardKeyword> GetKeywordsToSuppress(CardModel card) => card switch
    {
        Original => [CardKeyword.Unplayable],
        WrongDescription when !AuthorSettings.Enabled(nameof(WrongDescription)) => [CardKeyword.Ethereal, CardKeyword.Exhaust],
        _ => []
    };
}
