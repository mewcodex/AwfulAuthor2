using Godot;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;

namespace AwfulAuthor2;

// 「动人旋律」的战斗音轨。
internal static class CharmingRhythmMusic
{
    private const string Track = TalentedAuthor.AssetRoot + "/audio/Haruhikage.mp3";
    private static AudioStreamPlayer? _player;

    internal static void Start()
    {
        // 一代的设置开关开启时会关闭这段彩蛋音乐。
        if (AuthorSettings.Enabled(nameof(CharmingRhythm)) || DisplayServer.GetName() == "headless" ||
            _player != null || NCombatRoom.Instance is not { } room)
            return;

        var settings = SaveManager.Instance.SettingsSave;
        var player = new AudioStreamPlayer
        {
            Stream = GD.Load<AudioStream>(Track),
            VolumeLinear = settings.VolumeMaster * settings.VolumeMaster * settings.VolumeSfx * settings.VolumeSfx
        };
        room.AddChild(player);
        // 离开房间时也要恢复原声，避免中途退出战斗后背景音乐保持静音。
        player.TreeExiting += () =>
        {
            if (_player == player)
                Stop();
        };
        _player = player;
        NAudioManager.Instance?.SetBgmVol(0);
        player.Play();
    }

    internal static void Stop()
    {
        if (_player is not { } player)
            return;

        _player = null;
        if (GodotObject.IsInstanceValid(player))
        {
            player.Stop();
            player.QueueFree();
        }
        NAudioManager.Instance?.SetBgmVol(SaveManager.Instance.SettingsSave.VolumeBgm);
    }
}
