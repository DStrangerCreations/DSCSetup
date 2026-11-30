using System.Windows.Markup;
using DSCSetup.Core;

namespace DSCSetup;

/// <summary>
/// XAML text in the current language: <c>Text="{l:T 'Install'}"</c>. The window is rebuilt when the
/// language changes, so a one-time lookup when it loads is enough.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string text) => Text = text;

    [ConstructorArgument("text")]
    public string Text { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => Lang.T(Text);
}

/// <summary>Remembers the chosen language (HKCU\Software\DSC\Setup, value "Language": "en" or "nl").</summary>
static class LanguageSetting
{
    const string Key = @"Software\DSC\Setup";

    public static bool LoadDutch()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue("Language") as string == "nl";
        }
        catch { return false; }
    }

    public static void Save(bool dutch)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key);
            k.SetValue("Language", dutch ? "nl" : "en");
        }
        catch { /* not being able to remember it is harmless */ }
    }
}
