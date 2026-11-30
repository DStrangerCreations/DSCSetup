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
    public const string Randapparatuur = "Peripherals";
    public const string Communicatie = "Communication";
    public const string Ontwikkelen = "Development";
    public const string Hulpmiddelen = "Tools";

    public static IReadOnlyList<AppItem> All { get; } =
    [
        // ---------- game launchers ----------
        new("steam", "Steam", Gaming, "The biggest PC game store and launcher, by Valve.", AppSource.Winget, "Valve.Steam"),
        new("epic", "Epic Games Launcher", Gaming, "Epic Games Store, Fortnite and the weekly free games.", AppSource.Winget, "EpicGames.EpicGamesLauncher"),
        new("ea", "EA app", Gaming, "Electronic Arts' launcher (EA SPORTS FC, Battlefield, The Sims).", AppSource.Winget, "ElectronicArts.EADesktop"),
        new("battlenet", "Battle.net", Gaming, "Blizzard's launcher (Overwatch, Diablo, WoW, Call of Duty).", AppSource.Winget, "Blizzard.BattleNet"),
        // There is no stand-alone Riot Client in winget: it always comes with a game (EU servers).
        new("valorant", "VALORANT + Riot Client", Gaming, "Installs the Riot Client with VALORANT (European servers).", AppSource.Winget, "RiotGames.Valorant.EU"),
        new("league", "League of Legends + Riot Client", Gaming, "Installs the Riot Client with League of Legends (EU West).", AppSource.Winget, "RiotGames.LeagueOfLegends.EUW"),
        new("minecraft", "Minecraft Launcher", Gaming, "The official launcher for Minecraft Java & Bedrock.", AppSource.Winget, "Mojang.MinecraftLauncher"),
        new("curseforge", "CurseForge", Gaming, "Mods and modpacks for Minecraft and other games.", AppSource.Winget, "Overwolf.CurseForge"),
        new("jagex", "Jagex Launcher", Gaming, "Launcher for RuneScape and Old School RuneScape.", AppSource.Direct,
            "Jagex Launcher Installer.exe", DownloadUrl: "https://cdn.jagex.com/Jagex%20Launcher%20Installer.exe", Signer: "Jagex"),

        // ---------- peripherals ----------
        new("steelseries", "SteelSeries GG", Randapparatuur, "Software for SteelSeries mice, keyboards and headsets (incl. Sonar).", AppSource.Winget, "SteelSeries.GG"),
        new("ghub", "Logitech G HUB", Randapparatuur, "Settings and RGB for Logitech G devices.", AppSource.Winget, "Logitech.GHUB"),
        new("icue", "Corsair iCUE", Randapparatuur, "RGB, fans and macros for Corsair hardware.", AppSource.Winget, "Corsair.iCUE.5"),

        // ---------- communication ----------
        new("discord", "Discord", Communicatie, "Chat, call and stream with friends and communities.", AppSource.Winget, "Discord.Discord"),
        new("outlook", "Outlook", Communicatie, "The new Outlook for Windows: mail and calendar.", AppSource.MsStore, "9NRX63209R7B"),

        // ---------- development ----------
        new("vscode", "Visual Studio Code", Ontwikkelen, "Microsoft's code editor with thousands of extensions.", AppSource.Winget, "Microsoft.VisualStudioCode"),
        new("githubdesktop", "GitHub Desktop", Ontwikkelen, "Git with a clear interface: commit, push, branches.", AppSource.Winget, "GitHub.GitHubDesktop"),
        new("docker", "Docker Desktop", Ontwikkelen, "Run containers on Windows. Asks for WSL 2 on first start.", AppSource.Winget, "Docker.DockerDesktop"),

        // ---------- tools ----------
        new("claude", "Claude", Hulpmiddelen, "The desktop app of Anthropic's AI assistant Claude.", AppSource.Winget, "Anthropic.Claude"),
        new("eartrumpet", "EarTrumpet", Hulpmiddelen, "Per-app volume control from the system tray.", AppSource.Winget, "File-New-Project.EarTrumpet"),
    ];
}
