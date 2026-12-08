using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace AwfulAuthor2;

public abstract class AuthorPower(string icon, string? original = null) : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomIconPath => original == null
        ? $"res://images/atlases/power_atlas.sprites/{icon}_power.tres"
        : $"{TalentedAuthor.AssetRoot}/art/powers/{original}32.png";
    public override string CustomBigIconPath => original == null
        ? $"res://images/powers/{icon}_power.png"
        : $"{TalentedAuthor.AssetRoot}/art/powers/{original}84.png";
}

// 状态「碎片」
public sealed class FragmentPower() : AuthorPower("dexterity", "Fragment");

// 状态「平静」
public sealed class CalmPower() : AuthorPower("energy_next_turn", "Calm")
{
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterRemoved(Creature oldOwner) =>
        CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding &&
        oldOwner is { IsAlive: true, Player: { } player }
            ? PlayerCmd.GainEnergy(2, player)
            : Task.CompletedTask;
}

// 状态「负优化」
public sealed class NegativeOptimizationPower() : AuthorPower("feel_no_pain", "NegativeOptimization")
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [AuthorCard.Guide("BUG"), HoverTipFactory.FromPower<FragmentPower>()];

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature == Owner && play.Card is AuthorCard card && (card.Theme & AuthorTheme.Bug) != 0)
            await PowerCmd.Apply<FragmentPower>(context, Owner, Amount, Owner, card);
    }
}

// 状态「消耗能力」
public sealed class FragmentGuardPower() : AuthorPower("feel_no_pain", "ExhaustPower")
{
    private bool _active = true;

    public override LocString Description => _active
        ? base.Description
        : new LocString("powers", Id.Entry + ".inactiveDescription");

    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<FragmentPower>()];

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (_active && power.Owner == Owner && power is FragmentPower && amount > 0)
            await CreatureCmd.GainBlock(Owner, amount * Amount, ValueProp.Unpowered, null);
    }

    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        if (Owner.GetPower<FragmentPower>() is { Amount: >= 2 } fragments)
        {
            _active = true;
            await PowerCmd.ModifyAmount(context, fragments, -2, Owner, null);
            // 一代只响应获得碎片。维护费用产生的格挡由回合开始动作单独结算。
            await CreatureCmd.GainBlock(Owner, Amount * 2, ValueProp.Unpowered, null);
        }
        else
            _active = false;
    }
}

// 状态「辐射」
public sealed class RadiationPower() : AuthorPower("poison")
{
    public override PowerType Type => PowerType.Debuff;

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner))
            return;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner, Amount, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        if (Owner.IsAlive)
            await PowerCmd.Decrement(this);
    }
}

// 状态「延时收益」
public sealed class LateEarningPower() : AuthorPower("poison", "LateEarning")
{
    public override PowerType Type => PowerType.Debuff;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        var amount = Amount;
        await PowerCmd.Remove(this);
        await CreatureCmd.Damage(context, Owner, amount, ValueProp.Unpowered, Applier, null, null);
    }
}

// 状态「总量很高」
public sealed class DraftBlockPower() : AuthorPower("plated_armor", "ImbaAtAll")
{
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player)
        {
            await CreatureCmd.GainBlock(Owner, 3, ValueProp.Unpowered, null);
            await PowerCmd.Decrement(this);
        }
    }
}

// 状态「重峦叠嶂」
public sealed class StackAgainPower() : AuthorPower("plated_armor", "StackedAgain")
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<AuthorMetallicizePower>()];

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
            await PowerCmd.Apply<AuthorMetallicizePower>(context, Owner, Amount, Owner, null);
    }
}

// 状态「金属化」
public sealed class AuthorMetallicizePower() : AuthorPower("plating")
{
    public override async Task BeforeSideTurnEndEarly(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

// 状态「层层叠叠」
public sealed class StackedPower() : AuthorPower("plated_armor", "Stacked")
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<StackAgainPower>()];

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
            await PowerCmd.Apply<StackAgainPower>(context, Owner, Amount, Owner, null);
    }
}

// 状态「铁斩波爱好者」
public sealed class IronWavePower() : AuthorPower("feel_no_pain", "IronWaveLover")
{
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature == Owner && play.Card.Type == CardType.Attack)
        {
            if (play.Card.DynamicVars.TryGetValue("Damage", out var damage) && damage.BaseValue > 0)
                await CreatureCmd.GainBlock(Owner, damage.BaseValue, ValueProp.Unpowered, null);
            await PowerCmd.Decrement(this);
        }
    }

    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

// 状态「旋律」
public sealed class RhythmPower() : AuthorPower("energy_next_turn", "Rhythm")
{
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        var cost = play.Card.EnergyCost;
        if (play.Player.Creature != Owner || cost.CostsX || cost.GetWithModifiers(CostModifiers.None) != Amount)
            return;
        await PlayerCmd.GainEnergy(1, play.Player);
        if (Amount >= 3)
            await PowerCmd.Remove(this);
        else
            await PowerCmd.Apply<RhythmPower>(context, Owner, 1, Owner, play.Card);
    }
}

// 状态「动人旋律」
public sealed class CharmingRhythmPower() : AuthorPower("energy_next_turn", "CharmingRhythm")
{
    public override Task AfterCombatEnd(MegaCrit.Sts2.Core.Rooms.CombatRoom room)
    {
        CharmingRhythmMusic.Stop();
        return Task.CompletedTask;
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<RhythmPower>()];

    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        if (Owner.GetPowerAmount<RhythmPower>() + Amount > 3)
            await PowerCmd.Remove(Owner.GetPower<RhythmPower>());
        else
            await PowerCmd.Apply<RhythmPower>(context, Owner, Amount, Owner, null);
    }
}

// 状态「慢启动」
public sealed class RegigigasPower() : AuthorPower("poison", "Regigigas")
{
    public override PowerType Type => PowerType.Debuff;

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner) ? PowerCmd.Decrement(this) : Task.CompletedTask;

    public override Task AfterRemoved(Creature oldOwner) =>
        PowerCmd.Apply<PoisonPower>(new ThrowingPlayerChoiceContext(), oldOwner, 27, oldOwner, null);
}
