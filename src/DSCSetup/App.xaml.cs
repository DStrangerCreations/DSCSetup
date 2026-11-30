using System.Windows;
using DSCSetup.Core;

namespace DSCSetup;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // English unless the user picked Dutch before; --lang en|nl overrides it (e.g. for README screenshots)
        var i = Array.IndexOf(e.Args, "--lang");
        Lang.Dutch = i >= 0 && i + 1 < e.Args.Length ? e.Args[i + 1] == "nl" : LanguageSetting.LoadDutch();
        base.OnStartup(e);
    }
}
