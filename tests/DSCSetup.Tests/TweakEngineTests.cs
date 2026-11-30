using DSCSetup.Core;
using Microsoft.Win32;

namespace DSCSetup.Tests;

public sealed class TweakEngineTests : IDisposable
{
    readonly string _backupFile = Path.Combine(Path.GetTempPath(), $"dscsetup-test-{Guid.NewGuid():N}.json");
    readonly FakeSystem _sys = new();
    readonly List<string> _log = [];
    readonly SystemSnapshot _leeg = new(new HashSet<string>(), null);

    const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    static Tweak T(string key) => TweakCatalog.All.Single(t => t.Key == key);
    TweakEngine Engine(ISystemAccess? sys = null) => new(sys ?? _sys, new BackupStore(_backupFile), _log.Add);

    public void Dispose() => File.Delete(_backupFile);

    [Fact]
    public async Task Apply_then_undo_restores_the_original_value()
    {
        _sys.Seed(Hive.CurrentUser, Advanced, "HideFileExt", 1);
        var e = Engine();
        Assert.Equal(TweakStatus.NietActief, e.GetStatus(T("extensies"), _leeg));

        await e.ApplyAsync(T("extensies"), _leeg);
        Assert.Equal(0, _sys.Value(Hive.CurrentUser, Advanced, "HideFileExt"));
        Assert.Equal(TweakStatus.Actief, e.GetStatus(T("extensies"), _leeg));

        await e.UndoAsync(T("extensies"));
        Assert.Equal(1, _sys.Value(Hive.CurrentUser, Advanced, "HideFileExt"));
    }

    [Fact]
    public async Task Undo_deletes_values_that_did_not_exist_before()
    {
        var e = Engine();
        await e.ApplyAsync(T("widgets"), _leeg);
        Assert.Equal(0, _sys.Value(Hive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests"));
        await e.UndoAsync(T("widgets"));
        Assert.Null(_sys.Value(Hive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests"));
    }

    [Fact]
    public async Task Applying_twice_keeps_the_real_original()
    {
        _sys.Seed(Hive.CurrentUser, Advanced, "Hidden", 2);
        var e = Engine();
        await e.ApplyAsync(T("verborgen"), _leeg);
        await e.ApplyAsync(T("verborgen"), _leeg); // second backup must not record "1" as the original
        await e.UndoAsync(T("verborgen"));
        Assert.Equal(2, _sys.Value(Hive.CurrentUser, Advanced, "Hidden"));
    }

    [Fact]
    public async Task Classic_context_menu_undo_removes_the_whole_key()
    {
        const string key = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        var e = Engine();
        await e.ApplyAsync(T("contextmenu"), _leeg);
        Assert.Equal("", _sys.Value(Hive.CurrentUser, key + @"\InprocServer32", ""));
        await e.UndoAsync(T("contextmenu"));
        Assert.DoesNotContain(_sys.Registry.Keys, k => k.Item2.StartsWith(key.ToLowerInvariant()));
    }

    [Fact]
    public async Task Service_tweak_disables_stops_and_restores()
    {
        const string svc = @"SYSTEM\CurrentControlSet\Services\DiagTrack";
        _sys.Seed(Hive.LocalMachine, svc, "Start", 2);
        var e = Engine();
        await e.ApplyAsync(T("telemetrie"), _leeg);
        Assert.Equal(4, _sys.Value(Hive.LocalMachine, svc, "Start"));
        Assert.Contains("sc.exe stop DiagTrack", _sys.Commands);
        await e.UndoAsync(T("telemetrie"));
        Assert.Equal(2, _sys.Value(Hive.LocalMachine, svc, "Start"));
    }

    [Fact]
    public async Task Power_plan_undo_returns_to_the_previous_plan()
    {
        var vorige = new SystemSnapshot(new HashSet<string>(), "11111111-2222-3333-4444-555555555555");
        var e = Engine();
        await e.ApplyAsync(T("energie"), vorige);
        Assert.Contains($"powercfg /setactive {PowerPlans.HighPerformance}", _sys.Commands);
        await e.UndoAsync(T("energie"));
        Assert.Contains("powercfg /setactive 11111111-2222-3333-4444-555555555555", _sys.Commands);
    }

    [Fact]
    public async Task App_removal_runs_powershell_and_is_reported_as_not_undoable()
    {
        var e = Engine();
        var nieuws = T("bloat-nieuws");
        Assert.Equal(TweakStatus.NietActief, e.GetStatus(nieuws, new(new HashSet<string> { "Microsoft.BingNews" }, null)));
        await e.ApplyAsync(nieuws, _leeg);
        Assert.Contains(_sys.Commands, c => c.StartsWith("powershell") && c.Contains("Remove-AppxPackage") && c.Contains("'Microsoft.BingNews'"));
        await e.UndoAsync(nieuws);
        Assert.Contains(_log, l => l.Contains("can't be undone automatically"));
    }

    [Fact]
    public async Task Dry_run_changes_nothing_and_writes_no_backup()
    {
        _sys.Seed(Hive.CurrentUser, Advanced, "HideFileExt", 1);
        var e = Engine(new DryRunSystem(_sys, _log.Add));
        await e.ApplyAsync(T("extensies"), _leeg);
        Assert.Equal(1, _sys.Value(Hive.CurrentUser, Advanced, "HideFileExt"));
        Assert.False(File.Exists(_backupFile));
        Assert.Contains(_log, l => l.StartsWith("[dry run] registry HKCU\\") && l.Contains("HideFileExt = 0"));
    }

    [Fact]
    public async Task Snapshot_parses_appx_names_and_the_active_power_plan()
    {
        _sys.Responses["powershell"] = new(0, "Microsoft.BingNews\r\nMicrosoft.WindowsStore\r\n");
        _sys.Responses["powercfg"] = new(0, "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)");
        var s = await Engine().ReadSnapshotAsync();
        Assert.Contains("microsoft.bingnews", s.AppxPackages);
        Assert.Equal(PowerPlans.Balanced, s.ActivePowerPlan);
    }

    [Fact]
    public void Mouse_tweak_writes_strings_not_numbers()
    {
        foreach (var r in T("muis").Actions.OfType<SetRegistry>())
            Assert.Equal(RegistryValueKind.String, r.Kind);
    }
}
