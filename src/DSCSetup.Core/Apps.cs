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
    public const string Randapparatuur = "Randapparatuur";
    public const string Communicatie = "Communicatie";
    public const string Ontwikkelen = "Ontwikkelen";
    public const string Hulpmiddelen = "Hulpmiddelen";

    public static IReadOnlyList<AppItem> All { get; } =
    [
        // ---------- game launchers ----------
        new("steam", "Steam", Gaming, "De grootste pc-gamewinkel en launcher van Valve.", AppSource.Winget, "Valve.Steam"),
        new("epic", "Epic Games Launcher", Gaming, "Epic Games Store, Fortnite en de wekelijkse gratis games.", AppSource.Winget, "EpicGames.EpicGamesLauncher"),
        new("ea", "EA app", Gaming, "Launcher van Electronic Arts (EA SPORTS FC, Battlefield, The Sims).", AppSource.Winget, "ElectronicArts.EADesktop"),
        new("battlenet", "Battle.net", Gaming, "Launcher van Blizzard (Overwatch, Diablo, WoW, Call of Duty).", AppSource.Winget, "Blizzard.BattleNet"),
        // There is no stand-alone Riot Client in winget: it always comes with a game (EU servers).
        new("valorant", "VALORANT + Riot Client", Gaming, "Installeert de Riot Client met VALORANT (Europese servers).", AppSource.Winget, "RiotGames.Valorant.EU"),
        new("league", "League of Legends + Riot Client", Gaming, "Installeert de Riot Client met League of Legends (EU West).", AppSource.Winget, "RiotGames.LeagueOfLegends.EUW"),
        new("minecraft", "Minecraft Launcher", Gaming, "De officiële launcher voor Minecraft Java & Bedrock.", AppSource.Winget, "Mojang.MinecraftLauncher"),
        new("curseforge", "CurseForge", Gaming, "Mods en modpacks voor Minecraft en andere games.", AppSource.Winget, "Overwolf.CurseForge"),
        new("jagex", "Jagex Launcher", Gaming, "Launcher voor RuneScape en Old School RuneScape.", AppSource.Direct,
            "Jagex Launcher Installer.exe", DownloadUrl: "https://cdn.jagex.com/Jagex%20Launcher%20Installer.exe", Signer: "Jagex"),

        // ---------- peripherals ----------
        new("steelseries", "SteelSeries GG", Randapparatuur, "Software voor SteelSeries-muizen, -toetsenborden en -headsets (incl. Sonar).", AppSource.Winget, "SteelSeries.GG"),
        new("ghub", "Logitech G HUB", Randapparatuur, "Instellingen en RGB voor Logitech G-apparaten.", AppSource.Winget, "Logitech.GHUB"),
        new("icue", "Corsair iCUE", Randapparatuur, "RGB, ventilatoren en macro's voor Corsair-hardware.", AppSource.Winget, "Corsair.iCUE.5"),

        // ---------- communication ----------
        new("discord", "Discord", Communicatie, "Chatten, bellen en streamen met vrienden en communities.", AppSource.Winget, "Discord.Discord"),
        new("outlook", "Outlook", Communicatie, "De nieuwe Outlook voor Windows: mail en agenda.", AppSource.MsStore, "9NRX63209R7B"),

        // ---------- development ----------
        new("vscode", "Visual Studio Code", Ontwikkelen, "Code-editor van Microsoft met duizenden extensies.", AppSource.Winget, "Microsoft.VisualStudioCode"),
        new("githubdesktop", "GitHub Desktop", Ontwikkelen, "Git met een overzichtelijke interface: committen, pushen, branches.", AppSource.Winget, "GitHub.GitHubDesktop"),
        new("docker", "Docker Desktop", Ontwikkelen, "Containers draaien op Windows. Vraagt bij de eerste start om WSL 2.", AppSource.Winget, "Docker.DockerDesktop"),

        // ---------- tools ----------
        new("claude", "Claude", Hulpmiddelen, "De desktop-app van Anthropic's AI-assistent Claude.", AppSource.Winget, "Anthropic.Claude"),
        new("eartrumpet", "EarTrumpet", Hulpmiddelen, "Volume per app regelen vanuit het systeemvak.", AppSource.Winget, "File-New-Project.EarTrumpet"),
    ];
}
