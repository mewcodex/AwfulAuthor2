using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2RitsuLib;

namespace AwfulAuthor2;

// 「原版套皮」的铁斩波与剑柄打击保留原生模型。订阅 RitsuLib 的攻击开始事件接入音画。
internal static class OriginalAttackFeedback
{
    internal static void Register() =>
        RitsuLibFramework.SubscribeLifecycle<AttackStartingEvent>(ConfigureImpact, replayCurrentState: false);

    private static void ConfigureImpact(AttackStartingEvent attack)
    {
        var command = attack.Attack;
        if (command.Attacker is not { Player.Character: TalentedAuthor } attacker)
            return;

        // 保留已经替换了原生命中图路径的第三方补丁。
        switch (command.ModelSource)
        {
            case IronWave when command.HitVfx == VfxCmd.flyingSlashPath && command.CardPlay?.Target is { } target:
                command.WithHitFx().AfterAttackerAnim(() => LegacyCombatFx.PlayIronWaveAsync(attacker, target))
                    .WithLegacyImpact(LegacyImpact.VerticalSlash);
                break;
            case PommelStrike when command.HitVfx == VfxCmd.bluntPath:
                command.WithHitFx().WithLegacyImpact(LegacyImpact.DiagonalSlash);
                break;
        }
    }
}
