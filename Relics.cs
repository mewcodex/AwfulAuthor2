using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace AwfulAuthor2;

public abstract class AuthorRelic(string icon) : ModRelicTemplate
{
    public override RelicRarity Rarity => RelicRarity.Starter;
    public override string CustomIconPath => $"{TalentedAuthor.AssetRoot}/art/relics/{icon}.png";
    public override string CustomIconOutlinePath => $"{TalentedAuthor.AssetRoot}/art/relics/outline/{icon}.png";
    public override string CustomBigIconPath => $"{TalentedAuthor.AssetRoot}/art/relics/large/{icon}.png";
}

// 遗物「杰作」
public sealed class MasterPiece() : AuthorRelic("MasterPiece")
{
    private const int UsesPerTurn = 2;
    private int _remaining = UsesPerTurn;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _remaining;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [AuthorCard.Guide("DESIGN"), AuthorCard.Guide("MALICE")];

    public override Task BeforeCombatStart()
    {
        _remaining = UsesPerTurn;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player) =>
        player == Owner ? BeforeCombatStart() : Task.CompletedTask;

    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Player != Owner || IsMelted || _remaining == 0 || play.Card is not AuthorCard card ||
            (card.Theme & AuthorTheme.Design) == 0)
            return;

        _remaining--;
        InvokeDisplayAmountChanged();
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, 3, ValueProp.Unpowered, null);
        if ((card.Theme & AuthorTheme.Malice) == AuthorTheme.Malice && card.IsUpgradable)
            CardCmd.Upgrade(card, CardPreviewStyle.None);
    }
}

// 遗物「拼图」
public sealed class Puzzle() : AuthorRelic("Puzzle")
{
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [AuthorCard.Guide("KEYWORD_FRAGMENT")];

    public override async Task AfterCardExhausted(PlayerChoiceContext context, MegaCrit.Sts2.Core.Models.CardModel card, bool ethereal)
    {
        if (card.Owner != Owner || IsMelted)
            return;
        Flash();
        await PowerCmd.Apply<FragmentPower>(context, Owner.Creature, card.Rarity switch
        {
            CardRarity.Rare => 3,
            CardRarity.Uncommon => 2,
            _ => 1
        }, Owner.Creature, card);
    }
}
