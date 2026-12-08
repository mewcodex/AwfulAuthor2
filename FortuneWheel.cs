using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

internal static class FortuneWheel
{
    private delegate Task Outcome(PlayerChoiceContext context, HearthStone source);

    // 槽位按一代转盘的顺序登记，有同类效果的槽位也分别保留。
    private static readonly Outcome[] Outcomes =
    [
        Buff<AfterimagePower>, Buff<ArtifactPower>, Buff<WheelBattleHymnPower>, Buff<WheelBerserkPower>,
        Debuff<WheelBlockReturnPower>, Buff<BlurPower>, Buff<BufferPower>, Buff<WheelCollectPower>,
        Buff<CreativeAiPower>, Buff<DarkEmbracePower>, Buff<DemonFormPower>, Buff<DexterityPower>,
        Buff<WheelDevaPower>, Buff<WheelDevotionPower>, Buff<WheelDrawPower>, Buff<EchoFormPower>,
        Buff<WheelEvolvePower>, Buff<FeelNoPainPower>, Buff<WheelHeatsinkPower>, Buff<HelloWorldPower>,
        Buff<DraftBlockPower>, Buff<IntangiblePower>, Buff<JuggernautPower>, Buff<WheelMagnetismPower>,
        Buff<MayhemPower>, Buff<AuthorMetallicizePower>, Buff<NoxiousFumesPower>, Buff<WheelOmegaPower>,
        Buff<PanachePower>, Buff<PlatingPower>, Debuff<PoisonPower>, Buff<WheelRepairPower>, Buff<RegenPower>,
        Buff<WheelRetainPower>, Buff<RitualPower>, Buff<WheelSadisticPower>, Buff<StackedPower>, Buff<StackAgainPower>,
        Buff<StormPower>, Buff<StrengthPower>, (context, source) => Apply<StrengthPower>(context, source, -1, true),
        Buff<WheelStudyPower>, Buff<ThornsPower>, Buff<VigorPower>, Debuff<VulnerablePower>, Debuff<WeakPower>
    ];

    internal static async Task Spin(HearthStone source, PlayerChoiceContext context, int spins)
    {
        var rng = source.Owner.RunState.Rng.CombatCardSelection;
        var rolls = new Outcome[spins];
        for (int i = 0; i < rolls.Length; i++)
            rolls[i] = Outcomes[rng.NextInt(Outcomes.Length)];
        var owner = source.Owner.Creature;
        // 一代构建转盘时就提高回合开始时的抽牌数，即使这次转了零次。
        await PowerCmd.Apply<WheelDrawBonusPower>(context, owner, 1, owner, source, silent: true);
        foreach (var outcome in rolls)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            await outcome(context, source);
        }
    }

    private static Task Buff<T>(PlayerChoiceContext context, HearthStone source) where T : PowerModel =>
        Apply<T>(context, source, 1, false);

    private static Task Debuff<T>(PlayerChoiceContext context, HearthStone source) where T : PowerModel =>
        Apply<T>(context, source, 1, true);

    private static async Task Apply<T>(PlayerChoiceContext context, HearthStone source, int amount, bool enemy) where T : PowerModel
    {
        var player = source.Owner;
        var owner = player.Creature;
        var target = owner;
        if (enemy)
        {
            var enemies = owner.CombatState!.GetOpponentsOf(owner).Where(creature => creature.IsAlive).ToArray();
            if (enemies.Length == 0)
                return;
            target = enemies[player.RunState.Rng.CombatTargets.NextInt(enemies.Length)];
        }
        await PowerCmd.Apply<T>(context, target, amount, owner, source);
    }
}

public abstract class WheelPower(string icon = "vigor", string? original = null) : AuthorPower(icon, original)
{
    protected async Task Generate<T>(Player player, int count, PileType pile = PileType.Hand, bool upgrade = false) where T : CardModel
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;
        for (int i = 0; i < count; i++)
        {
            var card = Owner.CombatState!.CreateCard<T>(player);
            if (upgrade)
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            await CardPileCmd.AddGeneratedCardToCombat(card, pile, player,
                pile == PileType.Draw ? CardPilePosition.Random : CardPilePosition.Bottom);
        }
    }
}

// 状态「战歌」
public sealed class WheelBattleHymnPower() : WheelPower(original: "WheelBattleHymn")
{
    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player) =>
        player == Owner.Player ? Generate<WheelSmite>(player, Amount) : Task.CompletedTask;
}

// 状态「狂暴」
public sealed class WheelBerserkPower() : WheelPower("energy_next_turn", "WheelBerserk")
{
    public override Task AfterEnergyReset(Player player) =>
        player == Owner.Player ? PlayerCmd.GainEnergy(Amount, player) : Task.CompletedTask;
}

// 状态「当头棒喝」
public sealed class WheelBlockReturnPower() : WheelPower(original: "WheelBlockReturn")
{
    public override PowerType Type => PowerType.Debuff;

    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource) =>
        target == Owner && dealer?.Player != null && dealer != Owner && props.IsPoweredAttack()
            ? CreatureCmd.GainBlock(dealer, Amount, ValueProp.Unpowered, null) : Task.CompletedTask;
}

// 状态「收集」
public sealed class WheelCollectPower() : WheelPower("energy_next_turn", "WheelCollect")
{
    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player)
            return;
        await Generate<WheelMiracle>(player, 1, upgrade: true);
        await PowerCmd.Decrement(this);
    }
}

// 状态「天人形态」
public sealed class WheelDevaPower() : WheelPower("energy_next_turn", "WheelDeva")
{
    private int _nextEnergy;

    public override int DisplayAmount => _nextEnergy;

    public override LocString Description
    {
        get
        {
            var description = base.Description;
            description.Add("Gain", IsCanonical ? 1 : _nextEnergy);
            return description;
        }
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && amount > 0)
        {
            _nextEnergy++;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player)
            return;
        await PlayerCmd.GainEnergy(_nextEnergy, player);
        _nextEnergy += Amount;
        InvokeDisplayAmountChanged();
    }
}

// 状态「虔信」
public sealed class WheelDevotionPower() : WheelPower(original: "WheelDevotion")
{
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) =>
        player == Owner.Player ? MantraPower.Gain(context, player, Amount, null) : Task.CompletedTask;
}

// 状态「额外抽牌」
public sealed class WheelDrawPower() : WheelPower("dark_embrace")
{
    public override Task AfterRemoved(Creature oldOwner) => oldOwner.GetPower<WheelDrawBonusPower>() is { } bonus
        ? PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), bonus, -Amount, null, null, silent: true)
        : Task.CompletedTask;
}

// 「炉石描述」的隐藏额外抽牌状态。
public sealed class WheelDrawBonusPower() : WheelPower("dark_embrace")
{
    protected override bool IsVisibleInternal => false;
    public override bool ShouldPlayVfx => false;
    public override decimal ModifyHandDraw(Player player, decimal count) => player == Owner.Player ? count + Amount : count;
}

// 状态「进化」
public sealed class WheelEvolvePower() : WheelPower("dark_embrace", "WheelEvolve")
{
    public override Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw) =>
        card.Owner == Owner.Player && card.Type == CardType.Status && Owner.GetPower<NoDrawPower>() == null
            ? CardPileCmd.Draw(context, Amount, card.Owner) : Task.CompletedTask;
}

// 状态「散热片」
public sealed class WheelHeatsinkPower() : WheelPower("dark_embrace", "WheelHeatsink")
{
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) =>
        play.Player == Owner.Player && play.Card.Type == CardType.Power
            ? CardPileCmd.Draw(context, Amount, play.Player) : Task.CompletedTask;
}

// 状态「磁力」
public sealed class WheelMagnetismPower() : WheelPower(original: "WheelMagnetism")
{
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player)
            return;
        var pool = AuthorCard.CombatGenerationCandidates(player, ModelDb.CardPool<ColorlessCardPool>()).ToArray();
        var rng = player.RunState.Rng.CombatCardSelection;
        for (int i = 0; i < Amount && pool.Length > 0; i++)
        {
            var card = Owner.CombatState!.CreateCard(pool[rng.NextInt(pool.Length)], player);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }
    }
}

// 状态「终结」
public sealed class WheelOmegaPower() : WheelPower(original: "WheelOmega")
{
    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner)
            ? CreatureCmd.Damage(context, Owner.CombatState!.GetOpponentsOf(Owner), Amount, ValueProp.Unpowered, Owner)
            : Task.CompletedTask;
}

// 状态「自我修复」
public sealed class WheelRepairPower() : WheelPower(original: "WheelRepair")
{
    public override Task AfterCombatVictory(CombatRoom room) => Owner.IsAlive ? CreatureCmd.Heal(Owner, Amount) : Task.CompletedTask;
}

// 状态「保留手牌」
public sealed class WheelRetainPower() : WheelPower(original: "WheelRetain")
{
    public override async Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner) || Owner.Player is not { } player)
            return;
        var prompt = new LocString("powers", Id.Entry + ".selectionScreenPrompt");
        var selected = await CardSelectCmd.FromHand(context, player, new CardSelectorPrefs(prompt, 0, Amount),
            card => !card.ShouldRetainThisTurn, this);
        foreach (var card in selected)
            card.GiveSingleTurnRetain();
    }
}

// 状态「残虐」
public sealed class WheelSadisticPower() : WheelPower(original: "WheelSadistic")
{
    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource) =>
        applier == Owner && power.Owner != Owner && power.Type == PowerType.Debuff && amount != 0 && power is not TemporaryStrengthPower
            ? CreatureCmd.Damage(context, power.Owner, Amount, ValueProp.Unpowered, Owner) : Task.CompletedTask;
}

// 状态「研习」
public sealed class WheelStudyPower() : WheelPower("dark_embrace", "WheelStudy")
{
    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        participants.Contains(Owner) && Owner.Player is { } player ? Generate<WheelInsight>(player, Amount, PileType.Draw) : Task.CompletedTask;
}

public abstract class WheelCard(int cost, CardType type, TargetType target = TargetType.Self)
    : AuthorTokenCard(cost, type, target)
{
    protected override string ArtName => nameof(HearthStone);
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
}

// 卡牌「奇迹」
public sealed class WheelMiracle() : WheelCard(0, CardType.Skill)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Energy(DynamicVars.Energy.IntValue);
    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1);
}

// 卡牌「惩击」
public sealed class WheelSmite() : WheelCard(1, CardType.Attack, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4);
}

// 卡牌「洞见」
public sealed class WheelInsight() : WheelCard(0, CardType.Skill)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Draw(context, DynamicVars.Cards.IntValue);
    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
