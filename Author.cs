using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Visuals.Definition;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace AwfulAuthor2;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    internal const string ModId = "AwfulAuthor2";
    internal const string ModelEntryPrefix = "AWFULAUTHOR2-";

    public static void Initialize()
    {
        var assembly = typeof(Entry).Assembly;
        new Harmony(ModId).PatchAll(assembly);
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);
        PermanentCardEdits.Register();
        WithoutTranslation.Register();
        OriginalAttackFeedback.Register();

        var content = RitsuLibFramework.GetContentRegistry(ModId);
        content.RegisterCharacter<TalentedAuthor>();
        content.RegisterSharedCardPool<AuthorTransformCards>();
        content.RegisterRelic<AuthorRelics, MasterPiece>();
        content.RegisterRelic<AuthorRelics, Puzzle>();
        Freeload.RegisterKeyword();
        foreach (var type in assembly.GetTypes().Where(type => !type.IsAbstract))
        {
            if (type.IsSubclassOf(typeof(AuthorCard)))
            {
                Type pool = type.IsSubclassOf(typeof(AuthorTokenCard)) ? typeof(TokenCardPool)
                    : type.IsSubclassOf(typeof(OriginalTransformCard)) ? typeof(AuthorTransformCards)
                    : typeof(AuthorCards);
                content.RegisterCard(pool, type);
            }
            else if (type.IsSubclassOf(typeof(AuthorPower)))
                content.RegisterPower(type);
        }
        RitsuLibFramework.RegisterArchaicToothTranscendenceMapping<PathDependence, AncientPlaceholderOne>();
        AuthorSettings.Register();
    }
}

[HarmonyPatch(typeof(ModContentRegistry), nameof(ModContentRegistry.TryGetFixedPublicEntry))]
internal static class AuthorModelEntries
{
    // RitsuLib 的公开 ID 配置会把连字符规范化为下划线。旧存档和本地化键需要保留 BaseLib 的写法。
    private static bool Prefix(Type modelType, ref string entry, ref bool __result)
    {
        if (modelType.Assembly != typeof(Entry).Assembly || !modelType.IsSubclassOf(typeof(AbstractModel)))
            return true;

        entry = Entry.ModelEntryPrefix + StringHelper.Slugify(modelType.Name);
        __result = true;
        return false;
    }
}

// 角色「天才作家」
public sealed class TalentedAuthor : ModCharacterTemplate<AuthorCards, AuthorRelics, AuthorPotions>
{
    internal const string AssetRoot = "res://AwfulAuthor2";
    private const string CombatPortraitPath = AssetRoot + "/art/character/combat.png";
    private const string CorpsePortraitPath = AssetRoot + "/art/character/corpse.png";
    private const float BodyScale = 1.13f;
    public override string PlaceholderCharacterId => "silent";
    public override bool RequiresEpochAndTimeline => false;
    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => 78;
    public override int StartingGold => 99;
    public override int BaseOrbSlotCount => 1;
    public override Color NameColor => new("f1dfb2");
    public override Color DialogueColor => new("4c4056");
    public override Color EnergyLabelOutlineColor => new("4c4056");
    public override Color MapDrawingColor => new("b294c4");
    public override float AttackAnimDelay => 0.15f;
    public override float CastAnimDelay => 0.25f;
    public override string CustomCharacterSelectBgPath => AssetRoot + "/scenes/selection.tscn";
    public override string CustomIconPath => AssetRoot + "/scenes/icon.tscn";
    public override string CustomMerchantAnimPath => AssetRoot + "/scenes/merchant.tscn";
    public override string CustomRestSiteAnimPath => AssetRoot + "/scenes/rest.tscn";
    public override string CustomIconTexturePath => AssetRoot + "/art/character/icon.png";
    public override string CustomIconOutlineTexturePath => CustomIconTexturePath;
    public override string CustomCharacterSelectIconPath => CustomIconTexturePath;
    public override string CustomCharacterSelectLockedIconPath => CustomIconTexturePath;
    public override string CustomMapMarkerPath => CustomIconTexturePath;

    protected override IEnumerable<CardModel> LocalStartingDeck =>
        Enumerable.Repeat<CardModel>(ModelDb.Card<Strika>(), 4)
            .Concat(Enumerable.Repeat<CardModel>(ModelDb.Card<AuthorDefend>(), 3))
            .Concat([ModelDb.Card<AmIBasic>(), ModelDb.Card<PathDependence>(), ModelDb.Card<NoCostDrawTwo>()]);

    protected override IEnumerable<RelicModel> LocalStartingRelics => [ModelDb.Relic<MasterPiece>(), ModelDb.Relic<Puzzle>()];

    public override List<string> GetArchitectAttackVfx() =>
        ["vfx/vfx_attack_blunt", "vfx/vfx_heavy_blunt", "vfx/vfx_attack_slash", "vfx/vfx_bloody_impact", "vfx/vfx_rock_shatter"];

    protected override NCreatureVisuals TryCreateCreatureVisuals()
    {
        var root = new NCreatureVisuals { Name = "TalentedAuthor" };
        var texture = GD.Load<Texture2D>(CombatPortraitPath);
        var body = new Sprite2D { Texture = texture, Scale = Vector2.One * BodyScale, Position = GroundedPosition(texture) };
        Add(root, "Visuals", body);
        Add(root, "FormVfx", new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        Add(root, "Bounds", new Control { OffsetLeft = -116, OffsetTop = -283, OffsetRight = 122, OffsetBottom = 0 });
        Add(root, "IntentPos", new Marker2D { Position = new Vector2(0, -302) });
        Add(root, "CenterPos", new Marker2D { Position = new Vector2(-22, -131) });
        // OrbPos 是整排充能球的圆弧挂点，单槽时球也会偏离这个坐标。
        Add(root, "OrbPos", new Marker2D { Position = new Vector2(-40, -292) });
        Add(root, "TalkPos", new Marker2D { Position = new Vector2(4, -277) });
        return root;
    }

    private static Vector2 GroundedPosition(Texture2D texture) => new(0f, -texture.GetHeight() * BodyScale / 2);

    // 用 RitsuLib 的标准死亡、复活触发器换图。两张立绘的高度不同，各自与脚下原点对齐。
    protected override ModAnimStateMachine SetupCustomCombatAnimationStateMachine(Node visualsRoot, CharacterModel character)
    {
        const string standing = "standing";
        const string down = "corpse";
        var cues = VisualCueSetBuilder.Create()
            .Single(standing, CombatPortraitPath, new VisualNodeStyle { Position = GroundedPosition(GD.Load<Texture2D>(CombatPortraitPath)) })
            .Single(down, CorpsePortraitPath, new VisualNodeStyle { Position = GroundedPosition(GD.Load<Texture2D>(CorpsePortraitPath)) })
            .Build();
        var builder = ModAnimStateMachineBuilder.Create();
        builder.AddState(standing, loop: true);
        var corpse = builder.AddState(down, loop: true);
        if (visualsRoot.GetParent() is NCreature { Entity.IsDead: true })
            corpse.AsInitial();
        return builder.AddAnyState("Dead", down).AddAnyState("Revive", standing)
            .BuildForVisualsRoot(visualsRoot, character, cues);
    }

    private static void Add(NCreatureVisuals root, string name, Node child)
    {
        child.Name = name;
        root.AddChild(child);
        child.Owner = root;
        child.UniqueNameInOwner = true;
    }
}

// 作家主牌池和共用的卡面、费用图标。
public class AuthorCards : TypeListCardPoolModel
{
    public override string Title => "AwfulAuthor2";
    public override string EnergyColorName => "AwfulAuthor2";
    public override Color DeckEntryCardColor => new("e4d6cb");
    public override bool IsColorless => false;
    public override string BigEnergyIconPath => TalentedAuthor.AssetRoot + "/art/character/energy.png";
    public override string TextEnergyIconPath => TalentedAuthor.AssetRoot + "/art/character/energy_text.png";
}

// 「原版套皮」的替代牌单独注册，保留作家的卡面样式。
public sealed class AuthorTransformCards : AuthorCards
{
    public override string Title => "AwfulAuthorTransforms";
}

// 作家的起始遗物池。
public sealed class AuthorRelics : TypeListRelicPoolModel
{
    public override string EnergyColorName => "AwfulAuthor2";
}

// RitsuLib 角色模板要求的药水池，作家当前无专属药水。
public sealed class AuthorPotions : TypeListPotionPoolModel
{
    public override string EnergyColorName => "AwfulAuthor2";
}
