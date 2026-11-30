using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace DSCSetup.Core;

public enum Hive { CurrentUser, LocalMachine }

/// <summary>A registry value as read from the system.</summary>
public sealed record RegistryState(bool Exists, RegistryValueKind Kind, object? Value);

public sealed record ProcessResult(int ExitCode, string Output);

/// <summary>
/// Every read and every change to the system goes through this interface.
/// That gives us a dry-run mode (<see cref="DryRunSystem"/>), lets the tests use an
/// in-memory fake, and makes it impossible for a tweak to "sneak" a change past the log.
/// </summary>
public interface ISystemAccess
{
    bool IsDryRun { get; }
    RegistryState GetRegistry(Hive hive, string key, string name);
    void SetRegistry(Hive hive, string key, string name, object value, RegistryValueKind kind);
    void DeleteRegistryValue(Hive hive, string key, string name);
    void DeleteRegistryKey(Hive hive, string key);
    /// <summary>Runs a program. <paramref name="changesSystem"/> = false for read-only commands, which also run in dry-run mode.</summary>
    Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, bool changesSystem, Action<string>? onLine = null, CancellationToken ct = default);
}

/// <summary>The real thing: Windows registry and real processes.</summary>
public sealed class WindowsSystem : ISystemAccess
{
    public bool IsDryRun => false;

    static RegistryKey Root(Hive h) => h == Hive.LocalMachine ? Registry.LocalMachine : Registry.CurrentUser;

    public RegistryState GetRegistry(Hive hive, string key, string name)
    {
        using var k = Root(hive).OpenSubKey(key);
        if (k is null || !k.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return new(false, RegistryValueKind.None, null);
        return new(true, k.GetValueKind(name), k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
    }

    public void SetRegistry(Hive hive, string key, string name, object value, RegistryValueKind kind)
    {
        using var k = Root(hive).CreateSubKey(key, writable: true);
        k.SetValue(name, value, kind);
    }

    public void DeleteRegistryValue(Hive hive, string key, string name)
    {
        using var k = Root(hive).OpenSubKey(key, writable: true);
        k?.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteRegistryKey(Hive hive, string key) => Root(hive).DeleteSubKeyTree(key, throwOnMissingSubKey: false);

    public async Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, bool changesSystem, Action<string>? onLine = null, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a); // ArgumentList quotes safely – no string concatenation
        using var p = new Process { StartInfo = psi };
        var output = new StringBuilder();
        void Line(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            lock (output) output.AppendLine(s);
            onLine?.Invoke(s);
        }
        p.OutputDataReceived += (_, e) => Line(e.Data);
        p.ErrorDataReceived += (_, e) => Line(e.Data);
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        await p.WaitForExitAsync(ct);
        return new(p.ExitCode, output.ToString());
    }
}

/// <summary>
/// Dry-run mode: reads the real system (so statuses are correct) but only logs changes.
/// </summary>
public sealed class DryRunSystem(ISystemAccess inner, Action<string> log) : ISystemAccess
{
    public bool IsDryRun => true;
    public RegistryState GetRegistry(Hive hive, string key, string name) => inner.GetRegistry(hive, key, name);

    public void SetRegistry(Hive hive, string key, string name, object value, RegistryValueKind kind) =>
        log(Lang.T("[dry run] registry {0}\\{1} = {2} ({3})", Pad(hive, key), Naam(name), value, kind));

    public void DeleteRegistryValue(Hive hive, string key, string name) =>
        log(Lang.T("[dry run] delete registry value {0}\\{1}", Pad(hive, key), Naam(name)));

    public void DeleteRegistryKey(Hive hive, string key) => log(Lang.T("[dry run] delete registry key {0}", Pad(hive, key)));

    public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, bool changesSystem, Action<string>? onLine = null, CancellationToken ct = default)
    {
        if (!changesSystem) return inner.RunAsync(file, args, false, onLine, ct);
        log(Lang.T("[dry run] {0}", $"{file} {string.Join(' ', args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a))}"));
        return Task.FromResult(new ProcessResult(0, ""));
    }

    internal static string Pad(Hive h, string key) => (h == Hive.LocalMachine ? "HKLM\\" : "HKCU\\") + key;
    internal static string Naam(string name) => name.Length == 0 ? "(standaard)" : name;
}
