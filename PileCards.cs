using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 卡牌「照搬原作」
public sealed class CopyCat() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Malice)
{
    public override bool GainsBlock => IsUpgraded;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int count = DynamicVars.Cards.IntValue;
        await Draw(context, count);
        var chosen = await CardSelectCmd.FromHandForDiscard(context, Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, count), null, this);
        foreach (var card in chosen.ToArray())
        {
            int best = IsUpgraded ? CurrentHighestNumber(card) : 0;
            await CardCmd.Discard(context, [card]);
            if (best > 0)
                await CreatureCmd.GainBlock(Self, best, ValueProp.Move, play);
        }
    }

    private static int CurrentHighestNumber(CardModel card)
    {
        // 一代读取仍在手中时的伤害、格挡、基础费用和主效果数值。
        var vars = card.DynamicVars;
        card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, vars);
        int cost = card.EnergyCost.CostsX ? 0 : card.EnergyCost.GetWithModifiers(CostModifiers.None);
        var visibleCombatValues = vars.Values.Where(value => value is DamageVar or BlockVar or CalculatedDamageVar or CalculatedBlockVar)
            .Select(value => (int)value.PreviewValue);
        int primary = card switch
        {
            HighCost => 0,
            ExhaustPower or Freeload or Pendulum => 1,
            HearthStone hearthStone => hearthStone.CountSpins(),
            Incompatible => Incompatible.LoadedMods,
            InfiniteResource => card.DynamicVars["Gold"].IntValue,
            WithoutTranslation => 16,
            _ => (int)(PermanentCardEdits.GetPrimaryEffect(card)?.PreviewValue ?? 0)
        };
        return visibleCombatValues.Append(cost).Append(primary).Max();
    }
    protected override void OnUpgrade() { }
}

// 卡牌「简洁文本」
public sealed class MinimalDescription() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        var chosen = await CardSelectCmd.FromHandForDiscard(context, Owner, new CardSelectorPrefs(SelectionScreenPrompt, 1), null, this);
        await CardCmd.DiscardAndDraw(context, chosen, 2);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

// 卡牌「视奸」
public sealed class Monitoring() : AuthorCard(0, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Design)
{
    protected override string ArtName => IsUpgraded ? "Monitoring+" : "Monitoring";
    public override string Title => IsUpgraded ? new MegaCrit.Sts2.Core.Localization.LocString("cards", Id.Entry + ".upgradedTitle").GetFormattedText() + "+" : base.Title;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var ordered = DrawPile.ToArray();
        if (ordered.Length == 0)
            return;
        var chosen = await CardSelectCmd.FromSimpleGrid(context, ordered, Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 0, Math.Min(ordered.Length, DynamicVars.Cards.IntValue)));
        if (IsUpgraded)
            await CardCmd.Discard(context, chosen);
    }
    protected override void OnUpgrade() { }
}

// 卡牌「繁琐操作」
public sealed class TediousAction() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var top = DrawPile.Take(DynamicVars.Cards.IntValue).ToArray();
        if (top.Length > 0)
            await CardCmd.Discard(context, await CardSelectCmd.FromSimpleGrid(context, top, Owner, new CardSelectorPrefs(SelectionScreenPrompt, 0, top.Length)));
        var discard = PileType.Discard.GetPile(Owner);
        if (discard.Cards.Count > 0 && (await CardSelectCmd.FromCombatPile(context, discard, Owner, new CardSelectorPrefs(SelectionScreenPrompt, 1))).SingleOrDefault() is { } recovered)
            await CardPileCmd.Add(recovered, PileType.Hand);
        if ((await SelectHand(context, 1, 1)).SingleOrDefault() is { } chosen)
            await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
        await Draw(context, DynamicVars.Cards.IntValue);
        await CardCmd.Discard(context, await SelectHand(context, 1, 1));
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// 卡牌「倏忽即逝」
public sealed class Transient() : AuthorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Malice)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var preserved = (await SelectHand(context, 0, DynamicVars.Cards.IntValue)).ToHashSet();
        foreach (var card in Hand.Concat(DrawPile).Concat(PileType.Discard.GetPile(Owner).Cards).ToArray())
        {
            if (!preserved.Contains(card))
                card.AddKeyword(CardKeyword.Exhaust);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(2);
}

// 卡牌「没费我打什么」
public sealed class WhatCanIDo() : AuthorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Malice)
{
    protected override bool HasEnergyCostX => true;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int count = ResolveEnergyXValue() + (IsUpgraded ? 1 : 0);
        if (count == 0)
            return;
        var drawn = (await Draw(context, count)).Where(card => card.IsUpgradable).ToArray();
        foreach (var card in drawn)
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        foreach (var card in DrawPile.Reverse().Where(card => card.IsUpgradable).Take(count).ToArray())
            CardCmd.Upgrade(card, CardPreviewStyle.None);
    }
    protected override void OnUpgrade() { }
}

// 卡牌「启动难题」
public sealed class BootProblem() : AuthorCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_GRAVE"));

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext context, ICombatState combatState)
    {
        if (player == Owner && combatState.RoundNumber == 1 && Pile?.Type == PileType.Draw)
            await CardPileCmd.Add(this, PileType.Discard);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var innate = DrawPile.Concat(PileType.Discard.GetPile(Owner).Cards)
            .Where(card => card.Keywords.Contains(CardKeyword.Innate)).ToArray();
        foreach (var card in innate)
        {
            if (Hand.Count == CardPile.MaxCardsInHand)
                break;
            var add = await CardPileCmd.Add(card, PileType.Hand);
            if (add.success && card.Pile?.Type == PileType.Hand)
                await Energy(1);
        }
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「跳吓」
public sealed class JumpScare() : AuthorCard(2, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies, AuthorTheme.None)
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_FIRST"));

    protected override string ArtName => IsMutable && CombatState != null && AuthorSettings.Enabled(nameof(JumpScare))
        ? "JumpScare+" : "JumpScare";
    protected override string PortraitPngPath => TalentedAuthor.AssetRoot + "/art/cards/JumpScare_p.png";
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(5), new PowerVar<WeakPower>(2)];
    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext context, ICombatState combatState)
    {
        if (player == Owner && combatState.RoundNumber == 1 && Pile?.Type == PileType.Draw)
            await CardCmd.AutoPlay(context, this, null);
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        bool showImpact = AuthorSettings.Enabled(nameof(JumpScare));
        var targets = Enemies.ToArray();
        // 相同的落地声在同一帧叠加。保留每道光柱的反馈，但总音量按一次冲击混合。
        float impactVolume = 1f / (targets.Length + 1);
        if (showImpact)
            LegacyCombatFx.WeightyImpact(Self, volume: impactVolume);
        foreach (var target in targets)
        {
            if (showImpact)
                LegacyCombatFx.WeightyImpact(target, volume: impactVolume);
            await Apply<PoisonPower>(context, DynamicVars.Poison.IntValue, target);
            await Apply<WeakPower>(context, DynamicVars.Weak.IntValue, target);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(3);
}

// 卡牌「多义性」
public sealed class Pun() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Design)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Apply<PunPower>(context, DynamicVars.Cards.IntValue);
        if (IsUpgraded)
            await Draw(context, 1);
        else
            await Apply<DrawNextDraftPower>(context, 1);
    }
    protected override void OnUpgrade() { }
}

// 能力牌「[卡牌名称]」
public sealed class Nameless() : AuthorCard(0, CardType.Power, CardRarity.Rare, TargetType.Self, AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<NamelessPower>(context, DynamicVars.Cards.IntValue);
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// 能力牌「限时能力」
public sealed class TemporaryPower() : AuthorCard(3, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Pulse", 10)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<TemporaryDraftPower>(context, DynamicVars["Pulse"].IntValue);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 能力牌「没有形态」
public sealed class ThereIsNoForm() : AuthorCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Picks", 1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<NoFormPower>(context, DynamicVars["Picks"].IntValue);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 能力牌「无法叠加」
public sealed class Unstackable() : AuthorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int increase = DynamicVars.Cards.IntValue - Self.GetPowerAmount<UnstackablePower>();
        if (increase > 0)
            await Apply<UnstackablePower>(context, increase);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// 能力牌「迷之时机」
public sealed class StrangeTrigger() : AuthorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(HoverTipFactory.FromCard<WhereThereIs>());
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int amount = DynamicVars.Cards.IntValue;
        if (await Apply<StrangeTriggerPower>(context, amount) is { } power)
            power.Mark(Enemies, amount);
    }
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 能力牌「游戏王玩家」
public sealed class YuGiOh() : AuthorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Triggers", 1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<PoisonDoublingPower>(context, DynamicVars["Triggers"].IntValue);
    protected override void OnUpgrade() => DynamicVars["Triggers"].UpgradeValueBy(1);
}
