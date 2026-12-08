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
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace AwfulAuthor2;

// 卡牌「未来战士」
public sealed class FightForFuture() : AuthorCard(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(0, ValueProp.Move), new DynamicVar("PerCard", 8)];
    private int Copies => PileType.Deck.GetPile(Owner).Cards.Count(card => card is FightForFuture or Nameless);
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = card == this ? Math.Max(0, originalCost - Copies) : originalCost;
        return modifiedCost != originalCost;
    }
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? source, CardPlay? play) =>
        source == this && dealer != null && props.IsPoweredAttack() ? Copies * DynamicVars["PerCard"].BaseValue : 0;
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => DynamicVars["PerCard"].UpgradeValueBy(3);
}

// 卡牌「无法兼容」
public sealed class Incompatible() : AuthorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    private Rng? _portraitRng;

    internal bool HasBrokenPortrait { get; private set; }
    protected override string ArtName => HasBrokenPortrait ? "GunMu" : base.ArtName;
    public override IEnumerable<string> AllPortraitPaths => HasBrokenPortrait ? [] : base.AllPortraitPaths;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3, ValueProp.Move)];
    internal static int LoadedMods => ModManager.Mods.Count(mod => mod.state == ModLoadState.Loaded);

    protected override void AddExtraArgsToDescription(LocString description) => description.Add("LoadedMods", LoadedMods);

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        // 缺图用独立随机序列，避免视觉彩蛋改变后续战斗随机结果。
        _portraitRng = new Rng(Owner, Id, (ulong)CombatManager.Instance.History.CardPlaysStarted.Count());
        try
        {
            await Hit(context, play, Math.Max(1, LoadedMods));
        }
        finally
        {
            _portraitRng = null;
        }
    }

    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (cardSource == this && dealer == Self && _portraitRng is { } rng && RollMissingPortrait(rng) && !HasBrokenPortrait)
        {
            HasBrokenPortrait = true;
            if (NCard.FindOnTable(this) is { } view)
                view.UpdateVisuals(view.DisplayingPile, CardPreviewMode.Normal);
        }

        return Task.CompletedTask;
    }

    private static bool RollMissingPortrait(Rng rng) => rng.NextInt(100) == 0;
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

// 卡牌「乱填稀有度」
public sealed class RandomRarity() : AuthorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.None)
{
    [SavedProperty]
    public int RolledRarity { get; set; }

    public override CardRarity Rarity => RolledRarity == 0 ? base.Rarity : (CardRarity)RolledRarity;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3, ValueProp.Move), new DynamicVar("PerCard", 3)];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? source, CardPlay? play)
    {
        if (source != this || dealer == null || !props.IsPoweredAttack())
            return 0;
        var activePiles = Hand.Concat(DrawPile).Concat(PileType.Discard.GetPile(Owner).Cards);
        // 一代算伤害时本牌还在手里，二代已进入出牌区，因此补回本牌。
        int count = activePiles.Count(card => card.Rarity == Rarity) + (Pile?.Type == PileType.Play ? 1 : 0);
        return count * DynamicVars["PerCard"].BaseValue;
    }
    // 一代 SMASH 同样走 FlashAtkImgEffect 的默认轻斜斩。
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play, impact: LegacyImpact.DiagonalSlash);

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1);
        DynamicVars["PerCard"].UpgradeValueBy(1);
    }
}

// 卡牌「炉石描述」
public sealed class HearthStone() : AuthorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Design)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => base.AdditionalHoverTips.Append(Guide("KEYWORD_WHEEL"));

    internal int CountSpins(CardPlay? current = null) => CombatManager.Instance.History.CardPlaysStarted.Count(entry =>
        entry.HappenedThisTurn(CombatState) && entry.CardPlay.Player == Owner && entry.CardPlay != current);

    protected override void AddExtraArgsToDescription(LocString description)
    {
        bool preview = Pile?.Type is PileType.Hand or PileType.Play;
        description.Add("ShowSpins", preview ? 1 : 0);
        description.Add("Spins", preview ? CountSpins() : 0);
    }

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) =>
        FortuneWheel.Spin(this, context, CountSpins(play));

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 卡牌「原版套皮」
public sealed class Original() : AuthorCard(-1, CardType.Skill, CardRarity.Common, TargetType.Self, AuthorTheme.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext context, ICombatState combatState)
    {
        if (player != Owner || combatState.RoundNumber != 1 || Pile?.Type != PileType.Draw)
            return;
        await CardCmd.Transform(this, CreateReplacement(combatState.CreateCard, Owner.RunState.Rng.CombatCardSelection), CardPreviewStyle.None);
    }

    public override async Task AfterCardChangedPilesLate(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && Pile?.Type == PileType.Hand && CombatState is { } combat)
            await CardCmd.Transform(this, CreateReplacement(combat.CreateCard, Owner.RunState.Rng.CombatCardSelection), CardPreviewStyle.None);
    }

    internal CardModel CreateReplacement(Func<CardModel, Player, CardModel> create, MegaCrit.Sts2.Core.Random.Rng rng)
    {
        CardModel canonical = rng.NextInt(6) switch
        {
            0 => ModelDb.Card<IronWave>(),
            1 => ModelDb.Card<OriginalHeavyBlade>(),
            2 => ModelDb.Card<PommelStrike>(),
            3 => ModelDb.Card<ShrugItOff>(),
            4 => ModelDb.Card<Skim>(),
            _ => ModelDb.Card<OriginalRecycle>()
        };
        var replacement = create(canonical, Owner);
        if (IsUpgraded)
            CardCmd.Upgrade(replacement, CardPreviewStyle.None);
        return replacement;
    }

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
    protected override void OnUpgrade() { }
}

public abstract class OriginalTransformCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : AuthorCard(cost, type, rarity, target)
{
    public override bool CanBeGeneratedInCombat => false;
}

// 卡牌「重刃」
public sealed class OriginalHeavyBlade() : OriginalTransformCard(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    public override CardPoolModel Pool => ModelDb.CardPool<IroncladCardPool>();
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14, ValueProp.Move), new DynamicVar("StrengthMultiplier", 3)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    // 原生力量会加一次，这里只补重刃额外的倍率，避免改动全局力量。
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? source, CardPlay? play) =>
        source == this && dealer == Self && props.IsPoweredAttack()
            ? Self.GetPowerAmount<StrengthPower>() * (DynamicVars["StrengthMultiplier"].BaseValue - 1) : 0;

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is { IsAlive: true } target)
            LegacyCombatFx.VerticalImpact(target);
        return Hit(context, play, impact: LegacyImpact.HeavyBlunt, impactVolume: 0.7f);
    }
    protected override void OnUpgrade() => DynamicVars["StrengthMultiplier"].UpgradeValueBy(2);
}

// 卡牌「回收」
public sealed class OriginalRecycle() : OriginalTransformCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override CardPoolModel Pool => ModelDb.CardPool<DefectCardPool>();
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [EnergyHoverTip, HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var selected = Hand switch
        {
            [] => null,
            [var only] => only,
            _ => (await SelectHand(context, 1, 1)).SingleOrDefault()
        };
        if (selected == null)
            return;

        // 消耗可能触发改费或能量变化，先读取该牌此刻实际要支付的能量。
        int energy = selected.EnergyCost.GetAmountToSpend();
        await CardCmd.Exhaust(context, selected);
        if (energy > 0)
            await Energy(energy);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 卡牌「描述解密」
public sealed class PuzzleGame() : FragmentCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.None)
{
    internal static IReadOnlyList<string> IconNames { get; } = ["Attack", "Fragment", "Aoe", "Double", "Nest"];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11, ValueProp.Move), new DynamicVar("PerLevel", 3)];
    private int Level => CombatState == null ? 0 : Math.Min(3, Fragments / DynamicVars["PerLevel"].IntValue);
    public override TargetType TargetType => Level > 0 ? TargetType.AllEnemies : base.TargetType;

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        foreach (string icon in IconNames)
            description.Add(icon + "Icon", $"[img=20]{AuthorSettings.Icon(icon)}[/img]");
    }

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        int level = Level;
        if (level == 0)
        {
            await Hit(context, play, impact: LegacyImpact.VerticalSlash);
            return;
        }

        // 一代群攻在首击前按每名敌人预计算伤害，第二击复用同一组数值。
        var damageByEnemy = Enemies
            .Select(enemy => (Enemy: enemy, Damage: (int)CalculateAttackDamage(enemy, DynamicVars.Damage.BaseValue, play)))
            .ToArray();
        await ConsumeVigor();
        for (int hit = 0; hit < Math.Min(level, 2); hit++)
        {
            if (!damageByEnemy.Any(item => item.Enemy.IsAlive))
                break;
            LegacyCombatFx.Cleave(Self, CombatState!);
            await Cmd.CustomScaledWait(0.05f, 0.1f);
            foreach (var (enemy, damage) in damageByEnemy)
                if (enemy.IsAlive)
                    await DealCalculatedDamage(context, play, [enemy], damage);
        }
        if (!CombatManager.Instance.IsOverOrEnding)
        {
            if (level == 3)
                await Energy(1);
            await Spend(context, level * DynamicVars["PerLevel"].IntValue);
        }
    }
    protected override void OnUpgrade() => DynamicVars["PerLevel"].UpgradeValueBy(-1);
}

// 卡牌「苛刻条件」
public sealed class TooHard() : AuthorCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy, AuthorTheme.Malice)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EqualBlockDamageVar(), new DynamicVar("Multiplier", 3)];
    private bool HasEqualHealthAndBlock => Self.CurrentHp == Self.Block;
    protected override bool ShouldGlowGoldInternal => CombatState != null && HasEqualHealthAndBlock;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        bool exact = HasEqualHealthAndBlock;
        int bonus = DynamicVars["Multiplier"].IntValue;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue * (exact ? bonus : 1)).FromCard(this, play).Targeting(target).Execute(context);
        if (exact && target.IsAlive)
        {
            await Apply<VulnerablePower>(context, bonus, target);
            await Apply<WeakPower>(context, bonus, target);
        }
    }
    protected override void OnUpgrade() => DynamicVars["Multiplier"].UpgradeValueBy(2);

    private sealed class EqualBlockDamageVar() : DamageVar(12, ValueProp.Move)
    {
        public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
        {
            bool exact = runGlobalHooks && ((TooHard)card).HasEqualHealthAndBlock;
            base.UpdateCardPreview(card, previewMode, target, runGlobalHooks && !exact);
            if (!exact)
                return;
            // 使用乘过倍率的基础伤害走原生预览，保留基础值和附魔基准。
            var multiplied = new DamageVar(BaseValue * card.DynamicVars["Multiplier"].BaseValue, Props);
            multiplied.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
            PreviewValue = multiplied.PreviewValue;
        }
    }
}

// 卡牌「不再更新」
public sealed class NeverUpdate() : AuthorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(3, ValueProp.Move)];
    private int? _fixedDamage;

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        // 锁定的是首次打出时的结算伤害，包括当时的力量和目标易伤。
        _fixedDamage ??= (int)CalculateAttackDamage(target, DynamicVars.Damage.BaseValue, play);
        DynamicVars.Damage.BaseValue = _fixedDamage.Value;
        await ConsumeVigor();
        for (int hit = 0; hit < 3 && target.IsAlive; hit++)
            await DealCalculatedDamage(context, play, [target], _fixedDamage.Value);
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1);
}

// 卡牌「见者有份」
public sealed class MoreTarget() : AuthorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self, AuthorTheme.Bug)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move), new DynamicVar("Times", 2)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await Block(play);
        for (int iteration = 0; iteration < DynamicVars["Times"].IntValue; iteration++)
        {
            foreach (var creature in Enemies.Prepend(Self).ToArray())
            {
                var side = creature.Side;
                Creature[] participant = [creature];
                foreach (var power in creature.Powers.ToArray())
                {
                    // 二代把回合结束拆成多个阶段，前一阶段可能移除当前能力。
                    if (!creature.IsAlive || !creature.Powers.Contains(power))
                        continue;
                    if (power is PoisonPower poison)
                        await poison.Trigger();
                    if (creature.Powers.Contains(power))
                        await power.BeforeSideTurnEndEarly(context, side, participant);
                    if (creature.Powers.Contains(power))
                        await power.BeforeSideTurnEnd(context, side, participant);
                    if (creature.Powers.Contains(power))
                        await power.AfterSideTurnEnd(context, side, participant);
                    if (creature.Powers.Contains(power))
                        await power.AfterSideTurnEndLate(context, side, participant);
                }
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4);
        DynamicVars["Times"].UpgradeValueBy(1);
    }
}

// 卡牌「效果堆砌」
public sealed class TonsOfEffect() : AuthorCard(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.None)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8, ValueProp.Move), new DynamicVar("Bonus", 1)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Target is not { } target)
            return;
        var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(target)
            .WithLegacyImpact(LegacyImpact.HeavyBlunt);
        await attack.Execute(context);
        int unblocked = attack.Results.SelectMany(group => group).Sum(result => result.UnblockedDamage);
        LegacyCombatFx.Wallop(target, unblocked);
        if (Self.Block > unblocked && target.IsAlive)
            await Apply<PoisonPower>(context, unblocked, target);
        else
            await CreatureCmd.GainBlock(Self, unblocked, ValueProp.Unpowered, null);
        // 后半段读取前半段结算后的中毒和格挡，新产生的层数也计入。
        int poison = target.GetPowerAmount<PoisonPower>();
        if (poison > 0)
        {
            await PowerCmd.Remove(target.GetPower<PoisonPower>());
            await CreatureCmd.Heal(Self, poison);
        }
        int block = Self.Block;
        if (block > 0)
        {
            await CreatureCmd.LoseBlock(context, Self, block, Self);
            if (target.IsAlive)
                await CreatureCmd.Damage(context, target, block, ValueProp.Unblockable | ValueProp.Unpowered, this, play);
        }
        int bonus = DynamicVars["Bonus"].IntValue;
        if (poison > 0 && block > 0)
        {
            await Apply<StrengthPower>(context, bonus);
            await Apply<DexterityPower>(context, bonus);
        }
        else if (poison == 0 && block == 0)
            await Apply<BufferPower>(context, bonus);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4);
        DynamicVars["Bonus"].UpgradeValueBy(1);
    }
}
