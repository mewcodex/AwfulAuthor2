using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace AwfulAuthor2;

// 一代的恶意设计同时带有设计标签，能触发检查「设计」的效果。
[Flags]
public enum AuthorTheme { None = 0, Design = 1, Malice = Design | 2, Bug = 4 }

public abstract partial class AuthorCard(int cost, CardType type, CardRarity rarity, TargetType target = TargetType.Self,
    AuthorTheme theme = AuthorTheme.None)
    : ModCardTemplate(cost, type, rarity, target)
{
    internal AuthorTheme Theme => theme;
    public override bool GainsBlock => DynamicVars.ContainsKey("Block");
    public override bool CanBeGeneratedInCombat => Rarity != CardRarity.Token;

    protected Creature Self => Owner.Creature;
    protected int Fragments => Self.GetPowerAmount<FragmentPower>();
    protected IReadOnlyList<CardModel> Hand => PileType.Hand.GetPile(Owner).Cards;
    protected IReadOnlyList<CardModel> DrawPile => PileType.Draw.GetPile(Owner).Cards;
    protected IEnumerable<Creature> Enemies => CombatState!.GetOpponentsOf(Self).Where(enemy => enemy.IsAlive);
    protected bool UpgradeGeneratedMisfits => Owner.Deck.Cards.Any(card => card is WhereThereIs);

    protected async Task Hit(PlayerChoiceContext context, CardPlay play, int hits = 1,
        LegacyImpact impact = LegacyImpact.None, float impactVolume = 1f)
    {
        if (play.Target is not { IsAlive: true } target || hits < 1)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).WithHitCount(hits)
            .FromCard(this, play).Targeting(target).WithLegacyImpact(impact, impactVolume).Execute(context);
    }

    // 需要复用一代的伤害快照时，先计算加成，再交给二代处理伤害上限和格挡。
    protected decimal CalculateAttackDamage(Creature? target, decimal baseDamage, CardPlay play) =>
        Hook.ModifyDamage(Owner.RunState, CombatState, target, Self, baseDamage, ValueProp.Move, this, play,
            ModifyDamageHookType.Additive | ModifyDamageHookType.Multiplicative, CardPreviewMode.None, out _);

    protected Task<IEnumerable<DamageResult>> DealCalculatedDamage(PlayerChoiceContext context, CardPlay play,
        IEnumerable<Creature> targets, decimal damage) =>
        CreatureCmd.Damage(context, targets, damage, ValueProp.Move, Self, this, play, ModifyDamageHookType.Cap);

    protected Task ConsumeVigor() => PowerCmd.Remove(Self.GetPower<VigorPower>());

    protected Task<decimal> Block(CardPlay play) => CreatureCmd.GainBlock(Self, DynamicVars.Block, play);
    protected Task<IEnumerable<CardModel>> Draw(PlayerChoiceContext context, int count) => CardPileCmd.Draw(context, count, Owner);
    protected Task Energy(int amount) => PlayerCmd.GainEnergy(amount, Owner);
    protected Task<T?> Apply<T>(PlayerChoiceContext context, int amount, Creature? target = null) where T : PowerModel =>
        PowerCmd.Apply<T>(context, target ?? Self, amount, Self, this);

    protected async Task<bool> Spend(PlayerChoiceContext context, int amount)
    {
        var power = Self.GetPower<FragmentPower>();
        if (power == null || power.Amount < amount)
            return false;
        await PowerCmd.ModifyAmount(context, power, -amount, Self, this);
        return true;
    }

    protected async Task Generate<T>(int count, PileType pile = PileType.Hand,
        CardPilePosition position = CardPilePosition.Bottom, bool upgraded = false) where T : CardModel
    {
        for (int i = 0; i < count; i++)
        {
            var card = CombatState!.CreateCard<T>(Owner);
            if (upgraded && card.IsUpgradable)
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            await CardPileCmd.AddGeneratedCardToCombat(card, pile, Owner, position);
        }
    }

    protected Task<IEnumerable<CardModel>> SelectHand(PlayerChoiceContext context, int min, int max) =>
        CardSelectCmd.FromHand(context, Owner, new CardSelectorPrefs(SelectionScreenPrompt, min, max), null, this);

    protected CardModel? RandomCard(IEnumerable<CardModel> cards)
    {
        var candidates = cards as IReadOnlyList<CardModel> ?? cards.ToArray();
        return candidates.Count == 0 ? null : candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
    }

    // 一代从可用于战斗生成的正式牌池取牌，二代还要按当前局的解锁和联机条件过滤。
    internal static IEnumerable<CardModel> CombatGenerationCandidates(Player player, CardPoolModel pool)
    {
        var run = player.RunState;
        return CardFactory.FilterForCombat(pool.GetUnlockedCards(player.UnlockState, run.CardMultiplayerConstraint))
            .Where(card => (card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare) &&
                card.IsAllowedInRun(run));
    }

    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            if ((Theme & AuthorTheme.Malice) == AuthorTheme.Malice)
                yield return Guide("MALICE");
            else if ((Theme & AuthorTheme.Design) != 0)
                yield return Guide("DESIGN");
            if ((Theme & AuthorTheme.Bug) != 0)
                yield return Guide("BUG");
            foreach (var note in AuthorSettings.CardNotes(GetType().Name))
                yield return note;
        }
    }

    internal static IHoverTip Guide(string key) => new HoverTip(
        new LocString("static_hover_tips", $"AWFUL_AUTHOR_{key}.title"),
        AuthorSettings.OriginalTipText($"AWFUL_AUTHOR_{key}.description"));
}

// 注册到原生衍生牌池后，Token 稀有度由游戏归入图鉴「其它」。
public abstract class AuthorTokenCard(int cost, CardType type, TargetType target = TargetType.Self)
    : AuthorCard(cost, type, CardRarity.Token, target);

public abstract class FragmentCard(int cost, CardType type, CardRarity rarity, TargetType target = TargetType.Self,
    AuthorTheme theme = AuthorTheme.None) : AuthorCard(cost, type, rarity, target, theme)
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_FRAGMENT"));
}
