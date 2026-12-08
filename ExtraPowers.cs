using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 状态「力量恢复」
public sealed class JudgmentRestorePower() : AuthorPower("strength")
{
    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner) || !Owner.IsAlive)
            return;

        await PowerCmd.Apply<StrengthPower>(context, Owner, Amount, Owner, null);
        await PowerCmd.Remove(this);
    }
}

// 状态「真言」
public sealed class MantraPower() : AuthorPower("vigor", "Mantra")
{
    private const int DivinityThreshold = 10;

    // 「白嫖」和「虔信」借用观者的真言及累计统计，并由观者执行换姿。
    internal static Task Gain(PlayerChoiceContext context, Player player, int amount, CardModel? source) =>
        WatcherStances.Active is { } watcher ? watcher.GainMantra(player, amount, source) :
        PowerCmd.Apply<MantraPower>(context, player.Creature, amount, player.Creature, source);

    // 「白嫖」离手时清除同一个玩家当前使用的真言池。
    internal static Task Clear(Creature creature) => PowerCmd.Remove(WatcherStances.Active is { } watcher
        ? creature.GetPower(ModelDb.GetId(watcher.MantraType))
        : creature.GetPower<MantraPower>());

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0 || Amount < DivinityThreshold || Owner.Player is not { } player)
            return;
        // 一次获得真言只扣一次门槛，超出的层数留在真言池。
        await PowerCmd.ModifyAmount(context, this, -DivinityThreshold, Owner, cardSource);
        if (WatcherStances.Active is { } watcher)
        {
            await watcher.EnterDivinity(player, cardSource);
            return;
        }
        if (Owner.GetPower<DivinityPower>() != null)
            return;

        await PowerCmd.Remove(Owner.GetPower<CalmPower>());
        await PowerCmd.Apply<DivinityPower>(context, Owner, 1, Owner, cardSource);
    }
}

// 状态「神格」
public sealed class DivinityPower() : AuthorPower("vigor", "Divinity")
{
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer == Owner && props.IsPoweredAttack() ? 3 : 1;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource) =>
        Owner.Player is { } player ? PlayerCmd.GainEnergy(3, player) : Task.CompletedTask;

    // 一代在持有者下一回合开始时离开神格。
    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState) =>
        participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

// 状态「下回合格挡减少」
public sealed class ReduceBlockNextTurnPower() : AuthorPower("vigor")
{
    public override PowerType Type => PowerType.Debuff;

    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        await PowerCmd.Apply<ReduceBlockPower>(context, Owner, Amount, Owner, null);
        await PowerCmd.Remove(this);
    }
}

// 状态「格挡减少」
public sealed class ReduceBlockPower() : AuthorPower("vigor")
{
    public override PowerType Type => PowerType.Debuff;

    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != Owner || amount <= 0)
            return;
        var context = new ThrowingPlayerChoiceContext();
        decimal lost = Math.Min(Amount, amount);
        await PowerCmd.ModifyAmount(context, this, -lost, Owner, cardSource);
        await CreatureCmd.LoseBlock(context, creature, lost, Owner);
    }

    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}
