using DSCSetup.Core;

namespace DSCSetup.Tests;

public class LangTests
{
    [Fact]
    public void English_is_the_default_and_Dutch_is_looked_up()
    {
        Assert.Equal("Install", Lang.T("Install"));
        try
        {
            Lang.Dutch = true;
            Assert.Equal("Installeren", Lang.T("Install"));
            Assert.Equal("Discord installeren…", Lang.T("Installing {0}…", "Discord"));
            Assert.Equal("Not in the table", Lang.T("Not in the table"));
        }
        finally { Lang.Dutch = false; }
    }

    [Fact]
    public void Every_catalog_text_has_a_Dutch_translation()
    {
        var texts = AppCatalog.All.SelectMany(a => new[] { a.Category, a.Description })
            .Concat(TweakCatalog.All.SelectMany(t => new[] { t.Category, t.Name, t.Description }))
            .Distinct();
        try
        {
            Lang.Dutch = true;
            // names that are the same in both languages (brands, product names)
            string[] same = ["Gaming", "Privacy", "Solitaire Collection", "Tips", "Clipchamp", "Power Automate", "Cortana", "Microsoft To Do"];
            var missing = texts.Where(t => !same.Contains(t) && Lang.T(t) == t).ToList();
            Assert.Empty(missing);
        }
        finally { Lang.Dutch = false; }
    }
}
