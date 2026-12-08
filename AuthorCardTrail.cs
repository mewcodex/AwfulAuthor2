using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace AwfulAuthor2;

[HarmonyPatch]
internal static class AuthorCardTrail
{
    private const float Lifetime = 0.5f;
    private const float Spacing = 8f;
    private const float DotExpansion = 12f * 22f;
    private const float DragOpacity = 0.18f;
    private const float FlightOpacity = 0.65f;
    private const int MaxPointsPerFrame = 16;
    private const string DotPath = TalentedAuthor.AssetRoot + "/art/effects/blurDot2.png";
    private static readonly StringName ShuffleFlag = "awful_author_white_trail";

    // 原生鼠标出牌工厂提供快捷键标记，但没有注册拖牌外观的入口。
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NMouseCardPlay), nameof(NMouseCardPlay.Create))]
    private static void AttachToMouseDrag(NMouseCardPlay __result, bool wasStartedWithShortcut)
    {
        if (wasStartedWithShortcut || __result.Holder.CardNode is not { Model.Owner.Character: TalentedAuthor } card)
            return;
        // Ready 后延迟挂到手牌容器，避免在原生节点入树期间改动它的同级节点。
        __result.Ready += () => Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(__result) && !__result.IsQueuedForDeletion() &&
                __result.GetParent() is { } parent)
                AttachDragTrail(__result, card, parent);
        }).CallDeferred();
    }

    private static void AttachDragTrail(Node drag, Control card, Node parent)
    {
        var trail = new Node2D { Name = "AuthorWhiteDragTrail", Material = LegacyCombatFx.Additive };
        parent.AddChild(trail);
        parent.MoveChild(trail, 0);
        var dot = GD.Load<Texture2D>(DotPath);
        var points = new List<(Vector2 Position, float Birth)>();
        float clock = 0;
        Vector2 previous = card.GlobalPosition;
        bool dragging = true;
        drag.TreeExiting += StopTracking;
        trail.Draw += () =>
        {
            foreach (var (position, birth) in points)
            {
                float remaining = Lifetime - (clock - birth);
                // 保留一代两段式的圆斑收放和半秒衰减。
                const float midpoint = Lifetime / 2;
                float size = DotExpansion * (remaining >= midpoint ? remaining - midpoint : remaining);
                float t = remaining / Lifetime;
                float alpha = DragOpacity * t * t * t * (t * (t * 6 - 15) + 10);
                var dimensions = Vector2.One * size;
                trail.DrawTextureRect(dot, new Rect2(trail.ToLocal(position) - dimensions / 2, dimensions), false,
                    new Color(1, 1, 1, alpha));
            }
        };
        var tree = trail.GetTree();
        tree.ProcessFrame += UpdateTrail;
        trail.TreeExiting += () =>
        {
            tree.ProcessFrame -= UpdateTrail;
            if (GodotObject.IsInstanceValid(drag))
                drag.TreeExiting -= StopTracking;
        };

        void StopTracking() => dragging = false;

        void UpdateTrail()
        {
            clock += (float)trail.GetProcessDeltaTime();
            points.RemoveAll(point => clock - point.Birth >= Lifetime);
            if (dragging && GodotObject.IsInstanceValid(card) && card.IsInsideTree())
            {
                var current = card.GlobalPosition;
                int steps = Math.Min(MaxPointsPerFrame, (int)(previous.DistanceTo(current) / Spacing));
                for (int step = 1; step <= steps; step++)
                    points.Add((previous.Lerp(current, (float)step / steps), clock));
                if (steps > 0)
                    previous = current;
            }
            else if (points.Count == 0)
            {
                trail.QueueFree();
                return;
            }
            trail.QueueRedraw();
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCardFlyShuffleVfx), nameof(NCardFlyShuffleVfx.Create))]
    private static void MarkShuffle(CardPile targetPile, NCardFlyShuffleVfx? __result)
    {
        // 换堆动画传给轨迹工厂的只有飞行节点。标记随该节点销毁。
        if (__result != null && targetPile.Cards.FirstOrDefault()?.Owner.Character is TalentedAuthor)
            __result.SetMeta(ShuffleFlag, true);
    }

    // RitsuLib 0.6.16 的 CustomTrailStyle 不覆盖粒子渐变或无卡牌节点的换堆轨迹。
    // 只对刚建好的原生实例去色，渐变资源复制后再修改。
    [HarmonyPostfix]
    [HarmonyPatch(typeof(NCardTrailVfx), nameof(NCardTrailVfx.Create))]
    private static void StyleFlight(Control card, NCardTrailVfx? __result)
    {
        if (__result == null ||
            (card is not NCard { Model.Owner.Character: TalentedAuthor } && !card.HasMeta(ShuffleFlag)))
            return;

        foreach (var line in __result.GetNode("Trails").GetChildren().OfType<Line2D>())
        {
            line.Modulate = Neutral(line.Modulate, FlightOpacity);
            line.DefaultColor = Neutral(line.DefaultColor);
            line.Gradient = NeutralGradient(line.Gradient);
        }
        foreach (var sprite in __result.GetNode("Sprites").GetChildren())
        {
            if (sprite is CpuParticles2D particles)
            {
                particles.Color = Neutral(particles.Color, FlightOpacity);
                particles.ColorRamp = NeutralGradient(particles.ColorRamp);
            }
            if (sprite is Sprite2D texture)
                texture.Modulate = Neutral(texture.Modulate);
        }
    }

    private static Gradient? NeutralGradient(Gradient? source)
    {
        if (source == null)
            return null;
        var copy = (Gradient)source.Duplicate();
        copy.Colors = source.Colors.Select(color => Neutral(color)).ToArray();
        return copy;
    }

    private static Color Neutral(Color source, float opacity = 1f)
    {
        float level = Math.Max(source.R, Math.Max(source.G, source.B));
        return new Color(level, level, level, source.A * opacity);
    }
}
