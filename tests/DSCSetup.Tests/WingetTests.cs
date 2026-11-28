using DSCSetup.Core;

namespace DSCSetup.Tests;

public class WingetTests
{
    static AppItem App(string key) => AppCatalog.All.Single(a => a.Key == key);

    [Fact]
    public void Install_is_exact_silent_and_non_interactive()
    {
        var args = Winget.InstallArgs(App("steam"));
        Assert.Equal(["install", "--id", "Valve.Steam", "--exact", "--source", "winget"], args.Take(6));
        Assert.Contains("--silent", args);
        Assert.Contains("--accept-package-agreements", args);
        Assert.Contains("--disable-interactivity", args);
    }

    [Fact]
    public void Store_apps_use_the_msstore_source() =>
        Assert.Equal("msstore", Winget.InstallArgs(App("outlook"))[5]);

    [Theory]
    [InlineData(0, "Successfully installed", InstallResult.Installed)]
    [InlineData(0, "Found an existing package already installed.", InstallResult.AlreadyInstalled)]
    [InlineData(unchecked((int)0x8A150061), "", InstallResult.AlreadyInstalled)]
    [InlineData(unchecked((int)0x8A15002B), "", InstallResult.AlreadyInstalled)]
    [InlineData(1603, "Installer failed", InstallResult.Failed)]
    public void Exit_codes_are_interpreted(int code, string output, InstallResult expected) =>
        Assert.Equal(expected, Winget.Interpret(code, output));

    [Fact]
    public void Listed_means_exit_0_and_the_id_in_the_output()
    {
        var discord = App("discord");
        Assert.True(Winget.IsListed(discord, new(0, "Discord  Discord.Discord  1.0.9270  winget")));
        Assert.False(Winget.IsListed(discord, new(unchecked((int)0x8A150014), "No installed package found")));
    }

    [Fact]
    public void Export_json_is_parsed_into_package_ids()
    {
        const string json = """
        { "Sources": [
            { "Packages": [ { "PackageIdentifier": "Valve.Steam" }, { "PackageIdentifier": "Discord.Discord" } ],
              "SourceDetails": { "Name": "winget" } },
            { "Packages": [ { "PackageIdentifier": "9NRX63209R7B" } ], "SourceDetails": { "Name": "msstore" } } ] }
        """;
        var ids = Winget.ParseExport(json);
        Assert.Contains("valve.steam", ids);
        Assert.Contains("9NRX63209R7B", ids);
        Assert.Equal(3, ids.Count);
    }

    [Fact]
    public async Task Dry_run_does_not_download_or_start_anything()
    {
        var log = new List<string>();
        var fake = new FakeSystem();
        var installer = new AppInstaller(new DryRunSystem(fake, log.Add), log.Add);
        Assert.Equal(InstallResult.Installed, await installer.InstallAsync(App("jagex")));
        Assert.Equal(InstallResult.Installed, await installer.InstallAsync(App("discord")));
        Assert.Empty(fake.Commands); // nothing reached the (fake) system
        Assert.Contains(log, l => l.StartsWith("[proef] winget install --id Discord.Discord"));
        Assert.Contains(log, l => l.Contains("handtekening 'Jagex'"));
    }
}
