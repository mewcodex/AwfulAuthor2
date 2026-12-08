using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace AwfulAuthor2;

public abstract partial class AuthorCard
{
    private const string CardArt = TalentedAuthor.AssetRoot + "/art/cards/";
    private const string Frames = TalentedAuthor.AssetRoot + "/art/frames/";
    private static readonly Dictionary<CardType, ShaderMaterial> FrameMaterials = [];

    protected virtual string ArtName => this switch
    {
        AuthorDefend => "Defend",
        Testcard => "Strika",
        WhoNeedHp => "WhoNeedHP",
        _ => GetType().Name
    };

    public override string PortraitPath => CardArt + ArtName + ".png";
    public override string BetaPortraitPath => PortraitPath;
    // 用原生的两级卡图路径。RitsuLib 的 CustomPortraitPath 会同时覆盖详情页高清图。
    public override string? CustomPortraitPath => null;
    protected override string PortraitPngPath => CardArt + ArtName + "_p.png";

    private string? FrameName => VisualCardPool is AuthorCards && Rarity != CardRarity.Ancient ? Type switch
    {
        CardType.Attack => "attack",
        CardType.Skill => "skill",
        CardType.Power => "power",
        _ => null
    } : null;

    public override string? CustomFramePath => FrameName is { } name ? Frames + name + ".png" : null;

    public override Material? CustomFrameMaterial
    {
        get
        {
            if (FrameName is not { } name)
                return null;
            if (FrameMaterials.TryGetValue(Type, out var material))
                return material;

            // CardModel.Frame 可能已被 RitsuLib 替换，纸纹遮罩要直接采样原版卡框图集。
            var nativeFrame = GD.Load<AtlasTexture>($"res://images/atlases/ui_atlas.sprites/card/card_frame_{name}_s.tres");
            var atlasSize = nativeFrame.Atlas.GetSize();
            var position = nativeFrame.Region.Position / atlasSize;
            var size = nativeFrame.Region.Size / atlasSize;
            material = new ShaderMaterial { Shader = GD.Load<Shader>(Frames + "paper.gdshader") };
            material.SetShaderParameter("native_frame_atlas", nativeFrame.Atlas);
            material.SetShaderParameter("native_frame_region", new Vector4(position.X, position.Y, size.X, size.Y));
            material.SetShaderParameter("paper_size", GD.Load<Texture2D>(Frames + name + ".png").GetSize());
            FrameMaterials.Add(Type, material);
            return material;
        }
    }

    // 「无法兼容」指向不存在的 GunMu；普通卡面和详情页都经由这个取图入口留空。
    [HarmonyPatch(typeof(CardModel), nameof(CardModel.Portrait), MethodType.Getter)]
    private static class MissingPortrait
    {
        private static bool Prefix(CardModel __instance, ref Texture2D? __result)
        {
            if (__instance is not Incompatible { HasBrokenPortrait: true })
                return true;

            __result = null;
            return false;
        }
    }
}
