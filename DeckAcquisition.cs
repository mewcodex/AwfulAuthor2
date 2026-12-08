using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace AwfulAuthor2;

[HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.Add),
    [typeof(IEnumerable<CardModel>), typeof(CardPile), typeof(CardPilePosition), typeof(AbstractModel), typeof(bool), typeof(bool)])]
internal static class DeckAcquisition
{
    private static void Postfix(CardPile newPile, ref Task<IReadOnlyList<CardPileAddResult>> __result)
    {
        // 等整批牌入组后再结算。固有抽取和伤害翻倍都读取此时的完整牌组。
        if (newPile.Type == PileType.Deck)
            __result = ApplyAcquisitionEffects(__result);
    }

    // 「并非初始」「升级盲盒」「启动难题」的入牌组结算。
    private static async Task<IReadOnlyList<CardPileAddResult>> ApplyAcquisitionEffects(Task<IReadOnlyList<CardPileAddResult>> pending)
    {
        var additions = await pending;
        foreach (var addition in additions)
        {
            if (!addition.success || addition.oldPile?.Type == PileType.Deck || addition.cardAdded.Pile?.Type != PileType.Deck)
                continue;
            switch (addition.cardAdded)
            {
                case Strika or AuthorDefend or AmIBasic or PathDependence or NoCostDrawTwo or Nameless:
                    DoubleBasicDamage(addition.cardAdded);
                    break;
                case BlindBox box:
                    UpgradeBlindBox(box);
                    break;
                case BootProblem boot:
                    AddStartingInnate(boot.Owner);
                    break;
            }
        }
        return additions;
    }

    // 「并非初始」为牌组里的其他副本翻倍。
    private static void DoubleBasicDamage(CardModel gained)
    {
        foreach (var basic in gained.Owner.Deck.Cards.OfType<AmIBasic>())
            if (basic != gained)
                basic.DoubleDamage();
    }

    // 「升级盲盒」每次升级后按新的升级等级重新掷骰。
    private static void UpgradeBlindBox(BlindBox box)
    {
        var rng = box.Owner.RunState.Rng.Niche;
        while (box.IsUpgradable && rng.NextInt(100) >= 8 * box.CurrentUpgradeLevel)
            CardCmd.Upgrade(box, CardPreviewStyle.None);
    }

    // 「启动难题」在现有牌组中抽取至多两张不同的非固有牌。
    private static void AddStartingInnate(Player player)
    {
        var eligible = player.Deck.Cards.Where(card => !card.Keywords.Contains(CardKeyword.Innate)).ToList();
        var rng = player.RunState.Rng.Niche;
        for (int pick = 0; pick < 2 && eligible.Count > 0; pick++)
        {
            int index = rng.NextInt(eligible.Count);
            PermanentCardEdits.AddInnate(eligible[index]);
            eligible.RemoveAt(index);
        }
    }
}

[HarmonyPatch(typeof(CardFactory), nameof(CardFactory.CreateForReward),
    [typeof(Player), typeof(int), typeof(CardCreationOptions)])]
internal static class AuthorRewardRolls
{
    private static readonly CardRarity[] Rarities = [CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare];

    // 「原版套皮」「乱填稀有度」「模型崩坏」的奖励生成处理。
    private static void Postfix(Player player, CardCreationOptions options, IEnumerable<CardCreationResult> __result)
    {
        // 禁止修改的奖励生成也跳过本模组的随机变换。
        if (options.Flags.HasFlag(CardCreationFlags.NoModifyHooks))
            return;
        var rng = options.RngOverride ?? player.PlayerRng.Rewards;
        var results = __result as IReadOnlyList<CardCreationResult> ?? __result.ToArray();
        foreach (var result in results)
            if (result.Card is Original original)
                result.ModifyCard(original.CreateReplacement(player.RunState.CreateCard, rng));

        // 先替换牌实例，再掷稀有度，最后用最终候选计算首尾数值。
        bool hasBrokenModule = false;
        foreach (var result in results)
        {
            if (result.Card is RandomRarity rolled)
                rolled.RolledRarity = (int)Rarities[rng.NextInt(Rarities.Length)];
            hasBrokenModule |= result.Card is BrokenModule;
        }
        if (results.Count >= 2 && hasBrokenModule)
            PermanentCardEdits.EqualizeRewardEdges(results[0].Card, results[^1].Card);
    }
}
