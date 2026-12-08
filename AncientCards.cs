using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace AwfulAuthor2;

public abstract class AncientPlaceholder() : AuthorCard(0, CardType.Skill, CardRarity.Ancient)
{
    private const string InspectPortrait = "res://images/packed/card_portraits/ancient_beta.png";
    public override string PortraitPath => "res://images/atlases/card_atlas.sprites/ancient_beta.tres";
    protected override string PortraitPngPath => InspectPortrait;
    public override bool CanBeGeneratedInCombat => false;

    protected override Task OnPlay(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
    protected override void OnUpgrade() { }
}

// 先古牌「先古占位一」
public sealed class AncientPlaceholderOne : AncientPlaceholder;
// 先古牌「先古占位二」
public sealed class AncientPlaceholderTwo : AncientPlaceholder;
