namespace DSCSetup.Core;

/// <summary>Where an app is installed from.</summary>
public enum AppSource
{
    /// <summary>The community winget repository.</summary>
    Winget,
    /// <summary>The Microsoft Store, through winget.</summary>
    MsStore,
    /// <summary>A signed installer downloaded straight from the vendor (when winget doesn't have it).</summary>
    Direct,
}

/// <summary>An installable app.</summary>
/// <param name="Key">Stable internal id.</param>
/// <param name="Id">winget/Store package id, or for <see cref="AppSource.Direct"/> a file name.</param>
/// <param name="DownloadUrl">Only for <see cref="AppSource.Direct"/>: official HTTPS download.</param>
/// <param name="Signer">Only for <see cref="AppSource.Direct"/>: text the Authenticode signer must contain.</param>
public sealed record AppItem(
    string Key, string Name, string Category, string Description,
    AppSource Source, string Id, string? DownloadUrl = null, string? Signer = null);

public static class AppCatalog
{
    public const string Gaming = "Gaming";
    public const string Communicatie = "Communicatie";
    public const string Productiviteit = "Productiviteit";

    public static IReadOnlyList<AppItem> All { get; } =
    [
        new("steam", "Steam", Gaming, "De grootste pc-gamewinkel en launcher van Valve.", AppSource.Winget, "Valve.Steam"),
        new("epic", "Epic Games Launcher", Gaming, "Epic Games Store, Fortnite en de wekelijkse gratis games.", AppSource.Winget, "EpicGames.EpicGamesLauncher"),
        new("battlenet", "Battle.net", Gaming, "Launcher van Blizzard (Overwatch, Diablo, WoW, Call of Duty).", AppSource.Winget, "Blizzard.BattleNet"),
        new("minecraft", "Minecraft Launcher", Gaming, "De officiële launcher voor Minecraft Java & Bedrock.", AppSource.Winget, "Mojang.MinecraftLauncher"),
        new("curseforge", "CurseForge", Gaming, "Mods en modpacks voor Minecraft en andere games.", AppSource.Winget, "Overwolf.CurseForge"),
        new("jagex", "Jagex Launcher", Gaming, "Launcher voor RuneScape en Old School RuneScape.", AppSource.Direct,
            "Jagex Launcher Installer.exe", DownloadUrl: "https://cdn.jagex.com/Jagex%20Launcher%20Installer.exe", Signer: "Jagex"),
        new("discord", "Discord", Communicatie, "Chatten, bellen en streamen met vrienden en communities.", AppSource.Winget, "Discord.Discord"),
        new("outlook", "Outlook", Communicatie, "De nieuwe Outlook voor Windows: mail en agenda.", AppSource.MsStore, "9NRX63209R7B"),
        new("claude", "Claude", Productiviteit, "De desktop-app van Anthropic's AI-assistent Claude.", AppSource.Winget, "Anthropic.Claude"),
    ];
}
