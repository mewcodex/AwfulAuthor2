using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 卡牌「测试用」
public sealed class Testcard() : AuthorCard(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play, impact: LegacyImpact.VerticalSlash);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (Pile?.Type == PileType.Discard && power is VulnerablePower && amount > 0 && applier == Self)
            await CardPileCmd.Add(this, PileType.Hand);
    }
}

// 卡牌「击打」
public sealed class Strika() : AuthorCard(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play, impact: LegacyImpact.VerticalSlash);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「防御」
public sealed class AuthorDefend() : AuthorCard(1, CardType.Skill, CardRarity.Basic)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Defend];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Block(play);
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

// 卡牌「并非初始」
public sealed class AmIBasic() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    private int _extraDamage;
    [SavedProperty]
    public int ExtraDamage
    {
        get => _extraDamage;
        set
        {
            AssertMutable();
            _extraDamage = value;
            DynamicVars.Damage.BaseValue = InitialDamage + value;
        }
    }

    private int InitialDamage => IsUpgraded ? 12 : 9;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);

    protected override void AfterDowngraded() => DynamicVars.Damage.BaseValue = InitialDamage + ExtraDamage;

    internal void DoubleDamage() => ExtraDamage = Math.Min(999999, InitialDamage + 2 * ExtraDamage);
}

// 卡牌「路径依赖」
public sealed class PathDependence() : AuthorCard(2, CardType.Skill, CardRarity.Basic)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8, ValueProp.Move)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromOrb<FrostOrb>(), WatcherStances.CalmTip];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        if (RandomCard(Hand.Where(card => card.IsUpgradable)) is { } chosen)
            CardCmd.Upgrade(chosen, CardPreviewStyle.None);
        await OrbCmd.Channel(context, ModelDb.Orb<FrostOrb>().ToMutable(), Owner);
        if (WatcherStances.Active is { } watcher)
            await watcher.EnterCalm(Owner, this);
        else if (Self.GetPower<CalmPower>() == null)
        {
            await PowerCmd.Remove(Self.GetPower<DivinityPower>());
            await Apply<CalmPower>(context, 1);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

// 卡牌「零费抽二」
public sealed class NoCostDrawTwo() : FragmentCard(0, CardType.Skill, CardRarity.Basic, theme: AuthorTheme.Design)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Draw(context, DynamicVars.Cards.IntValue);
        if (IsUpgraded && await Spend(context, 2))
            await CardPileCmd.AddGeneratedCardToCombat(CreateClone(), PileType.Discard, Owner);
    }

    protected override void OnUpgrade() { }
}

// 卡牌「供需关系」
public sealed class SupplyAndDemand() : FragmentCard(1, CardType.Skill, CardRarity.Common)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Fragments", 4)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<FragmentPower>(context, DynamicVars["Fragments"].IntValue);
    protected override void OnUpgrade() => DynamicVars["Fragments"].UpgradeValueBy(2);
}

// 卡牌「定番」
public sealed class Standard() : FragmentCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5, ValueProp.Move), new EnergyVar(1), new CardsVar(1)];
    protected override bool ShouldGlowGoldInternal => CombatState != null && Fragments > 0;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        bool hasFragments = Fragments > 0;
        await Hit(context, play);
        if (hasFragments)
        {
            await Energy(DynamicVars.Energy.IntValue);
            await Draw(context, DynamicVars.Cards.IntValue);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「数学公式」
public sealed class Formula() : FragmentCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(0, ValueProp.Move), new DynamicVar("Multiplier", 4)];

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? source, CardPlay? play) =>
        source == this && dealer != null && props.IsPoweredAttack() ? dealer.GetPowerAmount<FragmentPower>() * DynamicVars["Multiplier"].BaseValue : 0;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // 一代 FlashAtkImgEffect 没有 LIGHTNING 分支，实际使用默认轻斜斩。
        await Hit(context, play, impact: LegacyImpact.DiagonalSlash);
        await Apply<FragmentPower>(context, 1);
    }
    protected override void OnUpgrade() => DynamicVars["Multiplier"].UpgradeValueBy(2);
}

// 卡牌「上限」
public sealed class GlassCeiling() : FragmentCard(1, CardType.Skill, CardRarity.Uncommon, theme: AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Limit", 3)];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int count = Fragments;
        if (count > 0 && await Spend(context, count))
            await Energy(Math.Min(count, DynamicVars["Limit"].IntValue));
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「缺少关键词」
public sealed class NoKeywords() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move), new PowerVar<PoisonPower>(3)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => AuthorSettings.Enabled(nameof(NoKeywords))
        ? base.AdditionalHoverTips.Concat([HoverTipFactory.FromPower<PoisonPower>(), Guide("KEYWORD_FRAGMENT"),
            HoverTipFactory.FromCard<WhereThereIs>()]) : base.AdditionalHoverTips;

    protected override void AddExtraArgsToDescription(LocString description) =>
        description.Add("Reveal", AuthorSettings.Enabled(nameof(NoKeywords)) ? 1 : 0);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Hit(context, play);
        if (play.Target is { IsAlive: true } target)
            await Apply<PoisonPower>(context, DynamicVars.Poison.IntValue, target);
        if (await Spend(context, 1))
            await Generate<WhereThereIs>(1, upgraded: UpgradeGeneratedMisfits);
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1);
        DynamicVars.Poison.UpgradeValueBy(2);
    }
}

// 卡牌「误入卡池」
public sealed class WhereThereIs() : AuthorCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2);
}

// 能力牌「负优化」
public sealed class NegativeOptimization() : FragmentCard(1, CardType.Power, CardRarity.Uncommon)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Fragments", 1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<NegativeOptimizationPower>(context, DynamicVars["Fragments"].IntValue);
    protected override void OnUpgrade() => DynamicVars["Fragments"].UpgradeValueBy(1);
}
