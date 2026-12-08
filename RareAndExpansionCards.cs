using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib;
using STS2RitsuLib.Keywords;

namespace AwfulAuthor2;

// 卡牌「升级盲盒」
public sealed class BlindBox() : AuthorCard(4, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5, ValueProp.Move), new BlockVar(5, ValueProp.Move), new DynamicVar("Debuff", 1)];
    public override int MaxUpgradeLevel => 99;

    protected override void AddExtraArgsToDescription(LocString description) =>
        description.Add("TextTier", CurrentUpgradeLevel switch { >= 10 => 4, >= 9 => 3, >= 5 => 2, >= 4 => 1, _ => 0 });

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        if (play.Target is not { } target)
            return;
        var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target)
            .WithLegacyImpact(LegacyImpact.HeavyBlunt);
        bool minion = target.GetPower<MinionPower>() != null;
        await attack.Execute(context);
        int level = CurrentUpgradeLevel;
        if (level >= 10)
            await CreatureCmd.Heal(Self, attack.Results.SelectMany(group => group).Sum(result => result.UnblockedDamage));
        // 斩杀奖励升级牌组里的那张，当前战斗副本的等级不会因此改变。
        if (level >= 9 && !target.IsAlive && !minion && DeckVersion is { IsUpgradable: true } deckCard)
            CardCmd.Upgrade(deckCard, CardPreviewStyle.None);
        if (!target.IsAlive)
            return;
        if (level >= 4)
            await Apply<WeakPower>(context, DynamicVars["Debuff"].IntValue, target);
        if (level >= 5)
            await Apply<VulnerablePower>(context, DynamicVars["Debuff"].IntValue, target);
    }

    protected override void OnUpgrade()
    {
        int level = CurrentUpgradeLevel;
        DynamicVars.Damage.UpgradeValueBy(3 + level);
        if (level % 2 == 0)
            DynamicVars.Block.UpgradeValueBy(3 + level);
        if (level % 3 == 0)
            DynamicVars["Debuff"].UpgradeValueBy(1);
        if (level is 3 or 7)
            EnergyCost.UpgradeBy(-1);
    }
}

// 卡牌「白嫖」
public sealed class Freeload() : AuthorCard(-1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.None)
{
    private static CardKeyword _bonusDraw;

    internal static void RegisterKeyword() => _bonusDraw = RitsuLibFramework.GetKeywordRegistry(Entry.ModId)
        .RegisterCardKeywordOwnedByLocNamespace("BONUS_DRAW").CardKeywordValue;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable, _bonusDraw, CardKeyword.Ethereal];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(HoverTipFactory.FromPower<MantraPower>());

    public override Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw) =>
        card == this ? Draw(context, 1) : Task.CompletedTask;
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) =>
        play.Player == Owner && Pile?.Type == PileType.Hand ? MantraPower.Gain(context, Owner, 1, this) : Task.CompletedTask;
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        card == this && Pile?.Type is PileType.Discard or PileType.Exhaust
            ? MantraPower.Clear(Self) : Task.CompletedTask;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
}

public abstract class ExpansionCard(int cost, CardType type, TargetType target = TargetType.Self)
    : AuthorTokenCard(cost, type, target)
{
    public override CardPoolModel VisualCardPool => ModelDb.CardPool<AuthorCards>();
}

// 卡牌「裁切」
public sealed class Cutting() : ExpansionCard(1, CardType.Attack, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12, ValueProp.Move), new BlockVar(12, ValueProp.Move)];
    private static IEnumerable<CardModel> Pieces => [ModelDb.Card<FragmentDefend>(), ModelDb.Card<FragmentAttack>()];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        base.AdditionalHoverTips.Concat(Pieces.Select(card => HoverTipFactory.FromCard(card)));
    // 一代裁切后原牌离开本场战斗，不进消耗堆。
    protected override CardLocation GetResultLocationForCardPlay() => new(Owner, PileType.None, CardPilePosition.Bottom);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        await Hit(context, play, impact: LegacyImpact.HeavySlash);
        foreach (var piece in Pieces)
            await CardPileCmd.AddGeneratedCardToCombat(CombatState!.CreateCard(piece, Owner), PileType.Hand, Owner);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「剑」
public sealed class FragmentAttack() : AuthorTokenCard(1, CardType.Attack, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12, ValueProp.Move), new BlockVar(-1, ValueProp.Move)];
    public override bool GainsBlock => false;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play, impact: LegacyImpact.DiagonalSlash);
    // 一代升级增加的是未使用的格挡值，打出时仍只造成伤害。
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

// 卡牌「防御」
public sealed class FragmentDefend() : AuthorTokenCard(1, CardType.Skill)
{
    protected override string ArtName => "Defend";
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Block(play);
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

// 卡牌「飞跃」
public sealed class Leap() : ExpansionCard(1, CardType.Skill)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(14, ValueProp.Move), new DynamicVar("Loss", 5)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        await Apply<ReduceBlockNextTurnPower>(context, 5);
    }
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4);
}

// 卡牌「斩尽杀绝」
public sealed class Massacre() : ExpansionCard(3, CardType.Attack, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(30, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        bool minion = target.GetPower<MinionPower>() != null;
        await Hit(context, play);
        var remaining = Enemies.ToArray();
        if (!target.IsAlive && !minion && remaining.Length > 0)
        {
            var judged = remaining[Owner.RunState.Rng.CombatTargets.NextInt(remaining.Length)];
            await LegacyCombatFx.PlayJudgementAsync(judged);
            await CreatureCmd.Kill(judged, this);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「神谕打击」
public sealed class OracleStrike() : ExpansionCard(1, CardType.Attack, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6, ValueProp.Move)];
    private bool _calledByOracle;
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Hit(context, play);
        if (_calledByOracle)
            return;
        // 先记下抽牌堆副本，连打过程中牌堆会变化，跟打牌也不能再发起一轮。
        var oracles = DrawPile.OfType<OracleStrike>().ToArray();
        foreach (var oracle in oracles)
        {
            if (oracle.Pile?.Type != PileType.Draw || CombatManager.Instance.IsOverOrEnding)
                continue;
            oracle._calledByOracle = true;
            oracle.ExhaustOnNextPlay = false;
            try { await CardCmd.AutoPlay(context, oracle, null); }
            finally { oracle._calledByOracle = false; }
        }
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3);
}

// 卡牌「冥界交易」
public sealed class ShadowPact() : ExpansionCard(1, CardType.Skill)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var pool = CombatGenerationCandidates(Owner, Owner.Character.CardPool).ToArray();
        for (int i = 0; i < 2; i++)
        {
            if (RandomCard(pool) is not { } template)
                break;
            var card = CombatState!.CreateCard(template, Owner);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, Owner, CardPilePosition.Random);
        }
        await Energy(DynamicVars.Energy.IntValue);
    }
    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1);
}
