using Microsoft.Win32;

namespace DSCSetup.Core;

public enum TweakLevel
{
    /// <summary>Safe for practically everyone; preselected with "Select recommended".</summary>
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
    public const string Start = "Start & search";
    public const string Verkenner = "File Explorer";
    public const string Gaming = "Gaming & performance";
    public const string Bloat = "Preinstalled apps";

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
        new("telemetrie", "Limit telemetry", Privacy,
            "Sends Microsoft only the required diagnostic data and turns off the telemetry service.", TweakLevel.Aanbevolen,
            [HKLM($@"{Policies}\DataCollection", "AllowTelemetry", 1), new SetServiceStart("DiagTrack", 4, DefaultStart: 2)]),
        new("advertentie-id", "Advertising ID off", Privacy,
            "Apps can no longer track you with an advertising ID for personalised ads.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, dflt: 1)]),
        new("activiteit", "Activity history off", Privacy,
            "Windows no longer keeps track of which apps and files you use, and doesn't send it on.", TweakLevel.Aanbevolen,
            [HKLM($@"{Policies}\System", "PublishUserActivities", 0), HKLM($@"{Policies}\System", "UploadUserActivities", 0)]),
        new("op-maat", "No 'tailored experiences'", Privacy,
            "Microsoft doesn't use your diagnostic data for personal tips and offers.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, dflt: 1)]),

        // ---------- start & search ----------
        new("suggesties", "Ads and suggestions off", Start,
            "No 'recommended' apps in Start, no tips and no silently installed games like Candy Crush.", TweakLevel.Aanbevolen,
            [
                HKCU(Cdm, "SubscribedContent-338388Enabled", 0, 1), HKCU(Cdm, "SubscribedContent-338389Enabled", 0, 1),
                HKCU(Cdm, "SubscribedContent-353694Enabled", 0, 1), HKCU(Cdm, "SubscribedContent-353696Enabled", 0, 1),
                HKCU(Cdm, "SystemPaneSuggestionsEnabled", 0, 1), HKCU(Cdm, "SilentInstalledAppsEnabled", 0, 1),
                HKCU(Advanced, "Start_IrisRecommendations", 0, 1),
            ]),
        new("bing", "Bing out of Start search", Start,
            "Searching in Start only searches your PC, no longer the internet via Bing.", TweakLevel.Aanbevolen,
            [HKCU(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)]),
        new("widgets", "Widgets off", Start,
            "Removes the news and weather panel from the taskbar.", TweakLevel.Aanbevolen,
            [HKLM(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0)]),
        new("copilot", "Copilot off", Start,
            "Turns off Windows Copilot. Leave this alone if you use Copilot.", TweakLevel.Optioneel,
            [HKCU(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)]),

        // ---------- File Explorer ----------
        new("extensies", "Show file extensions", Verkenner,
            "Shows whether something is .exe, .pdf or .jpg – also protects against 'invoice.pdf.exe'.", TweakLevel.Aanbevolen,
            [HKCU(Advanced, "HideFileExt", 0, dflt: 1)], RestartExplorer: true),
        new("verborgen", "Show hidden files", Verkenner,
            "Shows hidden folders such as AppData.", TweakLevel.Optioneel,
            [HKCU(Advanced, "Hidden", 1, dflt: 2)], RestartExplorer: true),
        new("contextmenu", "Classic right-click menu", Verkenner,
            "The full menu straight away when you right-click, without 'Show more options'.", TweakLevel.Optioneel,
            [new SetRegistry(Hive.CurrentUser, $@"{ContextMenuKey}\InprocServer32", "", "", Sz, UndoDeleteKey: ContextMenuKey)], RestartExplorer: true),

        // ---------- gaming & performance ----------
        new("gamedvr", "Game DVR off", Gaming,
            "Stops background recording while gaming – saves performance. The Xbox Game Bar keeps working.", TweakLevel.Aanbevolen,
            [HKCU(@"System\GameConfigStore", "GameDVR_Enabled", 0, dflt: 1), HKLM($@"{Policies}\GameDVR", "AllowGameDVR", 0)]),
        new("muis", "Mouse acceleration off", Gaming,
            "Turns off 'Enhance pointer precision' so your mouse moves predictably (nice for shooters).", TweakLevel.Optioneel,
            [
                HKCU(@"Control Panel\Mouse", "MouseSpeed", "0", "1", Sz),
                HKCU(@"Control Panel\Mouse", "MouseThreshold1", "0", "6", Sz),
                HKCU(@"Control Panel\Mouse", "MouseThreshold2", "0", "10", Sz),
            ]),
        new("energie", "Power plan: high performance", Gaming,
            "Your processor doesn't drop back to power saving. On a laptop this costs battery life.", TweakLevel.LetOp,
            [new SetPowerPlan(PowerPlans.HighPerformance)]),

        // ---------- preinstalled apps (can't be undone automatically) ----------
        Bloatware("bloat-nieuws", "Microsoft News", "Microsoft.BingNews", "Microsoft's news app."),
        Bloatware("bloat-weer", "Weather", "Microsoft.BingWeather", "Microsoft's weather app.", TweakLevel.Optioneel),
        Bloatware("bloat-solitaire", "Solitaire Collection", "Microsoft.MicrosoftSolitaireCollection", "Card games with ads."),
        Bloatware("bloat-tips", "Tips", "Microsoft.Getstarted", "The 'Get Started' app."),
        Bloatware("bloat-hulp", "Get Help", "Microsoft.GetHelp", "Microsoft's support app."),
        Bloatware("bloat-feedback", "Feedback Hub", "Microsoft.WindowsFeedbackHub", "Send feedback to Microsoft."),
        Bloatware("bloat-clipchamp", "Clipchamp", "Clipchamp.Clipchamp", "Microsoft's video editor."),
        Bloatware("bloat-powerautomate", "Power Automate", "Microsoft.PowerAutomateDesktop", "Automation tool for businesses."),
        Bloatware("bloat-cortana", "Cortana", "Microsoft.549981C3F5F10", "The old voice assistant."),
        Bloatware("bloat-kaarten", "Maps", "Microsoft.WindowsMaps", "Microsoft's maps app.", TweakLevel.Optioneel),
        Bloatware("bloat-todo", "Microsoft To Do", "Microsoft.Todos", "To-do list app.", TweakLevel.Optioneel),
        Bloatware("bloat-office", "Microsoft 365 app (Office hub)", "Microsoft.MicrosoftOfficeHub", "Start screen for Office; Outlook itself keeps working.", TweakLevel.Optioneel),
    ];
}

public static class PowerPlans
{
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
}
