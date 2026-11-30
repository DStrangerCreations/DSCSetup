using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DSCSetup.Core;

public enum TweakStatus { Actief, NietActief, Gedeeltelijk }

/// <summary>Things that need a (read-only) command to find out; read once per refresh.</summary>
public sealed record SystemSnapshot(IReadOnlySet<string> AppxPackages, string? ActivePowerPlan);

/// <summary>The value a registry entry had before we changed it.</summary>
public sealed record RegistryBackup(Hive Hive, string Key, string Name, bool Existed, RegistryValueKind Kind, string? Value);

public sealed record TweakBackup(List<RegistryBackup> Registry, string? PowerPlan);

/// <summary>
/// Remembers the original values per tweak (JSON in %LocalAppData%\DSCSetup), so "Terugdraaien"
/// restores exactly what was there – not what we assume Windows' default is.
/// The first backup wins: applying a tweak twice never overwrites the real original.
/// </summary>
public sealed class BackupStore(string path)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    Dictionary<string, TweakBackup>? _data;

    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DSCSetup", "backup.json");

    Dictionary<string, TweakBackup> Data => _data ??= File.Exists(path)
        ? JsonSerializer.Deserialize<Dictionary<string, TweakBackup>>(File.ReadAllText(path)) ?? []
        : [];

    public TweakBackup? Get(string tweak) => Data.GetValueOrDefault(tweak);
    public void Set(string tweak, TweakBackup b) { Data[tweak] = b; Save(); }
    public void Remove(string tweak) { if (Data.Remove(tweak)) Save(); }

    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(Data, Json));
    }
}

public sealed partial class TweakEngine(ISystemAccess sys, BackupStore backups, Action<string> log)
{
    const string Services = @"SYSTEM\CurrentControlSet\Services";

    [GeneratedRegex("^[A-Za-z0-9.]+$")] private static partial Regex PackageName();
    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")] private static partial Regex Guid();

    /* -------------------------------------------------- status */

    public async Task<SystemSnapshot> ReadSnapshotAsync(CancellationToken ct = default)
    {
        var appx = await sys.RunAsync("powershell", ["-NoProfile", "-NonInteractive", "-Command", "Get-AppxPackage | Select-Object -ExpandProperty Name"], false, ct: ct);
        var plan = await sys.RunAsync("powercfg", ["/getactivescheme"], false, ct: ct);
        var pakketten = appx.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new(pakketten, Guid().Match(plan.Output) is { Success: true } m ? m.Value.ToLowerInvariant() : null);
    }

    public TweakStatus GetStatus(Tweak t, SystemSnapshot s)
    {
        var aan = t.Actions.Select(a => IsApplied(a, s)).ToList();
        return aan.All(x => x) ? TweakStatus.Actief : aan.Any(x => x) ? TweakStatus.Gedeeltelijk : TweakStatus.NietActief;
    }

    bool IsApplied(TweakAction a, SystemSnapshot s) => a switch
    {
        SetRegistry r => Same(sys.GetRegistry(r.Hive, r.Key, r.Name), r.Value),
        SetServiceStart sv => ServiceStart(sv.Service) is not int start || start == sv.Start, // service missing = nothing to do
        RemoveAppx x => !s.AppxPackages.Contains(x.Package),
        SetPowerPlan p => string.Equals(s.ActivePowerPlan, p.SchemeGuid, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    static bool Same(RegistryState st, object wanted) => st.Exists && Convert.ToString(st.Value) == Convert.ToString(wanted);

    int? ServiceStart(string service)
    {
        var st = sys.GetRegistry(Hive.LocalMachine, $@"{Services}\{service}", "Start");
        return st.Exists && st.Value is int i ? i : null;
    }

    /* -------------------------------------------------- apply */

    public async Task ApplyAsync(Tweak t, SystemSnapshot s, CancellationToken ct = default)
    {
        log($"▶ {Lang.T(t.Name)}");
        // Back up first (only if we don't already have the original), never in dry-run mode.
        if (!sys.IsDryRun && backups.Get(t.Key) is null) backups.Set(t.Key, Snapshot(t, s));

        foreach (var a in t.Actions)
        {
            ct.ThrowIfCancellationRequested();
            switch (a)
            {
                case SetRegistry r:
                    sys.SetRegistry(r.Hive, r.Key, r.Name, r.Value, r.Kind);
                    break;
                case SetServiceStart sv when ServiceStart(sv.Service) is not null:
                    sys.SetRegistry(Hive.LocalMachine, $@"{Services}\{sv.Service}", "Start", sv.Start, RegistryValueKind.DWord);
                    if (sv.Start == 4) await sys.RunAsync("sc.exe", ["stop", sv.Service], true, ct: ct);
                    break;
                case RemoveAppx x:
                    await RemoveAppxAsync(x.Package, ct);
                    break;
                case SetPowerPlan p:
                    var r2 = await sys.RunAsync("powercfg", ["/setactive", p.SchemeGuid], true, ct: ct);
                    if (r2.ExitCode != 0) log(Lang.T("  this power plan doesn't exist on this PC – skipped"));
                    break;
            }
        }
        log(sys.IsDryRun ? Lang.T("✓ {0} (dry run – nothing changed)", Lang.T(t.Name)) : $"✓ {Lang.T(t.Name)}");
    }

    async Task RemoveAppxAsync(string package, CancellationToken ct)
    {
        if (!PackageName().IsMatch(package)) throw new ArgumentException(Lang.T("Invalid package name: {0}", package));
        // For the current user, all users and new accounts (provisioned).
        var script = $"Get-AppxPackage -AllUsers -Name '{package}' | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue; " +
                     $"Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq '{package}' | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null";
        await sys.RunAsync("powershell", ["-NoProfile", "-NonInteractive", "-Command", script], true, ct: ct);
    }

    TweakBackup Snapshot(Tweak t, SystemSnapshot s)
    {
        var reg = new List<RegistryBackup>();
        void Keep(Hive h, string key, string name)
        {
            var st = sys.GetRegistry(h, key, name);
            reg.Add(new(h, key, name, st.Exists, st.Kind, st.Exists ? Convert.ToString(st.Value) : null));
        }
        foreach (var a in t.Actions)
        {
            if (a is SetRegistry r) Keep(r.Hive, r.Key, r.Name);
            if (a is SetServiceStart sv) Keep(Hive.LocalMachine, $@"{Services}\{sv.Service}", "Start");
        }
        return new(reg, t.Actions.Any(a => a is SetPowerPlan) ? s.ActivePowerPlan : null);
    }

    /* -------------------------------------------------- undo */

    public async Task UndoAsync(Tweak t, CancellationToken ct = default)
    {
        if (!t.Undoable) { log(Lang.T("– {0}: can't be undone automatically – reinstall the app from the Microsoft Store", Lang.T(t.Name))); return; }
        log($"↶ {Lang.T(t.Name)}");
        var b = backups.Get(t.Key);
        foreach (var a in t.Actions)
        {
            switch (a)
            {
                case SetRegistry r:
                    var oud = b?.Registry.FirstOrDefault(x => x.Hive == r.Hive && x.Key == r.Key && x.Name == r.Name);
                    if (oud is not null) Restore(oud, r.UndoDeleteKey);
                    else if (r.UndoDeleteKey is not null) sys.DeleteRegistryKey(r.Hive, r.UndoDeleteKey);
                    else if (r.Default is null) sys.DeleteRegistryValue(r.Hive, r.Key, r.Name);
                    else sys.SetRegistry(r.Hive, r.Key, r.Name, r.Default, r.Kind);
                    break;
                case SetServiceStart sv when ServiceStart(sv.Service) is not null:
                    var start = b?.Registry.FirstOrDefault(x => x.Key.EndsWith($@"\{sv.Service}", StringComparison.OrdinalIgnoreCase));
                    sys.SetRegistry(Hive.LocalMachine, $@"{Services}\{sv.Service}", "Start",
                        start is { Existed: true, Value: not null } ? int.Parse(start.Value) : sv.DefaultStart, RegistryValueKind.DWord);
                    break;
                case SetPowerPlan:
                    await sys.RunAsync("powercfg", ["/setactive", b?.PowerPlan ?? PowerPlans.Balanced], true, ct: ct);
                    break;
            }
        }
        if (!sys.IsDryRun) backups.Remove(t.Key);
        log(sys.IsDryRun ? Lang.T("✓ {0} would be undone (dry run)", Lang.T(t.Name)) : Lang.T("✓ {0} undone", Lang.T(t.Name)));
    }

    void Restore(RegistryBackup o, string? undoDeleteKey)
    {
        if (!o.Existed)
        {
            if (undoDeleteKey is not null) sys.DeleteRegistryKey(o.Hive, undoDeleteKey);
            else sys.DeleteRegistryValue(o.Hive, o.Key, o.Name);
            return;
        }
        object value = o.Kind switch
        {
            RegistryValueKind.DWord => int.Parse(o.Value ?? "0"),
            RegistryValueKind.QWord => long.Parse(o.Value ?? "0"),
            _ => o.Value ?? "",
        };
        sys.SetRegistry(o.Hive, o.Key, o.Name, value, o.Kind);
    }

    /* -------------------------------------------------- restore point */

    /// <summary>Windows allows one restore point per 24 hours by default; a failure is reported, not fatal.</summary>
    public async Task<bool> CreateRestorePointAsync(CancellationToken ct = default)
    {
        log(Lang.T("Creating a restore point…"));
        var r = await sys.RunAsync("powershell", ["-NoProfile", "-NonInteractive", "-Command",
            "Checkpoint-Computer -Description 'DSC Setup' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop"], true, ct: ct);
        log(Lang.T(sys.IsDryRun ? "✓ A restore point would be created now (dry run)" : r.ExitCode == 0 ? "✓ Restore point created" : "⚠ No restore point created (System Protection is off, or one was already made today)"));
        return r.ExitCode == 0;
    }
}
