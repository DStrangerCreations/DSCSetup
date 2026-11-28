using DSCSetup.Core;

namespace DSCSetup.Tests;

public class CatalogTests
{
    [Fact]
    public void App_keys_and_ids_are_unique()
    {
        Assert.Equal(AppCatalog.All.Count, AppCatalog.All.Select(a => a.Key).Distinct().Count());
        Assert.Equal(AppCatalog.All.Count, AppCatalog.All.Select(a => a.Id).Distinct().Count());
    }

    [Fact]
    public void Direct_downloads_use_https_and_require_a_signer()
    {
        foreach (var a in AppCatalog.All.Where(a => a.Source == AppSource.Direct))
        {
            Assert.StartsWith("https://", a.DownloadUrl);
            Assert.False(string.IsNullOrWhiteSpace(a.Signer));
        }
    }

    [Fact]
    public void Tweak_keys_are_unique() =>
        Assert.Equal(TweakCatalog.All.Count, TweakCatalog.All.Select(t => t.Key).Distinct().Count());

    // Guard rails: these must never end up in the catalog.
    [Theory]
    [InlineData("Windows Defender")]
    [InlineData("EnableLUA")]          // UAC
    [InlineData("WindowsUpdate")]
    [InlineData("SmartScreen")]
    [InlineData("WindowsFirewall")]
    public void No_tweak_touches_security_settings(string forbidden)
    {
        foreach (var r in TweakCatalog.All.SelectMany(t => t.Actions).OfType<SetRegistry>())
        {
            Assert.DoesNotContain(forbidden, r.Key, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(forbidden, r.Name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("Microsoft.WindowsStore")]
    [InlineData("Microsoft.DesktopAppInstaller")] // winget itself
    [InlineData("Microsoft.Xbox")]                // Xbox identity: needed for Minecraft
    [InlineData("Microsoft.GamingServices")]
    public void Essential_packages_are_never_removed(string prefix) =>
        Assert.DoesNotContain(TweakCatalog.All.SelectMany(t => t.Actions).OfType<RemoveAppx>(),
            x => x.Package.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Only_app_removals_are_not_undoable()
    {
        foreach (var t in TweakCatalog.All)
            Assert.Equal(!t.Actions.Any(a => a is RemoveAppx), t.Undoable);
    }
}
