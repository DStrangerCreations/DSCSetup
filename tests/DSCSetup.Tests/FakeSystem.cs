using DSCSetup.Core;
using Microsoft.Win32;

namespace DSCSetup.Tests;

/// <summary>In-memory registry + recorded commands. Tests never touch the real system.</summary>
public sealed class FakeSystem : ISystemAccess
{
    public bool IsDryRun => false;
    public readonly Dictionary<(Hive, string, string), (object Value, RegistryValueKind Kind)> Registry = new();
    public readonly List<string> Commands = [];
    /// <summary>Output for read-only commands, by program name.</summary>
    public readonly Dictionary<string, ProcessResult> Responses = new(StringComparer.OrdinalIgnoreCase);

    static (Hive, string, string) K(Hive h, string key, string name) => (h, key.ToLowerInvariant(), name.ToLowerInvariant());

    public void Seed(Hive h, string key, string name, object value, RegistryValueKind kind = RegistryValueKind.DWord) => Registry[K(h, key, name)] = (value, kind);
    public object? Value(Hive h, string key, string name) => Registry.TryGetValue(K(h, key, name), out var v) ? v.Value : null;

    public RegistryState GetRegistry(Hive hive, string key, string name) =>
        Registry.TryGetValue(K(hive, key, name), out var v) ? new(true, v.Kind, v.Value) : new(false, RegistryValueKind.None, null);

    public void SetRegistry(Hive hive, string key, string name, object value, RegistryValueKind kind) => Registry[K(hive, key, name)] = (value, kind);
    public void DeleteRegistryValue(Hive hive, string key, string name) => Registry.Remove(K(hive, key, name));

    public void DeleteRegistryKey(Hive hive, string key)
    {
        var prefix = key.ToLowerInvariant();
        foreach (var k in Registry.Keys.Where(k => k.Item1 == hive && (k.Item2 == prefix || k.Item2.StartsWith(prefix + "\\"))).ToList()) Registry.Remove(k);
    }

    public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, bool changesSystem, Action<string>? onLine = null, CancellationToken ct = default)
    {
        Commands.Add($"{file} {string.Join(' ', args)}");
        return Task.FromResult(Responses.TryGetValue(file, out var r) ? r : new ProcessResult(0, ""));
    }
}
