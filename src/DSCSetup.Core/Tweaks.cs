using Microsoft.Win32;

namespace DSCSetup.Core;

public enum TweakLevel
{
    /// <summary>Safe for practically everyone; preselected with "Aanbevolen selecteren".</summary>
    Aanbevolen,
    /// <summary>A matter of taste.</summary>
    Optioneel,
    /// <summary>Has a trade-off (battery, removal that can't be undone automatically).</summary>
    LetOp,
}

/// <summary>One change a tweak makes.</summary>
public abstract record TweakAction;

/// <summary>
/// Sets a registry value. On undo the backed-up value is restored; without a backup <paramref name="Default"/>
/// is written (null = delete the value). <paramref name="UndoDeleteKey"/>: a key we created ourselves and remove again on undo.
/// </summary>
public sealed record SetRegistry(Hive Hive, string Key, string Name, object Value, RegistryValueKind Kind, object? Default = null, string? UndoDeleteKey = null) : TweakAction;

/// <summary>Sets a service's start type (2 = automatic, 3 = manual, 4 = disabled) and stops it when disabled.</summary>
public sealed record SetServiceStart(string Service, int Start, int DefaultStart) : TweakAction;

/// <summary>Removes a preinstalled Store app for all users. Cannot be undone automatically (reinstall from the Store).</summary>
public sealed record RemoveAppx(string Package) : TweakAction;

/// <summary>Switches the active power plan; undo restores the previous one.</summary>
public sealed record SetPowerPlan(string SchemeGuid) : TweakAction;

public sealed record Tweak(
    string Key, string Name, string Category, string Description, TweakLevel Level,
    IReadOnlyList<TweakAction> Actions, bool RestartExplorer = false)
{
    /// <summary>App removals can't be rolled back by this tool.</summary>
    public bool Undoable => Actions.All(a => a is not RemoveAppx);
}

/*
 * The tweak catalog. Deliberately left out – they weaken security or break things:
 * Windows Defender, UAC, Windows Update, SmartScreen and the firewall are never touched,
 * and the Store, App Installer (winget) and Xbox identity/Gaming Services are never removed
 * (Minecraft and Game Pass need them).
 */
public static class TweakCatalog
{
    public const string Privacy = "Privacy";
    public const string Start = "Start & zoeken";
    public const string Verkenner = "Verkenner";
    public const string Gaming = "Gaming & prestaties";
    public const string Bloat = "Voorgeïnstalleerde apps";

    const string Policies = @"SOFTWARE\Policies\Microsoft\Windows";
    const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    // An empty override of the Windows 11 context-menu COM class brings back the classic menu.
    const string ContextMenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    const RegistryValueKind DWord = RegistryValueKind.DWord;
    const RegistryValueKind Sz = RegistryValueKind.String;

    static SetRegistry HKCU(string key, string name, object value, object? dflt = null, RegistryValueKind kind = DWord) => new(Hive.CurrentUser, key, name, value, kind, dflt);
    static SetRegistry HKLM(string key, string name, object value, object? dflt = null, RegistryValueKind kind = DWord) => new(Hive.LocalMachine, key, name, value, kind, dflt);

    static Tweak Bloatware(string key, string name, string package, string description, TweakLevel level = TweakLevel.Aanbevolen) =>
        new(key, name, Bloat, description, level, [new RemoveAppx(package)]);

    public static IReadOnlyList<Tweak> All { get; } =
    [
        // ---------- privacy ----------
        new("telemetrie", "Telemetrie beperken", Privacy,
            "Stuurt Microsoft alleen de verplichte diagnosegegevens en zet de telemetriedienst uit.", TweakLevel.Aanbevolen,
            [HKLM($@"{Policies}\DataCollection", "AllowTelemetry", 1), new SetServiceStart("DiagTrack", 4, DefaultStart: 2)]),
        new("advertentie-id", "Advertentie-ID uit", Privacy,
            "Apps kunnen je niet meer volgen met een advertentie-ID voor gepersonaliseerde reclame.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, dflt: 1)]),
        new("activiteit", "Activiteitengeschiedenis uit", Privacy,
            "Windows houdt niet meer bij welke apps en bestanden je gebruikt, en stuurt dat niet door.", TweakLevel.Aanbevolen,
            [HKLM($@"{Policies}\System", "PublishUserActivities", 0), HKLM($@"{Policies}\System", "UploadUserActivities", 0)]),
        new("op-maat", "Geen 'ervaringen op maat'", Privacy,
            "Microsoft gebruikt je diagnosegegevens niet voor persoonlijke tips en aanbiedingen.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, dflt: 1)]),

        // ---------- start & search ----------
        new("suggesties", "Reclame en suggesties uit", Start,
            "Geen 'aanbevolen' apps in Start, geen tips en geen stilletjes geïnstalleerde spelletjes zoals Candy Crush.", TweakLevel.Aanbevolen,
            [
                HKCU(Cdm, "SubscribedContent-338388Enabled", 0, 1), HKCU(Cdm, "SubscribedContent-338389Enabled", 0, 1),
                HKCU(Cdm, "SubscribedContent-353694Enabled", 0, 1), HKCU(Cdm, "SubscribedContent-353696Enabled", 0, 1),
                HKCU(Cdm, "SystemPaneSuggestionsEnabled", 0, 1), HKCU(Cdm, "SilentInstalledAppsEnabled", 0, 1),
                HKCU(Advanced, "Start_IrisRecommendations", 0, 1),
            ]),
        new("bing", "Bing uit Start-zoeken", Start,
            "Zoeken in Start zoekt alleen op je pc, niet meer op internet via Bing.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)]),
        new("widgets", "Widgets uit", Start,
            "Verwijdert het nieuws- en weerpaneel uit de taakbalk.", TweakLevel.Aanbevolen,
            [HKLM(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0)]),
        new("copilot", "Copilot uit", Start,
            "Zet Windows Copilot uit. Laat dit staan als je Copilot gebruikt.", TweakLevel.Optioneel,
            [HKCU(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)]),

        // ---------- File Explorer ----------
        new("extensies", "Bestandsextensies tonen", Verkenner,
            "Laat zien of iets .exe, .pdf of .jpg is – beschermt ook tegen 'factuur.pdf.exe'.", TweakLevel.Aanbevolen,
            [HKCU(Advanced, "HideFileExt", 0, dflt: 1)], RestartExplorer: true),
        new("verborgen", "Verborgen bestanden tonen", Verkenner,
            "Toont verborgen mappen zoals AppData.", TweakLevel.Optioneel,
            [HKCU(Advanced, "Hidden", 1, dflt: 2)], RestartExplorer: true),
        new("contextmenu", "Klassiek rechtermuismenu", Verkenner,
            "Direct het volledige menu bij rechtsklikken, zonder 'Meer opties weergeven'.", TweakLevel.Optioneel,
            [new SetRegistry(Hive.CurrentUser, $@"{ContextMenuKey}\InprocServer32", "", "", Sz, UndoDeleteKey: ContextMenuKey)], RestartExplorer: true),

        // ---------- gaming & performance ----------
        new("gamedvr", "Game DVR uit", Gaming,
            "Stopt het opnemen op de achtergrond tijdens het gamen – scheelt prestaties. De Xbox Game Bar blijft werken.", TweakLevel.Aanbevolen,
            [HKCU(@"System\GameConfigStore", "GameDVR_Enabled", 0, dflt: 1), HKLM($@"{Policies}\GameDVR", "AllowGameDVR", 0)]),
        new("muis", "Muisversnelling uit", Gaming,
            "Zet 'Nauwkeurigheid van aanwijzer verbeteren' uit, zodat je muis voorspelbaar beweegt (fijn bij shooters).", TweakLevel.Optioneel,
            [
                HKCU(@"Control Panel\Mouse", "MouseSpeed", "0", "1", Sz),
                HKCU(@"Control Panel\Mouse", "MouseThreshold1", "0", "6", Sz),
                HKCU(@"Control Panel\Mouse", "MouseThreshold2", "0", "10", Sz),
            ]),
        new("energie", "Energieplan: hoge prestaties", Gaming,
            "Je processor schakelt niet terug naar zuinig. Op een laptop kost dit accuduur.", TweakLevel.LetOp,
            [new SetPowerPlan(PowerPlans.HighPerformance)]),

        // ---------- preinstalled apps (can't be undone automatically) ----------
        Bloatware("bloat-nieuws", "Microsoft Nieuws", "Microsoft.BingNews", "Nieuwsapp van Microsoft."),
        Bloatware("bloat-weer", "Weer", "Microsoft.BingWeather", "Weerapp van Microsoft.", TweakLevel.Optioneel),
        Bloatware("bloat-solitaire", "Solitaire Collection", "Microsoft.MicrosoftSolitaireCollection", "Kaartspellen met reclame."),
        Bloatware("bloat-tips", "Tips", "Microsoft.Getstarted", "De 'Aan de slag'-app."),
        Bloatware("bloat-hulp", "Hulp vragen", "Microsoft.GetHelp", "Supportapp van Microsoft."),
        Bloatware("bloat-feedback", "Feedback-hub", "Microsoft.WindowsFeedbackHub", "Feedback sturen naar Microsoft."),
        Bloatware("bloat-clipchamp", "Clipchamp", "Clipchamp.Clipchamp", "Video-editor van Microsoft."),
        Bloatware("bloat-powerautomate", "Power Automate", "Microsoft.PowerAutomateDesktop", "Automatiseringstool voor bedrijven."),
        Bloatware("bloat-cortana", "Cortana", "Microsoft.549981C3F5F10", "De oude spraakassistent."),
        Bloatware("bloat-kaarten", "Kaarten", "Microsoft.WindowsMaps", "Kaartenapp van Microsoft.", TweakLevel.Optioneel),
        Bloatware("bloat-todo", "Microsoft To Do", "Microsoft.Todos", "Takenlijst-app.", TweakLevel.Optioneel),
        Bloatware("bloat-office", "Microsoft 365-app (Office-hub)", "Microsoft.MicrosoftOfficeHub", "Startscherm voor Office; Outlook zelf blijft gewoon werken.", TweakLevel.Optioneel),
    ];
}

public static class PowerPlans
{
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
}
