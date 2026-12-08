using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace AwfulAuthor2;

internal sealed record WatcherStances(
    Func<Player, CardModel?, Task> EnterCalm,
    Func<Player, CardModel?, Task> EnterDivinity,
    Func<Player, int, CardModel?, Task> GainMantra,
    Type CalmType,
    Type MantraType)
{
    private static readonly Lazy<WatcherStances?> Integration = new(Bind);

    internal static WatcherStances? Active => Integration.Value;

    internal static IHoverTip CalmTip => Active is { } watcher &&
        ModelDb.GetByIdOrNull<PowerModel>(ModelDb.GetId(watcher.CalmType)) is { } calm
        ? HoverTipFactory.FromPower(calm)
        : HoverTipFactory.FromPower<CalmPower>();

    // 真言与姿态要成组绑定，保证同一玩家只用一套结算和能量规则。
    private static WatcherStances? Bind()
    {
        var watcher = ModManager.Mods.FirstOrDefault(mod => mod.state == ModLoadState.Loaded && mod.manifest?.id == "Watcher");
        if (watcher == null)
            return null;

        foreach (var assembly in watcher.assemblies)
        {
            var helper = assembly.GetType("WatcherMod.WatcherCombatHelper");
            var calmType = assembly.GetType("WatcherMod.Calm");
            var divinityType = assembly.GetType("WatcherMod.Divinity");
            var mantraType = assembly.GetType("WatcherMod.Mantra");
            if (helper == null || calmType == null || mantraType == null ||
                !typeof(PowerModel).IsAssignableFrom(calmType) || !typeof(PowerModel).IsAssignableFrom(divinityType) ||
                !typeof(PowerModel).IsAssignableFrom(mantraType))
                continue;

            var enterCalm = BindMethod<Func<Player, CardModel?, Task>>(helper, "EnterCalm", [typeof(Player), typeof(CardModel)]);
            var enterDivinity = BindMethod<Func<Player, CardModel?, Task>>(helper, "EnterDivinity", [typeof(Player), typeof(CardModel)]);
            var gainMantra = BindMethod<Func<Player, int, CardModel?, Task>>(helper, "GainMantra", [typeof(Player), typeof(int), typeof(CardModel)]);
            if (enterCalm == null || enterDivinity == null || gainMantra == null)
                continue;

            return new WatcherStances(enterCalm, enterDivinity, gainMantra, calmType, mantraType);
        }

        Log.Warn("[AwfulAuthor2] Loaded Watcher did not expose Boninall’s supported stance and Mantra methods.");
        return null;
    }

    private static TDelegate? BindMethod<TDelegate>(Type helper, string name, Type[] parameters) where TDelegate : Delegate
    {
        var method = helper.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            null, parameters, null);
        return method?.ReturnType == typeof(Task) ? method.CreateDelegate<TDelegate>() : null;
    }
}
