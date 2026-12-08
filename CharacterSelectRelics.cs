using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;

namespace AwfulAuthor2;

// 0.114 的选人页只填第一条遗物。复制原有条目，让两条共用原版的布局和字体。
[HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter))]
internal static class CharacterSelectRelics
{
    private const string SecondRowName = "AwfulAuthorSecondRelic";

    private static void Postfix(NCharacterSelectScreen __instance, NCharacterSelectButton charSelectButton)
    {
        var panel = __instance.GetNode<Control>("InfoPanel");
        var rows = panel.GetNode<VBoxContainer>("VBoxContainer");
        var secondRow = rows.GetNodeOrNull<Control>(SecondRowName);
        bool showSecondRelic = charSelectButton is { Character: TalentedAuthor, IsLocked: false, IsRandom: false };

        if (showSecondRelic && secondRow == null)
        {
            var relics = charSelectButton.Character.StartingRelics;
            secondRow = AddSecondRelicRow(rows, relics[0], relics[1]);
        }

        if (secondRow == null || secondRow.Visible == showSecondRelic)
            return;

        // 原生背景高度固定。切换时增减一行，保留底边留白与九宫格边角。
        var background = panel.GetNode<NinePatchRect>("NinePatchRect");
        float rowHeight = secondRow.GetCombinedMinimumSize().Y;
        background.OffsetBottom += showSecondRelic ? rowHeight : -rowHeight;
        secondRow.Visible = showSecondRelic;

        if (!showSecondRelic)
        {
            NHoverTipSet.Remove(rows.GetNode<TextureRect>("Relic/Icon"));
            NHoverTipSet.Remove(secondRow.GetNode<TextureRect>("Icon"));
        }
    }

    private static Control AddSecondRelicRow(VBoxContainer rows, RelicModel firstRelic, RelicModel secondRelic)
    {
        var firstRow = rows.GetNode<Control>("Relic");
        var secondRow = (Control)firstRow.Duplicate((int)Node.DuplicateFlags.Scripts);
        secondRow.Name = SecondRowName;
        secondRow.Hide();
        rows.AddChild(secondRow);
        rows.MoveChild(secondRow, firstRow.GetIndex() + 1);

        secondRow.GetNode<MegaRichTextLabel>("Name/RichTextLabel").Text = secondRelic.Title.GetFormattedText();
        secondRow.GetNode<MegaRichTextLabel>("Description").Text = secondRelic.DynamicDescription.GetFormattedText();
        var secondIcon = secondRow.GetNode<TextureRect>("Icon");
        secondIcon.Texture = secondRelic.Icon;
        secondIcon.GetNode<TextureRect>("Outline").Texture = secondRelic.IconOutline;
        AddHoverTip(secondIcon, secondRelic, secondRow);
        AddHoverTip(firstRow.GetNode<TextureRect>("Icon"), firstRelic, secondRow);
        return secondRow;
    }

    private static void AddHoverTip(TextureRect icon, RelicModel relic, Control secondRow)
    {
        icon.MouseFilter = Control.MouseFilterEnum.Pass;
        icon.MouseEntered += () =>
        {
            if (secondRow.IsVisibleInTree())
                NHoverTipSet.CreateAndShow(icon, relic.HoverTips);
        };
        icon.MouseExited += () => NHoverTipSet.Remove(icon);
    }
}
