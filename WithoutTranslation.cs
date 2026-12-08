using System.Buffers.Binary;
using System.Globalization;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Networking.ManagedActions;

namespace AwfulAuthor2;

// 卡牌「Without Translation」
public sealed class WithoutTranslation() : AuthorCard(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, AuthorTheme.Bug)
{
    private const int MinRoll = 4;
    private const int MaxRoll = 19;
    private const int RollMessageSize = sizeof(uint) + sizeof(byte);

    private static readonly string[] SmallNumbers =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
    ];

    private static readonly string[] Tens = ["twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(0, ValueProp.Move)];
    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Hit(context, play);
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override void AddExtraArgsToDescription(LocString description)
    {
        // 一代在图鉴和弃牌堆写伤害范围，在手牌里才把当前伤害拼成英文。
        bool showDamage = Pile?.Type is PileType.Hand or PileType.Play;
        description.Add("ShowDamage", showDamage ? 1 : 0);
        description.Add("DamageWords", DamageWords((int)DynamicVars.Damage.PreviewValue));
    }

    private static string DamageWords(int amount)
    {
        if (amount < 0 || amount > 100)
            return amount.ToString(CultureInfo.InvariantCulture);
        if (amount < SmallNumbers.Length)
            return SmallNumbers[amount];
        if (amount == 100)
            return "one hundred";

        string tens = Tens[amount / 10 - 2];
        int units = amount % 10;
        return units == 0 ? tens : $"{tens}-{SmallNumbers[units]}";
    }

    private readonly record struct DamageRoll(uint CardIndex, byte Damage);

    private static readonly RitsuLibManagedNetActionDescriptor<DamageRoll> RollAction = new(
        Entry.ModId, "without_translation_damage", WriteRoll, ReadRoll, ApplyRoll, GameActionType.CombatPlayPhaseOnly);

    internal static void Register() => RitsuLibManagedNetActions.Register(RollAction);

    private static byte[] WriteRoll(DamageRoll roll)
    {
        // 现有联机消息是 4 字节小端卡牌索引和 1 字节伤害。
        byte[] bytes = new byte[RollMessageSize];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, roll.CardIndex);
        bytes[sizeof(uint)] = roll.Damage;
        return bytes;
    }

    private static DamageRoll ReadRoll(ReadOnlySpan<byte> bytes) => bytes.Length == RollMessageSize
        ? new(BinaryPrimitives.ReadUInt32LittleEndian(bytes), bytes[sizeof(uint)]) : default;

    private static Task ApplyRoll(RitsuLibManagedNetActionContext<DamageRoll> context)
    {
        var roll = context.Message;
        // 抵达时卡牌可能已离开手牌，因此在接收端重新核对归属和位置。
        if (roll.Damage is >= MinRoll and <= MaxRoll && NetCombatCardDb.Instance.TryGetCard(roll.CardIndex, out var model) &&
            model is WithoutTranslation card && card.Owner == context.Player && card.Pile?.Type == PileType.Hand)
            card.SetDamageRoll(roll.Damage);
        return Task.CompletedTask;
    }

    private void SetDamageRoll(int damage)
    {
        DynamicVars.Damage.BaseValue = damage;
        DynamicVars.RecalculateForUpgradeOrEnchant();
        if (LocalContext.IsMe(Owner))
            NCombatRoom.Instance?.Ui.Hand.GetCard(this)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
    }

    [HarmonyPatch]
    private static class RollOnTargeting
    {
        // 鼠标和手柄各有自己的瞄准入口，都在正式提交出牌前掷伤害。
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
        [
            AccessTools.DeclaredMethod(typeof(NMouseCardPlay), nameof(NMouseCardPlay.Start)),
            AccessTools.DeclaredMethod(typeof(NControllerCardPlay), nameof(NControllerCardPlay.Start))
        ];

        // 「Without Translation」在开始出牌时重掷伤害，并同步联机结果。
        private static void Prefix(NCardPlay __instance)
        {
            if (__instance.Holder.CardModel is not WithoutTranslation { Pile.Type: PileType.Hand } card)
                return;

            byte damage = (byte)Random.Shared.Next(MinRoll, MaxRoll + 1);
            var run = RunManager.Instance;
            if (run.IsSingleplayerOrFakeMultiplayer)
                card.SetDamageRoll(damage);
            else
                RitsuLibManagedNetActions.Request(run, RollAction,
                    new DamageRoll(NetCombatCard.FromModel(card).CombatCardIndex, damage));
        }
    }
}
