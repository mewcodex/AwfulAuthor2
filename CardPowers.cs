using HarmonyLib;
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

// 状态「多义性」
public sealed class PunPower() : AuthorPower("dark_embrace", "Pun")
{
    private bool _drawing;

    private async Task DrawBonus(PlayerChoiceContext context, Player player)
    {
        if (_drawing || Amount <= 0)
            return;
        _drawing = true;
        try
        {
            await PowerCmd.Decrement(this);
            await CardPileCmd.Draw(context, 2, player);
        }
        finally
        {
            _drawing = false;
        }
    }

    // 「多义性」按整次抽牌结算，只在实际抽到恰好一张时触发。
    [HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.Draw),
        [typeof(PlayerChoiceContext), typeof(decimal), typeof(Player), typeof(bool)])]
    private static class CompletedDraw
    {
        private static void Postfix(PlayerChoiceContext choiceContext, Player player, ref Task<IEnumerable<CardModel>> __result)
        {
            if (player.Creature.GetPower<PunPower>() is { _drawing: false } power)
                __result = FinishDraw(__result, power, choiceContext, player);
        }

        private static async Task<IEnumerable<CardModel>> FinishDraw(Task<IEnumerable<CardModel>> pending,
            PunPower power, PlayerChoiceContext context, Player player)
        {
            var drawn = await pending;
            if (drawn.Take(2).Count() == 1 && player.Creature.GetPower<PunPower>() == power)
                await power.DrawBonus(context, player);
            return drawn;
        }
    }
}

// 状态「多义性」
public sealed class DrawNextDraftPower() : AuthorPower("dark_embrace")
{
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        // 次回合的额外抽牌单独结算，才有机会触发「多义性」。
        int amount = Amount;
        await PowerCmd.Remove(this);
        await CardPileCmd.Draw(context, amount, player);
    }
}

// 状态「卡牌名称」
public sealed class NamelessPower() : AuthorPower("dark_embrace", "Nameless")
{
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature != Owner)
            return;
        var previous = CombatManager.Instance.History.CardPlaysStarted.Reverse()
            .Where(entry => entry.CardPlay.Player == play.Player && entry.CardPlay != play)
            .Select(entry => entry.CardPlay.Card).FirstOrDefault();
        if (previous != null && (previous.Id == play.Card.Id || previous is Nameless))
            await CardPileCmd.Draw(context, Amount, play.Player);
    }
}

// 状态「限时能力」
public sealed class TemporaryDraftPower() : AuthorPower("vigor", "TemporaryPower")
{
    protected override object InitInternalData() => new Dictionary<CardPlay, int>();

    public override Task BeforeCardPlayed(CardPlay play)
    {
        // 先记录出牌时的费用，同一张牌再次自动打出也有自己的 CardPlay。
        if (play.Player.Creature == Owner && !play.Card.EnergyCost.CostsX &&
            play.Card.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
            GetInternalData<Dictionary<CardPlay, int>>()[play] = Amount;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (!GetInternalData<Dictionary<CardPlay, int>>().Remove(play, out int amount))
            return;
        var enemies = Owner.CombatState!.GetOpponentsOf(Owner).Where(enemy => enemy.IsAlive).ToArray();
        await CreatureCmd.Damage(context, enemies, amount, ValueProp.Unpowered, Owner);
        await CreatureCmd.GainBlock(Owner, amount, ValueProp.Unpowered, null);
    }

    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

// 状态「没有形态」
public sealed class NoFormPower() : AuthorPower("dark_embrace", "ThereIsNoForm")
{
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        var state = Owner.CombatState!;
        var rng = player.RunState.Rng.CombatCardSelection;
        var groups = AuthorCard.CombatGenerationCandidates(player, player.Character.CardPool)
            .GroupBy(card => card.Rarity).OrderBy(group => group.Key)
            .Select(group => group.ToArray()).ToArray();
        for (int pick = 0; pick < Amount; pick++)
        {
            var options = groups.Select(group => state.CreateCard(group[rng.NextInt(group.Length)], player)).ToArray();
            if (options.Length > 0 && await CardSelectCmd.FromChooseACardScreen(context, options, player, canSkip: true) is { } chosen)
                await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, player);
        }
    }
}

// 状态「无法叠加」
public sealed class UnstackablePower() : AuthorPower("dark_embrace", "Unstackable")
{
    public override async Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || card.Pile?.Type != PileType.Hand ||
            card.Type is not (CardType.Status or CardType.Curse) || Owner.GetPower<NoDrawPower>() != null)
            return;
        await CardCmd.Exhaust(context, card);
        await CardPileCmd.Draw(context, Amount, card.Owner);
    }
}

// 状态「迷之时机」
public sealed class StrangeTriggerPower() : AuthorPower("dark_embrace", "StrangeTrigger")
{
    protected override object InitInternalData() => new Dictionary<Creature, int>();

    internal void Mark(IEnumerable<Creature> targets, int amount)
    {
        var marks = GetInternalData<Dictionary<Creature, int>>();
        foreach (var target in targets)
            marks[target] = marks.GetValueOrDefault(target) + amount;
    }

    private async Task GiveCards(Creature enemy)
    {
        if (Owner.Player is not { } player || !GetInternalData<Dictionary<Creature, int>>().TryGetValue(enemy, out int count))
            return;
        for (int i = 0; i < count; i++)
            await CardPileCmd.AddGeneratedCardToCombat(Owner.CombatState!.CreateCard<WhereThereIs>(player), PileType.Hand, player);
    }

    [HarmonyPatch]
    private static class BeforeMonsterAction
    {
        // 0.114 的敌人行动在异步状态机内，拦截 PerformMove 才能卡在行动前。
        private static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.AsyncMoveNext(AccessTools.DeclaredMethod(typeof(Creature), nameof(Creature.TakeTurn)));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var move = AccessTools.DeclaredMethod(typeof(MonsterModel), nameof(MonsterModel.PerformMove));
            var wrapper = AccessTools.DeclaredMethod(typeof(BeforeMonsterAction), nameof(GenerateBeforeMove));
            return new CodeMatcher(instructions)
                .MatchStartForward(CodeMatch.Calls(move))
                .ThrowIfInvalid("Expected Creature.TakeTurn to call MonsterModel.PerformMove.")
                .SetInstruction(new CodeInstruction(System.Reflection.Emit.OpCodes.Call, wrapper))
                .InstructionEnumeration();
        }

        // 「迷之时机」在受影响的敌人行动前生成「误入卡池」。
        private static async Task GenerateBeforeMove(MonsterModel monster)
        {
            foreach (var owner in monster.CombatState.GetOpponentsOf(monster.Creature))
                if (owner.IsAlive && owner.GetPower<StrangeTriggerPower>() is { } power)
                    await power.GiveCards(monster.Creature);
            await monster.PerformMove();
        }
    }
}

// 状态「游戏王玩家」
public sealed class PoisonDoublingPower() : AuthorPower("poison", "YuGiOh")
{
    private int _used;

    public override decimal ModifyPowerAmountGivenMultiplicative(PowerModel power, Creature giver, decimal amount, Creature? target, CardModel? source) =>
        giver == Owner && power is PoisonPower && amount > 0 && _used < Amount ? 2 : 1;

    public override Task AfterModifyingPowerAmountGiven(PowerModel power)
    {
        if (power is PoisonPower && _used < Amount)
        {
            _used++;
            Flash();
        }
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player)
            _used = 0;
        return Task.CompletedTask;
    }
}
