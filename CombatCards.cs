using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 卡牌「无法计算」
public sealed class CannotCalculate() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Move), new PowerVar<VigorPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { } target)
        {
            await Apply<VigorPower>(context, DynamicVars["VigorPower"].IntValue);
            await Apply<VulnerablePower>(context, 1, target);
            await Hit(context, play);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1);
        DynamicVars["VigorPower"].UpgradeValueBy(1);
    }
}

// 卡牌「升级了吗？」
public sealed class DidIUpgraded() : AuthorCard(0, CardType.Skill, CardRarity.Common, theme: AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(5, ValueProp.Move), new PowerVar<WeakPower>(2)];
    public override TargetType TargetType => IsUpgraded ? TargetType.AnyEnemy : TargetType.Self;

    protected override void AddExtraArgsToDescription(LocString description) =>
        description.Add("Reveal", AuthorSettings.Enabled(nameof(DidIUpgraded)) ? 1 : 0);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        if (IsUpgraded && play.Target is { } target)
            await Apply<WeakPower>(context, 2, target);
    }
    protected override void OnUpgrade() { }
}

// 卡牌「动画时间」
public sealed class AnimeTime() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.None)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PerGain", 1), new DynamicVar("Times", 9)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int times = (int)Hook.ModifyBlock(CombatState!, Self, DynamicVars["Times"].BaseValue, ValueProp.Move, this, play, out _);
        for (int i = 0; i < times; i++)
            await CreatureCmd.GainBlock(Self, 1, ValueProp.Unpowered, null, fast: true);
    }
    protected override void OnUpgrade() => DynamicVars["Times"].UpgradeValueBy(3);
}

// 卡牌「模型崩坏」
public sealed class BrokenModule() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies, AuthorTheme.None)
{
    protected override string ArtName => IsUpgraded ? "BrokenModule+" : "BrokenModule";
    public override bool GainsBlock => false;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(9, ValueProp.Move), new BlockVar(9, ValueProp.Move), new DynamicVar("HiddenEffect", 9)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .TargetingAllOpponents(CombatState!).Execute(context);
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3);
        DynamicVars.Block.UpgradeValueBy(3);
        DynamicVars["HiddenEffect"].UpgradeValueBy(3);
    }
}

// 卡牌「狂野升级」
public sealed class CrazyUpgrade() : AuthorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Loss", 6), new DynamicVar("Hits", 2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        for (int i = 0; i < 2 && target.IsAlive; i++)
            await CreatureCmd.Damage(context, target, DynamicVars["Loss"].IntValue, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
    }
    protected override void OnUpgrade() => DynamicVars["Loss"].UpgradeValueBy(6);
}

// 卡牌「过度限制」
public sealed class Overlimit() : FragmentCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.Malice | AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9, ValueProp.Move), new DynamicVar("Spend", 2)];
    protected override bool IsPlayable => IsUpgraded || Fragments >= DynamicVars["Spend"].IntValue;
    protected override string ArtName => IsUpgraded ? "Overlimit+" : "Overlimit";

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        decimal damage = CalculateAttackDamage(target, DynamicVars.Damage.BaseValue, play);
        await ConsumeVigor();
        await DealCalculatedDamage(context, play, [target], damage);
        int spend = DynamicVars["Spend"].IntValue;
        if (!CombatManager.Instance.IsOverOrEnding && await Spend(context, spend) && target.IsAlive)
            await DealCalculatedDamage(context, play, [target], (int)damage * spend);
    }
    protected override void OnUpgrade() => DynamicVars["Spend"].UpgradeValueBy(1);
}

// 卡牌「指代不明」
public sealed class PersonalPronoun() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.None)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Count", 1), new DynamicVar("PerCard", 8)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var chosen = (await SelectHand(context, 0, DynamicVars["Count"].IntValue)).ToArray();
        foreach (var card in chosen)
            await CardCmd.Exhaust(context, card);
        // 一代逐张结算中毒和格挡，合并会改变人工制品和敏捷的效果。
        for (int i = 0; i < chosen.Length; i++)
        {
            if (play.Target is { } target)
                await Apply<PoisonPower>(context, DynamicVars["Count"].IntValue, target);
            await CreatureCmd.GainBlock(Self, DynamicVars["PerCard"].IntValue, ValueProp.Move, play);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PerCard"].UpgradeValueBy(3);
        DynamicVars["Count"].UpgradeValueBy(1);
    }
}

// 卡牌「概率学家」
public sealed class Probabilistic() : AuthorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move), new DynamicVar("Chance", 50)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var rolls = Owner.RunState.Rng.CombatCardSelection;
        int chance = DynamicVars["Chance"].IntValue;
        bool[] triggered = new bool[4];
        // 一代先掷四次再结算，且等于阈值也成功。
        for (int effect = 0; effect < triggered.Length; effect++)
            triggered[effect] = rolls.NextInt(100) <= chance;

        for (int effect = 0; effect < triggered.Length; effect++)
        {
            if (!triggered[effect])
                continue;
            var targets = Enemies.ToArray();
            if (targets.Length == 0)
                break;
            var rng = Owner.RunState.Rng.CombatTargets;
            var target = targets[rng.NextInt(targets.Length)];
            if (effect < 2)
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target)
                    .WithLegacyImpact(LegacyImpact.HorizontalSlash).Execute(context);
            else if (effect == 2)
                await Apply<VulnerablePower>(context, 3, target);
            else
                await Apply<WeakPower>(context, 3, target);
        }
    }
    protected override void OnUpgrade() => DynamicVars["Chance"].UpgradeValueBy(25);
}

// 卡牌「超高费用」
public sealed class HighCost() : AuthorCard(7, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Percent", 10)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { } target)
            await CreatureCmd.SetCurrentHp(target, target.CurrentHp * DynamicVars["Percent"].IntValue / 100);
    }
    protected override void OnUpgrade() => DynamicVars["Percent"].UpgradeValueBy(-5);
}

// 卡牌「喜欢针对」
public sealed class TinyTarget() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<VulnerablePower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        int block = target.Block;
        int vulnerable = DynamicVars.Vulnerable.IntValue;
        await Apply<VulnerablePower>(context, vulnerable, target);
        if (block == 0)
            return;
        await CreatureCmd.LoseBlock(context, target, block, Self);
        await Apply<VulnerablePower>(context, vulnerable, target);
        if (target.GetPower<BarricadePower>() != null)
        {
            LegacyCombatFx.PlayImpact(target, LegacyImpact.Fire);
            await CreatureCmd.Damage(context, target, block, ValueProp.Unpowered, this, play);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Vulnerable.UpgradeValueBy(1);
}

// 卡牌「纯粹白板」
public sealed class Useless() : FragmentCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(4)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        if (IsUpgraded)
            await Apply<PoisonPower>(context, 4, target);
        if (await Spend(context, 2))
        {
            if (target.GetPower<PoisonPower>() is { } poison)
                await PowerCmd.ModifyAmount(context, poison, poison.Amount, Self, this);
            if (play.IsLastInSeries && Pile?.Type == PileType.Play)
            await CardCmd.Exhaust(context, this);
        }
    }
    protected override void OnUpgrade() { }
}

// 卡牌「顶峰相见」
public sealed class YouAreTheTop() : AuthorCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(16, ValueProp.Move)];
    private CardModel ReferencedStatus => IsUpgraded ? ModelDb.Card<Dazed>() : ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Void>();
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(HoverTipFactory.FromCard(ReferencedStatus));

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Hit(context, play);
        var status = CombatState!.CreateCard(ReferencedStatus, Owner);
        await CardPileCmd.AddGeneratedCardToCombat(status, PileType.Draw, Owner, CardPilePosition.Top);
    }
    protected override void OnUpgrade() { }
}

// 卡牌「纯粹伤口」
public sealed class JustWound() : AuthorCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self, AuthorTheme.Design)
{
    public override CardType Type => IsUpgraded ? CardType.Attack : base.Type;
    protected override string ArtName => IsUpgraded ? "JustWound+" : "JustWound";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3), new EnergyVar(2)];
    // 一代检查整手技能牌，未升级时本牌自己也算在内。
    protected override bool IsPlayable => !Hand.Any(card => card.Type == CardType.Skill);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Draw(context, 3);
        await Energy(2);
    }
    protected override void OnUpgrade() { }
}

// 卡牌「血量不值钱」
public sealed class WhoNeedHp() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(4), new DynamicVar("HpLoss", 4)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var loss = Math.Max(0, DynamicVars["HpLoss"].IntValue + Self.GetPowerAmount<StrengthPower>());
        await Apply<StrengthPower>(context, DynamicVars.Strength.IntValue);
        await CreatureCmd.Damage(context, Self, loss, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
    }
    protected override void OnUpgrade() => DynamicVars.Strength.UpgradeValueBy(2);
}

// 卡牌「无限养猪」
public sealed class InfiniteResource() : AuthorCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Heal", 2), new DynamicVar("Gold", 5)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int heal = DynamicVars["Heal"].IntValue;
        int overflow = Math.Max(0, Self.CurrentHp + heal - Self.MaxHp);
        if (overflow > 0)
            await CreatureCmd.GainMaxHp(Self, overflow);
        await CreatureCmd.Heal(Self, heal - overflow);
        await PlayerCmd.GainGold(DynamicVars["Gold"].IntValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Heal"].UpgradeValueBy(2);
        DynamicVars["Gold"].UpgradeValueBy(5);
    }
}

// 卡牌「挥金如土」
public sealed class IAmRich() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Malice)
{
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Percent", 15)];
    private int GoldBlock => Owner.Gold * DynamicVars["Percent"].IntValue / 100;

    protected override void AddExtraArgsToDescription(LocString description) =>
        description.Add("GoldBlock", Pile?.Type is PileType.Hand or PileType.Play ? GoldBlock : 0);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // 一代用金币数计算格挡，金币雨只是动画，实际不扣金币。
        await CreatureCmd.GainBlock(Self, GoldBlock, ValueProp.Move, play);
    }
    protected override void OnUpgrade() => DynamicVars["Percent"].UpgradeValueBy(5);
}
