using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using System.Reflection;

namespace AwfulAuthor2;

// 卡牌「过度限制」的拒绝台词。鼠标和手柄都会把 CanPlay 的阻止来源传给对白解析。
[HarmonyPatch(typeof(CardModel), nameof(CardModel.CanPlay),
    [typeof(UnplayableReason), typeof(AbstractModel)], [ArgumentType.Out, ArgumentType.Out])]
internal static class OverlimitPlayBlock
{
    private static void Postfix(CardModel __instance, UnplayableReason reason, ref AbstractModel? preventer)
    {
        if (reason == UnplayableReason.BlockedByCardLogic && __instance is Overlimit)
            preventer = __instance;
    }
}

[HarmonyPatch]
internal static class OverlimitPlayDialogue
{
    // 0.114 的对白入口为内部类型。碎片是唯一阻止原因时才覆盖原生提示。
    private static MethodBase TargetMethod() => AccessTools.Method(
        "MegaCrit.Sts2.Core.Entities.Cards.UnplayableReasonExtensions:GetPlayerDialogueLine");

    private static void Postfix(UnplayableReason reason, AbstractModel? preventer, ref LocString? __result)
    {
        if (reason == UnplayableReason.BlockedByCardLogic && preventer is Overlimit card)
            __result = new LocString("cards", card.Id.Entry + ".notEnoughFragments");
    }
}

[HarmonyPatch]
internal static class CardPresentation
{
    private const string LabelName = "AwfulAuthorTheme";
    private const string TipTable = "static_hover_tips";
    private const int LabelFontSize = 16;
    private const int LabelOutlineSize = 6;
    private const float LabelHeight = 30f;
    private const float LabelCenterInset = 12f;

    // Reload 会复用展示节点，标题刷新也会独立发生，例如升级预览。
    private static IEnumerable<MethodBase> TargetMethods() =>
        [AccessTools.Method(typeof(NCard), "Reload"), AccessTools.Method(typeof(NCard), "UpdateTitleLabel")];

    private static void Postfix(NCard __instance)
    {
        if (!__instance.IsNodeReady())
            return;

        var title = __instance.GetNode<Label>("%TitleLabel");
        var label = title.GetNodeOrNull<Label>(LabelName);
        if (__instance.Visibility != ModelVisibility.Visible || __instance.Model is not AuthorCard { Theme: not AuthorTheme.None } card)
        {
            label?.Hide();
            return;
        }

        if (label == null)
        {
            label = new Label
            {
                Name = LabelName,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            label.AddThemeFontOverride("font", title.GetThemeFont("font"));
            label.AddThemeFontSizeOverride("font_size", LabelFontSize);
            label.AddThemeConstantOverride("outline_size", LabelOutlineSize);
            label.AddThemeColorOverride("font_color", StsColors.cream);
            label.AddThemeColorOverride("font_outline_color", StsColors.cardTitleOutlineCommon);
            title.AddChild(label);
            label.AnchorRight = 1f;
        }

        var frame = __instance.GetNode<Control>("%Frame");
        float center = frame.Position.Y + LabelCenterInset - title.Position.Y;
        label.OffsetTop = center - LabelHeight / 2;
        label.OffsetBottom = center + LabelHeight / 2;
        label.Text = GetThemeText(card.Theme);
        label.Show();
    }

    private static string GetThemeText(AuthorTheme theme)
    {
        var names = new List<string>(2);
        if ((theme & AuthorTheme.Bug) != 0)
            names.Add(Name("BUG"));
        if ((theme & AuthorTheme.Malice) == AuthorTheme.Malice)
            names.Add(Name("MALICE"));
        else if ((theme & AuthorTheme.Design) != 0)
            names.Add(Name("DESIGN"));
        return string.Join(",", names);
    }

    private static string Name(string key) => new LocString(TipTable, $"AWFUL_AUTHOR_{key}.title").GetFormattedText();
}

[HarmonyPatch(typeof(NHoverTipSet), "Init")]
internal static class AuthorNotePresentation
{
    private const string IconDirectory = TalentedAuthor.AssetRoot + "/art/icons/";
    // 这个 ID 前缀取自 0.114 中 HoverTip 对无标题 LocString 的 ID 格式。
    private const string FlavorTipIdPrefix = "LocString with Description=cards." + Entry.ModelEntryPrefix;
    private const string FlavorBackgroundPath = TalentedAuthor.AssetRoot + "/art/flavor_tip.tres";
    private static ShaderMaterial? _flavorBackground;

    private static void Postfix(IEnumerable<IHoverTip> hoverTips, VFlowContainer ____textHoverTipContainer)
    {
        // 沿用 NHoverTipSet.Init 的去重和文本筛选顺序，才能与生成的节点逐一对应。
        var textTips = IHoverTip.RemoveDupes(hoverTips).OfType<HoverTip>();
        foreach (var (content, tip) in textTips.Zip(____textHoverTipContainer.GetChildren()))
        {
            if (content.Title == null && content.Id.StartsWith(FlavorTipIdPrefix, StringComparison.Ordinal) &&
                content.Id.EndsWith(".flavor", StringComparison.Ordinal))
            {
                ApplyFlavorStyle(tip);
                continue;
            }

            if (content.Icon?.ResourcePath.StartsWith(IconDirectory, StringComparison.Ordinal) != true)
                continue;

            var title = tip.GetNode<Label>("%Title");
            var icon = tip.GetNode<TextureRect>("%Icon");
            var heading = icon.GetParent();
            if (heading == title.GetParent() && icon.GetIndex() > title.GetIndex())
                heading.MoveChild(icon, title.GetIndex());
        }
    }

    private static void ApplyFlavorStyle(Node tip)
    {
        var background = tip.GetNode<Control>("%Bg");
        background.Material = _flavorBackground ??= GD.Load<ShaderMaterial>(FlavorBackgroundPath);
        var text = tip.GetNode<RichTextLabel>("%Description");
        text.AddThemeColorOverride("default_color", Colors.Black);
        text.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.HoverTips), MethodType.Getter)]
internal static class AuthorCardHoverTips
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance is not AuthorCard)
            return;

        // 「文本错误」的误导只作用于提示，卡本身仍具有虚无和消耗。
        if (__instance is WrongDescription && !AuthorSettings.Enabled(nameof(WrongDescription)))
        {
            string ethereal = HoverTipFactory.FromKeyword(CardKeyword.Ethereal).Id;
            string exhaust = HoverTipFactory.FromKeyword(CardKeyword.Exhaust).Id;
            __result = __result.Where(tip => tip.Id != ethereal && tip.Id != exhaust);
        }

        // 风味文本在原版中排在关键词和备注之后，因此最后追加。
        string key = __instance.Id.Entry + ".flavor";
        if (LocString.Exists("cards", key))
            __result = __result.Append(new HoverTip(new LocString("cards", key)));
    }
}
