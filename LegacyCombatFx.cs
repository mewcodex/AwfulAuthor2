using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace AwfulAuthor2;

public enum LegacyImpact { None, VerticalSlash, HorizontalSlash, DiagonalSlash, HeavySlash, HeavyBlunt, Fire }

internal static class LegacyCombatFx
{
    private const string Art = TalentedAuthor.AssetRoot + "/art/effects/";
    private const string Audio = TalentedAuthor.AssetRoot + "/audio/effects/";
    private const float WeightyLandingTime = 0.8f;
    private const float WeightyFastLandingTime = 0.4f;
    private const float ScreenMargin = 28f;
    private const float HudHeightRatio = 0.12f;
    internal static readonly CanvasItemMaterial Additive = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    internal static AttackCommand WithLegacyImpact(this AttackCommand attack, LegacyImpact impact, float volume = 1f) =>
        impact == LegacyImpact.None ? attack : attack.WithHitVfxNode(target =>
            target.GetVfxContainer() is { } layer ? CreateImpact(target, layer, impact, volume) : null);

    private static Node2D? CreateImpact(Creature target, Control layer, LegacyImpact impact, float volume)
    {
        if (target.GetCreatureNode() is not { } creature)
            return null;
        var (texture, sound) = impact switch
        {
            LegacyImpact.VerticalSlash => ("slash_vertical", "fast_slash"),
            LegacyImpact.HorizontalSlash => ("slash_horizontal", "fast_slash"),
            LegacyImpact.DiagonalSlash => ("slash_light", "fast_slash"),
            LegacyImpact.HeavySlash => ("slash_heavy", "heavy_slash"),
            LegacyImpact.HeavyBlunt => ("blunt_heavy", "heavy_blunt"),
            LegacyImpact.Fire => ("fire", "fire"),
            _ => throw new ArgumentOutOfRangeException(nameof(impact))
        };
        var effect = CreateEffect(layer, "Author" + impact, creature.VfxSpawnPosition);
        var flash = Sprite(texture);
        if (impact == LegacyImpact.HeavyBlunt)
            flash.Rotation = GD.Randf() * Mathf.Tau;
        effect.AddChild(flash);
        var duration = AddSound(effect, sound, volume: volume);
        Sprite2D? glow = null;
        // 一代火焰命中时还有短暂红色受击色。叠一层加色光，避免覆盖二代的角色状态色。
        if (impact == LegacyImpact.Fire)
        {
            glow = Sprite(texture, new Color(1f, 0.15f, 0.08f, 0.28f), additive: true);
            glow.Scale *= 1.15f;
            effect.AddChild(glow);
        }
        effect.Ready += () =>
        {
            if (glow != null)
                effect.CreateTween().TweenProperty(glow, "modulate:a", 0f, 0.25);
            var fade = effect.CreateTween();
            fade.TweenProperty(flash, "modulate:a", 0f, 0.3).SetDelay(0.3);
            if (duration > 0.6)
                fade.TweenInterval(duration - 0.6);
            fade.TweenCallback(Callable.From(effect.QueueFree));
        };
        return effect;
    }

    // 「喜欢针对」的火焰走直接伤害，不能为它另外创建会触发攻击钩子的命令。
    internal static void PlayImpact(Creature target, LegacyImpact impact)
    {
        if (target.GetVfxContainer() is { } layer && CreateImpact(target, layer, impact, 1f) is { } effect)
            layer.AddChild(effect);
    }

    // 「描述解密」每一轮群攻只播放一道横跨敌面的斩痕，原版没有独立音效。
    internal static void Cleave(Creature attacker, ICombatState combat)
    {
        var targets = attacker.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player;
        if (attacker.GetVfxContainer() is not { } layer || VfxCmd.GetSideCenter(targets, combat) is not { } center)
            return;
        var toLocal = layer.GetGlobalTransform().AffineInverse();
        var opponents = combat.GetCreaturesOnSide(targets).Where(enemy => enemy.IsHittable)
            .Select(enemy => enemy.GetCreatureNode()).OfType<NCreature>()
            .Select(enemy => toLocal * enemy.Visuals.Bounds.GetGlobalRect()).ToArray();
        if (opponents.Length == 0)
            return;

        var slash = Sprite("cleave");
        var viewport = VisibleRect(layer);
        var position = toLocal * center;
        var angle = (float)GD.RandRange(-1.0, 5.0);
        var textureSize = slash.Texture.GetSize();
        float projectedWidth = textureSize.X + Mathf.Abs(Mathf.Sin(Mathf.DegToRad(angle))) * textureSize.Y;
        float formationWidth = opponents.Max(bounds => bounds.End.X) - opponents.Min(bounds => bounds.Position.X);
        const float travel = 45f;
        // 把增长和右移的最大范围都计入，保证边缘的敌人仍能看到完整斩痕。
        float endScale = (formationWidth + 300f) / textureSize.X;
        endScale = Math.Min(endScale, (viewport.Size.X - 2 * ScreenMargin - travel) / projectedWidth);
        float extent = projectedWidth * endScale / 2f;
        position.X = Mathf.Clamp(position.X, viewport.Position.X + ScreenMargin + extent,
            viewport.End.X - ScreenMargin - extent - travel);
        var effect = new Node2D { Name = "AuthorCleave", Position = position };
        effect.AddChild(slash);
        effect.AddChild(Sprite("cleave", additive: true));
        effect.RotationDegrees = angle;
        var finalScale = new Vector2(endScale, Math.Min(endScale, 1.35f));
        effect.Scale = finalScale * (1.2f / 1.35f);
        effect.Modulate = new Color(1, 1, 1, 0);
        layer.AddChild(effect);
        double delay = GD.RandRange(0.0, 0.2);
        var move = effect.CreateTween().SetParallel();
        move.TweenProperty(effect, "position:x", effect.Position.X + travel, 0.45).SetDelay(delay);
        move.TweenProperty(effect, "scale", finalScale, 0.45).SetDelay(delay);
        var fade = effect.CreateTween();
        fade.TweenProperty(effect, "modulate:a", 1f, 0.05).SetDelay(delay);
        fade.TweenProperty(effect, "modulate:a", 0f, 0.4).SetEase(Tween.EaseType.Out);
        fade.TweenCallback(Callable.From(effect.QueueFree));
    }

    // 「重刃」先落下多道细线并播放降调重击，随后正常命中。
    internal static void VerticalImpact(Creature target)
    {
        if (target.GetCreatureNode() is not { } creature || target.GetVfxContainer() is not { } layer)
            return;
        Vector2 hitPoint = creature.VfxSpawnPosition + creature.Visuals.Bounds.GetGlobalRect().Size * 0.25f;
        var effect = CreateEffect(layer, "AuthorVerticalImpact", hitPoint);
        layer.AddChild(effect);
        // 预冲击和正式命中的原始重击声会重叠。预冲击稍轻，留出合成峰值余量。
        var duration = AddSound(effect, "heavy_blunt", 0.7f, 0.48f);
        var rayBounds = new Rect2();
        foreach (var (angle, width, length) in new[] { (-26f, .3f, .8f), (-58f, .3f, .8f),
            (-38f, .4f, .5f), (-69f, .7f, .9f), (-45f, 1.4f, 1.4f) })
        {
            var column = new Node2D { RotationDegrees = angle, Scale = new Vector2(width, length) };
            var texture = Sprite("verticalImpact", new Color(1, 0.94f, 0.65f, 0.46f), additive: true);
            texture.Position = new Vector2((float)GD.RandRange(-8.0, 8.0), -texture.Texture.GetHeight() / 2f);
            rayBounds = rayBounds.Merge(column.Transform * texture.Transform * texture.GetRect());
            column.AddChild(texture);
            effect.AddChild(column);
        }
        var viewport = VisibleRect(layer);
        // 冲击落点跟随目标，斩线只按可用空间缩放，给顶栏留出安全区。
        float top = viewport.Position.Y + viewport.Size.Y * HudHeightRatio;
        float span = Math.Min((effect.Position.Y - top) / -rayBounds.Position.Y,
            (effect.Position.X - viewport.Position.X - ScreenMargin) / -rayBounds.Position.X);
        effect.Scale = Vector2.One * Mathf.Clamp(span, 0, 1);
        FadeAndFree(effect, 0.6, duration);
    }

    // 「铁斩波」的光柱沿出牌者到目标的方向前进，帝皇蟹战也可能向左。
    internal static async Task PlayIronWaveAsync(Creature attacker, Creature target)
    {
        await Cmd.CustomScaledWait(0.05f, 0.1f);
        if (target.GetCreatureNode() is { } end && attacker.GetCreatureNode() is { } start &&
            AddAtCreature(attacker, "AuthorIronWave") is { } effect)
        {
            Vector2 delta = end.VfxSpawnPosition - start.VfxSpawnPosition;
            int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(delta.X) / 160f));
            var wave = effect.CreateTween();
            for (int i = 0; i < count; i++)
            {
                Vector2 origin = delta * ((i + 1f) / count);
                wave.TweenCallback(Callable.From(() => DropWaveColumn(effect, origin)));
                wave.TweenInterval(0.03);
            }
            wave.TweenCallback(Callable.From(() => AddSound(effect, "iron_wave", 0.7f)));
            wave.TweenInterval(0.8);
            wave.TweenCallback(Callable.From(effect.QueueFree));
        }
        await Cmd.CustomScaledWait(0.25f, 0.5f);
    }

    private static void DropWaveColumn(Node2D effect, Vector2 origin)
    {
        var column = Sprite("weightyImpact", new Color(1, 0.85f, 0.14f, 0.79f), additive: true);
        column.Position = origin + new Vector2(0, -450);
        column.Scale = new Vector2(0.52f, 2f);
        effect.AddChild(column);
        var fall = column.CreateTween();
        fall.TweenProperty(column, "position", origin, 0.3).SetTrans(Tween.TransitionType.Sine);
        fall.TweenProperty(column, "modulate:a", 0f, 0.2);
        fall.TweenCallback(Callable.From(column.QueueFree));
    }

    // 「跳吓」和「斩尽杀绝」使用同一代下坠光柱，原版在落地末尾才播放音效。
    internal static void WeightyImpact(Creature target, bool gold = false, float volume = 1f)
    {
        var effect = AddAtCreature(target, "AuthorWeightyImpact");
        if (effect == null)
            return;
        var drop = new Node2D { Position = new Vector2(0, -Math.Max(380, effect.Position.Y)) };
        drop.Modulate = new Color(1, 1, 1, 0);
        effect.AddChild(drop);
        var colors = new[]
        {
            new Color(1, 1, gold ? 0.2f : 0.1f, 0.72f),
            new Color(1, 0.63f, 0.1f, 0.60f),
            new Color(1, 0.23f, 0.03f, 0.53f)
        };
        for (int layer = 0; layer < colors.Length; layer++)
        {
            var beam = Sprite("weightyImpact", colors[layer], additive: true);
            beam.Scale = new Vector2(0.3f + layer * 0.35f, 2.1f - layer * 0.42f);
            beam.Position = new Vector2(0, -110 + layer * 48);
            drop.AddChild(beam);
        }
        double landingTime = SaveManager.Instance.PrefsSave.FastMode switch
        {
            FastModeType.Normal => WeightyLandingTime,
            FastModeType.Fast => WeightyFastLandingTime,
            _ => 0.18
        };
        var fall = effect.CreateTween();
        fall.TweenProperty(drop, "position:y", 0f, landingTime).SetTrans(Tween.TransitionType.Sine);
        fall.Parallel().TweenProperty(drop, "modulate:a", 1f, landingTime).SetEase(Tween.EaseType.Out);
        fall.TweenCallback(Callable.From(() =>
        {
            NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
            FlashImpactBorder();
            Burst(effect, 35, 0.55);
        }));
        fall.TweenProperty(drop, "modulate:a", 0f, 0.2);
        fall.TweenCallback(Callable.From(() => AddSound(effect, "weighty_impact", 0.5f, volume)));
        fall.TweenInterval(1.3);
        fall.TweenCallback(Callable.From(effect.QueueFree));
    }

    // 「斩尽杀绝」的审判字样与光柱落地共用时长，击杀仍由卡牌负责。
    internal static async Task PlayJudgementAsync(Creature target)
    {
        WeightyImpact(target, gold: true);
        await Cmd.CustomScaledWait(WeightyFastLandingTime, WeightyLandingTime);
        ShowJudgement(target);
    }

    private static void ShowJudgement(Creature target)
    {
        var effect = AddAtCreature(target, "AuthorJudgement", new Vector2(0, -100));
        if (effect == null)
            return;
        var label = new Label
        {
            Text = new LocString("static_hover_tips", "AWFUL_AUTHOR_JUDGEMENT.text").GetFormattedText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector2(-240, -55),
            Size = new Vector2(480, 110),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = NGame.Instance?.Theme
        };
        label.AddThemeFontSizeOverride("font_size", 58);
        label.AddThemeConstantOverride("outline_size", 7);
        if (FontManager.GetSubstituteFont(LocManager.Instance.Language, FontType.Bold) is { } font)
            label.AddThemeFontOverride("font", font);
        effect.AddChild(label);
        FadeAndFree(effect, 1.0);
    }

    internal static void Wallop(Creature target, int damage)
    {
        if (damage <= 0 || AddAtCreature(target, "AuthorWallop") is not { } effect)
            return;
        // 一代按穿透伤害产生会落地反弹的星星，最多五十颗。
        for (int i = 0; i < Math.Min(damage, 50); i++)
        {
            var star = Sprite("tinyStar2", new Color(1, (float)GD.RandRange(0.6, 0.8), 0.28f), additive: true);
            star.Scale = Vector2.One * (float)GD.RandRange(0.5, 1.5);
            effect.AddChild(star);
            float vx = (float)GD.RandRange(-560.0, 560.0);
            float vy = (float)GD.RandRange(-680.0, -350.0);
            float floor = (float)GD.RandRange(70.0, 145.0);
            const float gravity = 2350;
            float landing = (-vy + Mathf.Sqrt(vy * vy + 2 * gravity * floor)) / gravity;
            float rebound = -(vy + gravity * landing) * 0.75f;
            float lifetime = (float)GD.RandRange(0.5, 1.0);
            var bounce = star.CreateTween();
            bounce.TweenMethod(Callable.From<float>(time =>
            {
                float elapsed = time - landing;
                float y = elapsed < 0 ? vy * time + gravity * time * time / 2
                    : Math.Min(floor, floor + rebound * elapsed + gravity * elapsed * elapsed / 2);
                star.Position = new Vector2(vx * time, y);
                star.Rotation = Mathf.Atan2(elapsed < 0 ? vy + gravity * time : rebound + gravity * elapsed, vx);
                star.Modulate = new Color(star.Modulate.R, star.Modulate.G, star.Modulate.B, 1 - time / lifetime);
            }), 0f, lifetime, lifetime);
        }
        FadeAndFree(effect, 1.05);
    }

    private static void FlashImpactBorder()
    {
        const string name = "AuthorImpactBorder";
        if (NGame.Instance is not { } game || game.GetNodeOrNull<TextureRect>(name) != null)
            return;
        var border = new TextureRect
        {
            Name = name,
            Texture = GD.Load<Texture2D>(Art + "borderGlow2.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = Additive,
            Modulate = new Color(1, 0.55f, 0.12f, 0)
        };
        game.AddChild(border);
        border.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var fade = border.CreateTween();
        fade.TweenProperty(border, "modulate:a", 0.45f, 0.1);
        fade.TweenProperty(border, "modulate:a", 0f, 0.9).SetEase(Tween.EaseType.Out);
        fade.TweenCallback(Callable.From(border.QueueFree));
    }

    private static void Burst(Node2D effect, int count, double duration)
    {
        for (int i = 0; i < count; i++)
        {
            var star = Sprite(i < 5 || i % 2 != 0 ? "strikeLine3" : "glowSpark2",
                new Color(1, (float)GD.RandRange(0.6, 1.0), 0.25f), additive: true);
            star.Scale = Vector2.One * (float)GD.RandRange(0.35, 0.95);
            effect.AddChild(star);
            var destination = Vector2.FromAngle(GD.Randf() * Mathf.Tau) * (float)GD.RandRange(25.0, 145.0);
            if (i < 5)
                destination *= 2f;
            var scatter = star.CreateTween().SetParallel();
            scatter.TweenProperty(star, "position", destination, duration).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            scatter.TweenProperty(star, "rotation", GD.Randf() * Mathf.Tau, duration);
            scatter.TweenProperty(star, "modulate:a", 0f, duration);
        }
    }

    private static Node2D CreateEffect(Control layer, string name, Vector2 worldPosition) => new()
    {
        Name = name,
        Position = layer.GetGlobalTransform().AffineInverse() * worldPosition
    };

    private static Node2D? AddAtCreature(Creature target, string name, Vector2 offset = default)
    {
        if (target.GetVfxContainer() is not { } layer || target.GetCreatureNode() is not { } creature)
            return null;
        var effect = CreateEffect(layer, name, creature.VfxSpawnPosition + offset);
        layer.AddChild(effect);
        return effect;
    }

    private static Sprite2D Sprite(string name, Color? tint = null, bool additive = false) => new()
    {
        Texture = GD.Load<Texture2D>(Art + name + ".png"),
        Modulate = tint ?? Colors.White,
        Material = additive ? Additive : null
    };

    private static Rect2 VisibleRect(Control layer) =>
        layer.GetGlobalTransformWithCanvas().AffineInverse() * layer.GetViewportRect();

    private static double AddSound(Node node, string sound, float pitch = 1, float volume = 1f)
    {
        // 原生 Godot 音效经过 SFX → Master。直接走这两个总线，滑块与失焦静音也会即时作用于已播放的音效。
        var audio = new AudioStreamPlayer
        {
            Stream = GD.Load<AudioStream>(Audio + sound + ".ogg"),
            PitchScale = pitch,
            Bus = "SFX",
            VolumeLinear = volume,
            Autoplay = true
        };
        node.AddChild(audio);
        return audio.Stream.GetLength() / pitch;
    }

    private static void FadeAndFree(Node2D effect, double duration, double soundDuration = 0)
    {
        var fade = effect.CreateTween();
        fade.TweenProperty(effect, "modulate:a", 0f, duration);
        if (soundDuration > duration)
            fade.TweenInterval(soundDuration - duration);
        fade.TweenCallback(Callable.From(effect.QueueFree));
    }
}
