using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils;

namespace AwfulAuthor2;

internal static class PermanentCardEdits
{
    // 旧存档数组顺序是固有标记、伤害增量、格挡增量、主效果增量。
    private static readonly SavedAttachedState<CardModel, int[]?> Edits = new("AwfulAuthor2_PermanentEdits");
    private const int StoredFieldCount = 4;
    private const int InnateIndex = 0;
    private const int FirstStatIndex = 1;

    // 先注册附加字段，旧卡首次反序列化时就能读到。
    internal static void Register() => _ = Edits;

    // 「启动难题」将固有写入卡牌的存档数据。
    internal static void AddInnate(CardModel card)
    {
        int[] data = Edits[card]?.ToArray() ?? new int[StoredFieldCount];
        data[InnateIndex] = 1;
        Edits.Set(card, data);
        card.AddKeyword(CardKeyword.Innate);
    }

    // 「模型崩坏」取奖励首尾两张牌的较高伤害、格挡和主要效果数值。
    internal static void EqualizeRewardEdges(CardModel first, CardModel last)
    {
        var left = FindStats(first);
        var right = FindStats(last);
        int[] gainLeft = new int[StoredFieldCount];
        int[] gainRight = new int[StoredFieldCount];
        for (int stat = 0; stat < left.Length; stat++)
        {
            int leftValue = left[stat]?.IntValue ?? 0;
            int rightValue = right[stat]?.IntValue ?? 0;
            if (rightValue > leftValue && left[stat] != null)
                gainLeft[FirstStatIndex + stat] = rightValue - leftValue;
            if (leftValue > rightValue && right[stat] != null)
                gainRight[FirstStatIndex + stat] = leftValue - rightValue;
        }
        AddBonuses(first, left, gainLeft);
        AddBonuses(last, right, gainRight);
    }

    internal static DynamicVar? GetPrimaryEffect(CardModel card) =>
        card.DynamicVars.Values.FirstOrDefault(value => value is CardsVar ||
            (value.GetType().IsGenericType && value.GetType().GetGenericTypeDefinition() == typeof(PowerVar<>)) ||
            (value.GetType() == typeof(DynamicVar) && value.Name is not ("CalculationBase" or "CalculationExtra")));

    private static DynamicVar?[] FindStats(CardModel card)
    {
        var vars = card.DynamicVars;
        vars.TryGetValue("Damage", out var damage);
        vars.TryGetValue("Block", out var block);
        return [damage, block, GetPrimaryEffect(card)];
    }

    private static void AddBonuses(CardModel card, DynamicVar?[] stats, int[] bonuses)
    {
        if (!HasStatBonus(bonuses))
            return;
        int[] data = Edits[card]?.ToArray() ?? new int[StoredFieldCount];
        for (int stat = FirstStatIndex; stat < data.Length; stat++)
            data[stat] += bonuses[stat];
        Edits.Set(card, data);
        ApplyBonuses(card, stats, bonuses);
    }

    private static void ApplyBonuses(CardModel card, DynamicVar?[] stats, int[] data)
    {
        for (int stat = 0; stat < stats.Length; stat++)
        {
            int bonus = data[FirstStatIndex + stat];
            if (bonus != 0 && stats[stat] is { } value)
                value.BaseValue += bonus;
        }
        card.DynamicVars.RecalculateForUpgradeOrEnchant();
    }

    private static void Restore(CardModel card)
    {
        if (Edits[card] is not { Length: StoredFieldCount } data)
            return;
        if (data[InnateIndex] == 1)
            card.AddKeyword(CardKeyword.Innate);
        if (HasStatBonus(data))
            ApplyBonuses(card, FindStats(card), data);
    }

    private static bool HasStatBonus(int[] data) => data.AsSpan(FirstStatIndex).ContainsAnyExcept(0);

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.FromSerializable))]
    private static class RestoreAfterLoad
    {
        private static void Postfix(CardModel __result) => Restore(__result);
    }

    // 降级会重建原版数值和关键词，永久增量需要在重建后补回。
    [HarmonyPatch(typeof(CardModel), nameof(CardModel.DowngradeInternal))]
    private static class RestoreAfterDowngrade
    {
        private static void Postfix(CardModel __instance) => Restore(__instance);
    }

    [HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
    private static class CloneSavedEdits
    {
        private static void Postfix(AbstractModel __instance, AbstractModel __result)
        {
            // 克隆已有当前数值，只传存档记录。后续编辑会先复制数组。
            if (__instance is CardModel original && __result is CardModel clone && Edits[original] is { } data)
                Edits.Set(clone, data);
        }
    }
}
