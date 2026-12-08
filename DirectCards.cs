using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 卡牌「硬编码」
public sealed class Hardcode() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    private int HardcodedDamage => IsUpgraded ? 18 : 14;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14, ValueProp.Unpowered)];

    // 一代直接替换卡面上的数字，升级预览也使用普通文字颜色。
    protected override void AddExtraArgsToDescription(LocString description) => description.Add("HardcodedDamage", HardcodedDamage);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        await ConsumeVigor();
        await DealCalculatedDamage(context, play, [target], HardcodedDamage);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

// 能力牌「白卡能力」
public sealed class CommonPower() : AuthorCard(1, CardType.Power, CardRarity.Common, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Stats", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Apply<StrengthPower>(context, DynamicVars["Stats"].IntValue);
        await Apply<DexterityPower>(context, DynamicVars["Stats"].IntValue);
    }
    protected override void OnUpgrade() => DynamicVars["Stats"].UpgradeValueBy(1);
}

// 卡牌「危险设计」
public sealed class DangerousDesign() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<VigorPower>(3), new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Apply<VigorPower>(context, DynamicVars["VigorPower"].IntValue);
        await Draw(context, 1);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「无意义操作」
public sealed class Meaningless() : AuthorCard(0, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Draw(context, 1);
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 卡牌「搞错重点」
public sealed class MissThePoint() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6, ValueProp.Move), new PowerVar<VigorPower>(3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        await Apply<VigorPower>(context, DynamicVars["VigorPower"].IntValue);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

// 卡牌「电表倒转」
public sealed class Recharge() : AuthorCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move), new EnergyVar(1)];
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Hit(context, play);
        await Energy(1);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「变量X」
public sealed class VariableX() : AuthorCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10, ValueProp.Move)];
    protected override bool HasEnergyCostX => true;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「塞爆手牌」
public sealed class MyHandIsFull() : AuthorCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(6)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(HoverTipFactory.FromCard<WhereThereIs>());
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Generate<WhereThereIs>(DynamicVars.Cards.IntValue, upgraded: UpgradeGeneratedMisfits);
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(2);
}

// 卡牌「没有伤害」
public sealed class ZeroDamage() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7, ValueProp.Move), new CardsVar(1)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(HoverTipFactory.FromCard<WhereThereIs>());

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        await Generate<WhereThereIs>(DynamicVars.Cards.IntValue, upgraded: UpgradeGeneratedMisfits);
    }
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// 卡牌「文本错误」
public sealed class WrongDescription() : AuthorCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(15, ValueProp.Move)];
    protected override void AddExtraArgsToDescription(LocString description) =>
        description.Add("Reveal", AuthorSettings.Enabled(nameof(WrongDescription)) ? 1 : 0);
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play, 2);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5);

}

// 卡牌「数值填错」
public sealed class WrongNumber() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4, ValueProp.Unpowered), new DamageAsBlockVar(), new BlockAsCardsVar()];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;

        // 原版故意错用伤害和格挡的计算结果，力量加格挡，敏捷加抽牌。
        decimal block = CalculateAttackDamage(target, DynamicVars.Block.BaseValue, play);
        decimal draw = Hook.ModifyBlock(CombatState!, Self, DynamicVars.Cards.BaseValue, ValueProp.Move, this, play, out _);
        await ConsumeVigor();
        await CreatureCmd.GainBlock(Self, (int)Math.Max(0, block), ValueProp.Unpowered, play);
        await DealCalculatedDamage(context, play, [target], DynamicVars.Damage.BaseValue);
        await Draw(context, (int)Math.Max(0, draw));
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2);
        DynamicVars.Block.UpgradeValueBy(2);
    }

    // 一代在卡面和结算中都交换了伤害、格挡变量。
    private sealed class DamageAsBlockVar() : BlockVar(4, ValueProp.Unpowered)
    {
        public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
        {
            base.UpdateCardPreview(card, previewMode, target, false);
            if (runGlobalHooks)
                PreviewValue = Hook.ModifyDamage(card.Owner.RunState, card.CombatState, target, card.Owner.Creature,
                    BaseValue, ValueProp.Move, card, null, ModifyDamageHookType.Additive | ModifyDamageHookType.Multiplicative,
                    previewMode, out _);
        }
    }

    private sealed class BlockAsCardsVar() : CardsVar(1)
    {
        public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks) =>
            PreviewValue = runGlobalHooks
                ? Hook.ModifyBlock(card.CombatState!, card.Owner.Creature, BaseValue, ValueProp.Move, card, null, out _)
                : BaseValue;
    }
}

// 卡牌「总量很高」
public sealed class ImbaAtAll() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(3, ValueProp.Move), new DynamicVar("Turns", 3)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        await Apply<DraftBlockPower>(context, DynamicVars["Turns"].IntValue);
    }
    protected override void OnUpgrade() => DynamicVars["Turns"].UpgradeValueBy(2);
}

// 能力牌「消耗能力」
public sealed class ExhaustPower() : FragmentCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<FragmentGuardPower>(context, 1);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「假装创新」
public sealed class FakeCreativity() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Design)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Radiation", 3)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_RADIATION"));

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { } target)
        {
            await Apply<PoisonPower>(context, DynamicVars["Radiation"].IntValue, target);
            await Apply<PoisonPower>(context, DynamicVars["Radiation"].IntValue, target);
        }
    }
    protected override void OnUpgrade() => DynamicVars["Radiation"].UpgradeValueBy(1);
}

// 卡牌「忘记判断」
public sealed class ForgetToJudgment() : AuthorCard(1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.Bug)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Loss", 8)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        foreach (var target in Enemies.ToArray())
        {
            int amount = DynamicVars["Loss"].IntValue;
            await Apply<StrengthPower>(context, -amount, target);
            await Apply<JudgmentRestorePower>(context, amount, target);
        }
    }
    protected override void OnUpgrade() => DynamicVars["Loss"].UpgradeValueBy(4);
}

// 卡牌「延时收益」
public sealed class LateEarning() : AuthorCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("DelayedDamage", 15)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { } target)
            await Apply<LateEarningPower>(context, DynamicVars["DelayedDamage"].IntValue, target);
    }
    protected override void OnUpgrade() => DynamicVars["DelayedDamage"].UpgradeValueBy(5);
}

// 卡牌「偷窃敏捷」
public sealed class StealDexterity() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<DexterityPower>(2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { } target)
        {
            await Apply<DexterityPower>(context, -DynamicVars.Dexterity.IntValue, target);
            await Apply<DexterityPower>(context, DynamicVars.Dexterity.IntValue);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Dexterity.UpgradeValueBy(1);
}

// 卡牌「雷吉奇卡斯」
public sealed class Regigigas() : AuthorCard(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.Design)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Turns", 5)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;

        // 一代逐层施加，每层分别消耗人工制品。施加者也是目标自己。
        for (int i = 0; i < DynamicVars["Turns"].IntValue; i++)
            await PowerCmd.Apply<RegigigasPower>(context, target, 1, target, this);
    }
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「铁斩波爱好者」
public sealed class IronWaveLover() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<IronWavePower>(context, DynamicVars.Cards.IntValue);
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}

// 能力牌「动人旋律」
public sealed class CharmingRhythm() : AuthorCard(1, CardType.Power, CardRarity.Rare, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Rhythm", 1)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_RHYTHM"));

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Apply<RhythmPower>(context, 1);
        await Apply<CharmingRhythmPower>(context, 1);
        CharmingRhythmMusic.Start();
    }
    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 能力牌「层层叠叠」
public sealed class Stacked() : AuthorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_STACKED"));

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Stacks", 1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Apply<StackedPower>(context, DynamicVars["Stacks"].IntValue);
    protected override void OnUpgrade() => DynamicVars["Stacks"].UpgradeValueBy(1);
}
