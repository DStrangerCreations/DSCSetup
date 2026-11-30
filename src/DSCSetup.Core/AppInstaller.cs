namespace DSCSetup.Core;

public enum InstallResult { Installed, AlreadyInstalled, Failed, Cancelled }

/// <summary>Builds winget command lines and interprets their results (pure, unit-tested).</summary>
public static class Winget
{
    // winget exit codes we treat as "nothing to do, it's there"
    // 0x8A15002B APPINSTALLER_CLI_ERROR_UPDATE_NOT_APPLICABLE, 0x8A150061 package already installed
    static readonly HashSet<int> AlreadyThere = [unchecked((int)0x8A15002B), unchecked((int)0x8A150061)];

    public static string[] InstallArgs(AppItem app) =>
    [
        "install", "--id", app.Id, "--exact",
        "--source", app.Source == AppSource.MsStore ? "msstore" : "winget",
        "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity",
    ];

    public static string[] ListArgs(AppItem app) =>
    [
        "list", "--id", app.Id, "--exact", "--accept-source-agreements", "--disable-interactivity",
    ];

    public static InstallResult Interpret(int exitCode, string output)
    {
        if (exitCode == 0) return output.Contains("already installed", StringComparison.OrdinalIgnoreCase)
            ? InstallResult.AlreadyInstalled : InstallResult.Installed;
        if (AlreadyThere.Contains(exitCode)) return InstallResult.AlreadyInstalled;
        return InstallResult.Failed;
    }

    /// <summary>"winget list" exits with 0 and prints the id when the package is installed.</summary>
    public static bool IsListed(AppItem app, ProcessResult r) =>
        r.ExitCode == 0 && r.Output.Contains(app.Id, StringComparison.OrdinalIgnoreCase);

    public static string[] ExportArgs(string file) =>
        ["export", "--output", file, "--accept-source-agreements", "--disable-interactivity"];

    /// <summary>Package ids from a "winget export" JSON file (one call instead of one "winget list" per app).</summary>
    public static HashSet<string> ParseExport(string json)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("Sources", out var sources)) return ids;
        foreach (var source in sources.EnumerateArray())
            if (source.TryGetProperty("Packages", out var packages))
                foreach (var p in packages.EnumerateArray())
                    if (p.TryGetProperty("PackageIdentifier", out var id) && id.GetString() is { } s) ids.Add(s);
        return ids;
    }
}

/// <summary>Installs apps through winget, or – for vendors not on winget – a verified direct download.</summary>
public sealed class AppInstaller(ISystemAccess system, Action<string> log, HttpClient? http = null)
{
    readonly HttpClient _http = http ?? new HttpClient();

    public async Task<bool> IsInstalledAsync(AppItem app, CancellationToken ct = default)
    {
        if (app.Source == AppSource.Direct) return DirectInstalled(app);
        var r = await system.RunAsync("winget", Winget.ListArgs(app), changesSystem: false, ct: ct);
        return Winget.IsListed(app, r);
    }

    /// <summary>Which catalog apps are installed – one "winget export" (read-only) plus file checks for direct apps.</summary>
    public async Task<HashSet<string>> InstalledKeysAsync(IEnumerable<AppItem> apps, CancellationToken ct = default)
    {
        var file = Path.Combine(Path.GetTempPath(), $"dscsetup-export-{Guid.NewGuid():N}.json");
        HashSet<string> ids = [];
        try
        {
            await system.RunAsync("winget", Winget.ExportArgs(file), changesSystem: false, ct: ct);
            if (File.Exists(file)) ids = Winget.ParseExport(await File.ReadAllTextAsync(file, ct));
        }
        finally { File.Delete(file); }
        return apps.Where(a => a.Source == AppSource.Direct ? DirectInstalled(a) : ids.Contains(a.Id)).Select(a => a.Key).ToHashSet();
    }

    public async Task<InstallResult> InstallAsync(AppItem app, CancellationToken ct = default)
    {
        try
        {
            log(Lang.T("Installing {0}…", app.Name));
            if (app.Source == AppSource.Direct) return await InstallDirectAsync(app, ct);
            var r = await system.RunAsync("winget", Winget.InstallArgs(app), changesSystem: true,
                onLine: l => { if (!IsProgressNoise(l)) log("  " + l.Trim()); }, ct);
            var result = Winget.Interpret(r.ExitCode, r.Output);
            log(result switch
            {
                InstallResult.Installed when system.IsDryRun => Lang.T("✓ {0} would be installed now (dry run)", app.Name),
                InstallResult.Installed => Lang.T("✓ {0} installed", app.Name),
                InstallResult.AlreadyInstalled => Lang.T("✓ {0} was already installed", app.Name),
                _ => Lang.T("✗ {0} failed (winget code 0x{1:X8})", app.Name, r.ExitCode),
            });
            return result;
        }
        catch (OperationCanceledException) { log(Lang.T("– {0} cancelled", app.Name)); return InstallResult.Cancelled; }
        catch (Exception e) { log(Lang.T("✗ {0} failed: {1}", app.Name, e.Message)); return InstallResult.Failed; }
    }

    /// <summary>
    /// Direct download: HTTPS from the vendor, then the Authenticode signature must be valid
    /// AND signed by the expected vendor before anything is started. The vendor's own installer then opens.
    /// </summary>
    async Task<InstallResult> InstallDirectAsync(AppItem app, CancellationToken ct)
    {
        if (app.DownloadUrl is null || app.Signer is null || !app.DownloadUrl.StartsWith("https://", StringComparison.Ordinal))
            throw new InvalidOperationException(Lang.T("Direct download without an https address or signer"));
        if (system.IsDryRun)
        {
            log(Lang.T("[dry run] download {0}, check signature '{1}', start installer", app.DownloadUrl, app.Signer));
            return InstallResult.Installed;
        }
        var map = Path.Combine(Path.GetTempPath(), "DSCSetup");
        Directory.CreateDirectory(map);
        var bestand = Path.Combine(map, app.Id);
        log(Lang.T("  downloading from {0}…", new Uri(app.DownloadUrl).Host));
        await using (var s = await _http.GetStreamAsync(app.DownloadUrl, ct))
        await using (var f = File.Create(bestand)) await s.CopyToAsync(f, ct);

        if (!await SignedByAsync(bestand, app.Signer, ct))
        {
            File.Delete(bestand);
            log(Lang.T("✗ {0}: signature doesn't match – file deleted and not started", app.Name));
            return InstallResult.Failed;
        }
        log(Lang.T("  signature checked ✓ – the vendor's installer opens now"));
        var r = await system.RunAsync(bestand, [], changesSystem: true, ct: ct);
        log(r.ExitCode == 0 ? Lang.T("✓ {0} installed", app.Name) : Lang.T("✗ {0} stopped (code {1})", app.Name, r.ExitCode));
        return r.ExitCode == 0 ? InstallResult.Installed : InstallResult.Failed;
    }

    async Task<bool> SignedByAsync(string file, string signer, CancellationToken ct)
    {
        // The path is our own temp path + a catalog file name; single quotes are still escaped
        // for PowerShell, so a path can never break out of the string literal.
        var script = "param($p) $s = Get-AuthenticodeSignature -LiteralPath $p; \"$($s.Status)|$($s.SignerCertificate.Subject)\"";
        var r = await system.RunAsync("powershell", ["-NoProfile", "-NonInteractive", "-Command", $"& {{ {script} }} '{file.Replace("'", "''")}'"], changesSystem: false, ct: ct);
        var parts = r.Output.Trim().Split('|', 2);
        return parts.Length == 2 && parts[0] == "Valid" && parts[1].Contains(signer, StringComparison.OrdinalIgnoreCase);
    }

    static bool DirectInstalled(AppItem app) => app.Key switch
    {
        "jagex" => File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Jagex Launcher", "JagexLauncher.exe"))
                || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Jagex Launcher", "JagexLauncher.exe")),
        _ => false,
    };

    // winget draws progress bars with these characters; they make the log unreadable.
    static bool IsProgressNoise(string l) => l.Length < 3 || l.Contains('█') || l.Contains('▒') || l.Trim() is "-" or "\\" or "|" or "/";
}
