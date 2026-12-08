using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace AwfulAuthor2;

internal sealed class AuthorSettings
{
    private const string StoreKey = "settings";
    private const string Table = "static_hover_tips";
    private const string Prefix = "AWFUL_AUTHOR_NOTE_";
    private const string NoteTitle = "NOTE.title";
    private static readonly Type[] Options =
    [
        typeof(AmIBasic), typeof(BootProblem), typeof(BrokenModule), typeof(CharmingRhythm), typeof(DidIUpgraded),
        typeof(FakeCreativity), typeof(ForgetToJudgment), typeof(Hardcode), typeof(JumpScare), typeof(MoreTarget),
        typeof(Nameless), typeof(NoKeywords), typeof(Overlimit), typeof(PuzzleGame), typeof(RandomRarity),
        typeof(Stacked), typeof(WhereThereIs), typeof(WithoutTranslation), typeof(WrongDescription), typeof(WrongNumber)
    ];

    public HashSet<string> EnabledCards { get; set; } = [];
    public bool Expansion { get; set; }

    internal static void Register()
    {
        using (RitsuLibFramework.BeginModDataRegistration(Entry.ModId))
            RitsuLibFramework.GetDataStore(Entry.ModId).Register(StoreKey, "settings.json", SaveScope.Global,
                defaultFactory: () => new AuthorSettings(), autoCreateIfMissing: true);

        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .WithTitle(ModSettingsText.LocString("characters", "AWFULAUTHOR2-TALENTED_AUTHOR.title", "Awful Author"))
            .AddSection("original", section =>
            {
                foreach (var type in Options)
                {
                    string key = type.Name;
                    section.AddToggle(key, ModSettingsText.LocString("cards", ModelDb.GetEntry(type) + ".title", key),
                        Bind(settings => settings.EnabledCards.Contains(key), (settings, enabled) =>
                        {
                            if (enabled)
                                settings.EnabledCards.Add(key);
                            else
                                settings.EnabledCards.Remove(key);
                        }));
                }

                section.AddToggle("Expansion", ModSettingsText.LocString(Table, Prefix + "EXPANSION.title", "Enable expansion"),
                    Bind(settings => settings.Expansion, (settings, enabled) => settings.Expansion = enabled));
            }));
    }

    private static ModSettingsValueBinding<AuthorSettings, bool> Bind(Func<AuthorSettings, bool> read,
        Action<AuthorSettings, bool> write) => new(Entry.ModId, StoreKey, SaveScope.Global, read, write);

    internal static bool Enabled(string option) => RitsuLibFramework.GetDataStore(Entry.ModId)
        .Get<AuthorSettings>(StoreKey)?.EnabledCards.Contains(option) == true;

    internal static IEnumerable<IHoverTip> CardNotes(string card)
    {
        if (!Enabled(card))
            yield break;

        if (card == nameof(PuzzleGame))
        {
            foreach (string icon in PuzzleGame.IconNames)
                yield return Note($"{icon}.title", $"{icon}.description", icon);
        }
        else if (card == nameof(Stacked))
        {
            for (int i = 0; i < 3; i++)
                yield return Note($"Stacked.{i}.title", $"Stacked.{i}.description");
        }
        else if (LocString.Exists(Table, $"{Prefix}{card}.description"))
            yield return Note(NoteTitle, $"{card}.description", "Tip");
    }

    internal static string Icon(string name) => $"{TalentedAuthor.AssetRoot}/art/icons/{name}Icon.png";

    internal static LocString OriginalTipText(string key)
    {
        var text = new LocString(Table, key);
        text.Add("EnergyIcon", $"[img]{TalentedAuthor.AssetRoot}/art/character/energy_text.png[/img]");
        return text;
    }

    private static HoverTip Note(string title, string description, string? icon = null) =>
        new(new LocString(Table, Prefix + title), OriginalTipText(Prefix + description),
            icon == null ? null : GD.Load<Texture2D>(Icon(icon)));
}
