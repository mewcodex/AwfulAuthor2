using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 能力牌「灵摆卡组」
public sealed class Pendulum() : AuthorCard(3, CardType.Power, CardRarity.Rare)
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        Guide("KEYWORD_FUSION"), Guide("KEYWORD_SYNCHRO"),
        Guide("KEYWORD_XYZ"), Guide("KEYWORD_PENDULUM")
    ];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Apply<FusionPower>(context, 1);
        await Apply<SynchroPower>(context, 1);
        await Apply<XyzPower>(context, 1);
        await Apply<PendulumScalePower>(context, 1);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

public abstract class PendulumTriggeredPower(string icon, string original) : AuthorPower(icon, original)
{
    private Pendulum? _source;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _source = cardSource as Pendulum;
        return Task.CompletedTask;
    }

    protected CardModel? PreviousCard(CardPlay play)
    {
        if (play.Player.Creature != Owner)
            return null;
        // 一代在安装状态的那张牌结算时尚未触发状态。已有状态仍会响应后续打出的灵摆卡组。
        bool justApplied = play.Card == _source;
        _source = null;
        if (justApplied)
            return null;

        // 一代从本方第三次出牌起才比较上一张。使用开始记录，保留嵌套自动出牌的历史顺序。
        var history = CombatManager.Instance.History.Entries;
        var entries = history as IReadOnlyList<CombatHistoryEntry> ?? history.ToArray();
        CardModel? previous = null;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i] is not CardPlayStartedEntry { CardPlay: var started } ||
                started.Player != play.Player || started == play)
                continue;
            if (previous != null)
                return previous;
            previous = started.Card;
        }
        return null;
    }
}

// 状态「融合」
public sealed class FusionPower() : PendulumTriggeredPower("dark_embrace", "Fusion")
{
    private CardType? _firstType;

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (PreviousCard(play) is not { } previous)
            return;
        CardType? first = _firstType;
        _firstType = previous.Type;
        if (previous.Type == play.Card.Type)
            await PowerCmd.Apply<FusionPower>(context, Owner, 1, Owner, play.Card);
        else if (first != null && first != play.Card.Type && first != previous.Type)
        {
            if (Amount >= 10)
                await CardPileCmd.Draw(context, Amount / 10, play.Player);
            else if (Amount >= 5)
            {
                var prompt = new LocString("static_hover_tips", "AWFUL_AUTHOR_FUSION.prompt");
                var discarded = await CardSelectCmd.FromHandForDiscard(context, play.Player, new CardSelectorPrefs(prompt, 1), null, this);
                await CardCmd.DiscardAndDraw(context, discarded, 1);
            }
        }
    }
}

// 状态「同调」
public sealed class SynchroPower() : PendulumTriggeredPower("dexterity", "Synchro")
{
    private int _discounts;
    private bool _incrementingFromPlay;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        // 一代只有叠加状态时才按每 12 层补减费次数，出牌直接加层不补次数。
        if (power == this && amount > 0 && !_incrementingFromPlay)
            _discounts += Amount / 12 - (Amount - (int)amount) / 12;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (PreviousCard(play) is not { } previous)
            return;
        int cost = OriginalCost(play.Card);
        if (cost >= OriginalCost(previous))
        {
            _incrementingFromPlay = true;
            try { await PowerCmd.ModifyAmount(context, this, 1, Owner, play.Card); }
            finally { _incrementingFromPlay = false; }
        }
        else
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        if (cost < 2 || _discounts == 0 || PileType.Hand.GetPile(play.Player).Cards.Count == 0)
            return;
        var prompt = new LocString("static_hover_tips", "AWFUL_AUTHOR_SYNCHRO.prompt");
        _discounts--;
        var chosen = (await CardSelectCmd.FromHand(context, play.Player, new CardSelectorPrefs(prompt, 1), null, this)).SingleOrDefault();
        if (chosen != null && !chosen.EnergyCost.CostsX)
        {
            int baseCost = chosen.EnergyCost.GetWithModifiers(CostModifiers.None);
            if (baseCost > 0)
                chosen.EnergyCost.SetCustomBaseCost(baseCost - 1);
        }
    }

    private static int OriginalCost(CardModel card) => card.EnergyCost.CostsX ? -1 : card.EnergyCost.GetWithModifiers(CostModifiers.All);
}

// 状态「超量」
public sealed class XyzPower() : PendulumTriggeredPower("vigor", "XYZ")
{
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (PreviousCard(play) is { } previous && previous.Rarity == play.Card.Rarity)
            await PowerCmd.Apply<XyzPower>(context, Owner, 1, Owner, play.Card);
    }

    private bool IsHighest(Creature? dealer, CardModel? card, CardPlay? play)
    {
        if (dealer != Owner || card == null || card.Rarity is < CardRarity.Basic or > CardRarity.Rare ||
            (card.Pile?.Type != PileType.Hand && (play == null || play.IsAutoPlay)))
            return false;
        return PileType.Hand.GetPile(card.Owner).Cards.All(item => item.Rarity > CardRarity.Rare || item.Rarity <= card.Rarity);
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? play) =>
        props.IsPoweredAttack() && IsHighest(dealer, cardSource, play) ? Amount : 0;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? play) =>
        props.IsPoweredAttack() && IsHighest(dealer, cardSource, play) ? 1 + Math.Min(1, 0.2m * Amount / 12m) : 1;
}

// 状态「灵摆」
public sealed class PendulumScalePower() : AuthorPower("vigor", "Pendulum")
{
    private int _left = 7;
    private int _right = 7;
    private CardModel? _leftCard;
    private CardModel? _rightCard;

    public override int DisplayAmount => (_right - _left) / 2;

    public override LocString Description
    {
        get
        {
            var description = base.Description;
            description.Add("Left", IsCanonical ? 6 : _left);
            description.Add("Right", IsCanonical ? 8 : _right);
            return description;
        }
    }

    // 二代的出牌钩子可能已把牌移出手牌，提前记住实际的左右端。
    private void RememberHand()
    {
        if (Owner.Player is not { } player)
            return;
        var hand = PileType.Hand.GetPile(player).Cards;
        _leftCard = hand.FirstOrDefault();
        _rightCard = hand.LastOrDefault();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _left = Math.Max(0, 7 - Amount);
        _right = Math.Min(13, 7 + Amount);
        RememberHand();
        return Task.CompletedTask;
    }

    public override Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature == Owner)
            RememberHand();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && amount > 0 && amount != Amount)
        {
            _left = Math.Max(0, _left - (int)amount);
            _right = Math.Min(13, _right + (int)amount);
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardDiscarded(PlayerChoiceContext context, CardModel card)
    {
        if (card.Owner.Creature == Owner)
            RememberHand();
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player.Creature != Owner)
            return Task.CompletedTask;
        if (play.Card == _leftCard)
            _left = Math.Max(0, _left - 1);
        if (play.Card == _rightCard)
            _right = Math.Min(13, _right + 1);
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player.Creature == Owner)
            RememberHand();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        var selection = new PendulumSelection(DisplayAmount);
        int eligible = PileType.Hand.GetPile(player).Cards.Count(selection.IsEligible);
        if (eligible == 0)
            return;

        var prompt = new LocString("static_hover_tips", "AWFUL_AUTHOR_PENDULUM.prompt");
        prompt.Add("Budget", selection.Budget);
        var chosen = (await CardSelectCmd.FromHand(context, player, new CardSelectorPrefs(prompt, 0, eligible),
            selection.IsEligible, this)).ToArray();
        // 联机和程序化选牌不经过本地按钮。先核对整组，再执行任何出牌。
        if (!selection.Fits(chosen))
            return;

        foreach (var card in chosen)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (card.Pile?.Type == PileType.Hand)
                await CardCmd.AutoPlay(context, card, null);
        }
    }
}

internal sealed class PendulumSelection(int budget)
{
    internal int Budget { get; } = budget;

    // 一代选牌预算使用 card.cost，计入升级后的基础费用，忽略当回合修正。
    private static int SelectionCost(CardModel card) => card.EnergyCost.CostsX || card.Keywords.Contains(CardKeyword.Unplayable)
        ? -1
        : card.EnergyCost.GetWithModifiers(CostModifiers.None);

    internal bool IsEligible(CardModel card) => SelectionCost(card) >= 0;

    internal bool Fits(IEnumerable<CardModel> cards)
    {
        int remaining = Budget;
        foreach (var card in cards)
        {
            int cost = SelectionCost(card);
            if (cost < 0 || cost > remaining)
                return false;
            remaining -= cost;
        }
        return true;
    }

    // 二代选牌接口只能限制张数。通过本次会话的过滤器识别灵摆，其他选牌不受影响。
    [HarmonyPatch(typeof(NPlayerHand), "RefreshSelectModeConfirmButton")]
    private static class ConfirmBudget
    {
        private static void Postfix(Func<CardModel, bool>? ____currentSelectionFilter,
            List<CardModel> ____selectedCards, NConfirmButton ____selectModeConfirmButton)
        {
            if (____currentSelectionFilter?.Target is PendulumSelection selection && !selection.Fits(____selectedCards))
                ____selectModeConfirmButton.Disable();
        }
    }
}
