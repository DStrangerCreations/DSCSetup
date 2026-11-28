using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DSCSetup.Core;

namespace DSCSetup;

public partial class MainWindow : Window
{
    readonly WindowsSystem _echt = new();
    readonly List<AppVm> _apps = AppCatalog.All.Select(a => new AppVm(a)).ToList();
    readonly List<TweakVm> _tweaks = TweakCatalog.All.Select(t => new TweakVm(t)).ToList();
    readonly bool _beheerder = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    readonly string? _renderMap; // --render <folder>: draw every page to PNG and quit (for the README)
    bool _bezig;

    /// <summary>The real system, or the dry-run wrapper that only logs changes.</summary>
    ISystemAccess Systeem => Proef.IsChecked == true ? new DryRunSystem(_echt, Log) : _echt;
    TweakEngine Engine => new(Systeem, new BackupStore(BackupStore.DefaultPath), Log);

    public MainWindow()
    {
        InitializeComponent();
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "--render");
        if (i >= 0 && i + 1 < args.Length) _renderMap = args[i + 1];
        if (args.Contains("--proef") || _renderMap is not null) Proef.IsChecked = true;

        AppGroepen.ItemsSource = _apps.GroupBy(a => a.Item.Category).Select(g => new Groep<AppVm>(g.Key, g.ToList())).ToList();
        TweakGroepen.ItemsSource = _tweaks.GroupBy(t => t.Tweak.Category).Select(g => new Groep<TweakVm>(g.Key, g.ToList())).ToList();
        foreach (var a in _apps) a.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppVm.Selected)) WerkKnoppenBij(); };
        foreach (var t in _tweaks) t.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(TweakVm.Selected)) WerkKnoppenBij(); };

        SourceInitialized += (_, _) => DonkereTitelbalk();
        Loaded += async (_, _) =>
        {
            WerkBeheerderBij();
            Log($"DSC Setup {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} – {(_beheerder ? "als beheerder" : "zonder beheerdersrechten")}");
            await VernieuwAsync();
            if (_renderMap is not null) await RenderAllesAsync(_renderMap);
        };
    }

    /* ------------------------------------------------------------ status */

    async Task VernieuwAsync()
    {
        ZetStatus("Status van je pc lezen…", bezig: true);
        try
        {
            var lezer = new AppInstaller(_echt, _ => { }); // read-only
            var geinstalleerd = await lezer.InstalledKeysAsync(AppCatalog.All);
            foreach (var a in _apps)
            {
                a.Installed = geinstalleerd.Contains(a.Item.Key);
                a.Status = a.Installed ? "Geïnstalleerd" : "Niet geïnstalleerd";
            }
            var engine = new TweakEngine(_echt, new BackupStore(BackupStore.DefaultPath), _ => { });
            var snap = await engine.ReadSnapshotAsync();
            foreach (var t in _tweaks) t.Status = engine.GetStatus(t.Tweak, snap);
            ZetStatus($"{geinstalleerd.Count} van {_apps.Count} apps geïnstalleerd · {_tweaks.Count(t => t.Status == TweakStatus.Actief)} van {_tweaks.Count} aanpassingen actief.");
        }
        catch (Exception e) { ZetStatus("Status lezen mislukt: " + e.Message); Log("✗ " + e); }
        WerkKnoppenBij();
    }

    /* ------------------------------------------------------------ apps */

    async void Installeer(object sender, RoutedEventArgs e)
    {
        var lijst = _apps.Where(a => a.Selected).ToList();
        if (lijst.Count == 0 || _bezig) return;
        _bezig = true; WerkKnoppenBij();
        var installer = new AppInstaller(Systeem, Log);
        Voortgang.Maximum = lijst.Count; Voortgang.Value = 0;
        for (var n = 0; n < lijst.Count; n++)
        {
            var a = lijst[n];
            ZetStatus($"{a.Name} installeren ({n + 1} van {lijst.Count})…", bezig: true);
            a.Status = "Bezig…";
            var r = await installer.InstallAsync(a.Item);
            a.Status = r switch { InstallResult.Failed => "Mislukt", InstallResult.Cancelled => "Geannuleerd", _ => "✓ Klaar" };
            if (r is InstallResult.Installed or InstallResult.AlreadyInstalled) a.Selected = false;
            Voortgang.Value = n + 1;
        }
        var mislukt = lijst.Count(a => a.Status == "Mislukt");
        ZetStatus(mislukt == 0 ? $"✓ Klaar: {lijst.Count} app(s){(Systeem.IsDryRun ? " (proefmodus)" : "")}." : $"{mislukt} van {lijst.Count} mislukt – zie het logboek.");
        _bezig = false; WerkKnoppenBij();
    }

    void AppsAlles(object s, RoutedEventArgs e) { foreach (var a in _apps) a.Selected = !a.Installed; }
    void AppsNiets(object s, RoutedEventArgs e) { foreach (var a in _apps) a.Selected = false; }

    /* ------------------------------------------------------------ tweaks */

    void TweaksAanbevolen(object s, RoutedEventArgs e)
    {
        foreach (var t in _tweaks) t.Selected = t.Tweak.Level == TweakLevel.Aanbevolen && t.Status != TweakStatus.Actief;
    }

    async void Toepassen(object s, RoutedEventArgs e) => await TweaksAsync(terug: false);
    async void Terugdraaien(object s, RoutedEventArgs e) => await TweaksAsync(terug: true);

    async Task TweaksAsync(bool terug)
    {
        var lijst = _tweaks.Where(t => t.Selected).ToList();
        if (lijst.Count == 0 || _bezig) return;
        var nietTerug = lijst.Where(t => !terug && !t.Tweak.Undoable).Select(t => t.Name).ToList();
        if (nietTerug.Count > 0 && MessageBox.Show(this,
                $"Deze apps worden verwijderd en kunnen niet automatisch terug (wel opnieuw te installeren via de Microsoft Store):\n\n• {string.Join("\n• ", nietTerug)}\n\nDoorgaan?",
                "DSC Setup", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        _bezig = true; WerkKnoppenBij();
        var engine = Engine;
        try
        {
            if (Herstelpunt.IsChecked == true) { ZetStatus("Herstelpunt maken…", bezig: true); await engine.CreateRestorePointAsync(); }
            var snap = await engine.ReadSnapshotAsync();
            Voortgang.Maximum = lijst.Count; Voortgang.Value = 0;
            foreach (var t in lijst)
            {
                ZetStatus($"{(terug ? "Terugdraaien" : "Toepassen")}: {t.Name}…", bezig: true);
                try { if (terug) await engine.UndoAsync(t.Tweak); else await engine.ApplyAsync(t.Tweak, snap); }
                catch (Exception ex) { Log($"✗ {t.Name}: {ex.Message}"); }
                Voortgang.Value++;
            }
            foreach (var t in lijst) t.Selected = false;
            if (lijst.Any(t => t.Tweak.RestartExplorer)) Log("ℹ Herstart de Verkenner (knop in het logboek) of log opnieuw in om alles te zien.");
        }
        finally { _bezig = false; }
        await VernieuwAsync();
        ZetStatus($"✓ {lijst.Count} aanpassing(en) {(terug ? "teruggedraaid" : "toegepast")}{(Systeem.IsDryRun ? " (proefmodus – er is niets gewijzigd)" : "")}.");
    }

    async void VerkennerHerstarten(object s, RoutedEventArgs e)
    {
        var sys = Systeem;
        await sys.RunAsync("taskkill", ["/f", "/im", "explorer.exe"], true);
        if (!sys.IsDryRun) Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
        Log("Verkenner herstart");
    }

    /* ------------------------------------------------------------ admin */

    void WerkBeheerderBij()
    {
        // Filled chip exactly like .chip / .chip.warn in the CMS: neutral grey, or light yellow with dark-brown text
        AdminChip.BorderThickness = new Thickness(0);
        AdminChip.Padding = new Thickness(9, 3, 9, 3);
        AdminChip.Background = _beheerder ? (Brush)FindResource("Hover") : new SolidColorBrush(Color.FromRgb(0xFF, 0xF4, 0xCC));
        AdminTekst.Text = _beheerder ? "Beheerder" : "Geen beheerder";
        AdminTekst.Foreground = _beheerder ? (Brush)FindResource("Ink") : new SolidColorBrush(Color.FromRgb(0x6B, 0x52, 0x00));
        AdminKnop.Visibility = _beheerder ? Visibility.Collapsed : Visibility.Visible;
    }

    void HerstartAlsBeheerder(object s, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Close();
        }
        catch (System.ComponentModel.Win32Exception) { ZetStatus("Geannuleerd – zonder beheerdersrechten kun je Windows niet aanpassen."); }
    }

    /* ------------------------------------------------------------ UI helpers */

    void WerkKnoppenBij()
    {
        var apps = _apps.Count(a => a.Selected);
        var tweaks = _tweaks.Count(t => t.Selected);
        var magSysteem = _beheerder || Proef.IsChecked == true; // tweaks need admin, unless it's a dry run
        InstalleerKnop.Content = apps > 0 ? $"Installeren ({apps})" : "Installeren";
        InstalleerKnop.IsEnabled = apps > 0 && !_bezig;
        ToepasKnop.Content = tweaks > 0 ? $"Toepassen ({tweaks})" : "Toepassen";
        ToepasKnop.IsEnabled = TerugKnop.IsEnabled = tweaks > 0 && !_bezig && magSysteem;
        ToepasKnop.ToolTip = magSysteem ? null : "Herstart als beheerder om Windows aan te passen (of zet de proefmodus aan).";
    }

    void Proef_Changed(object s, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        Log(Proef.IsChecked == true ? "Proefmodus aan: er wordt niets gewijzigd." : "Proefmodus uit.");
        WerkKnoppenBij();
    }

    void Nav_Checked(object s, RoutedEventArgs e)
    {
        if (!IsInitialized || PaginaApps is null) return;
        Toon(s == NavApps ? 0 : s == NavTweaks ? 1 : 2);
    }

    void Toon(int pagina)
    {
        PaginaApps.Visibility = KnoppenApps.Visibility = pagina == 0 ? Visibility.Visible : Visibility.Collapsed;
        PaginaTweaks.Visibility = KnoppenTweaks.Visibility = pagina == 1 ? Visibility.Visible : Visibility.Collapsed;
        PaginaLog.Visibility = KnoppenLog.Visibility = pagina == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    void ZetStatus(string tekst, bool bezig = false)
    {
        Status.Text = tekst;
        Voortgang.Visibility = bezig ? Visibility.Visible : Visibility.Hidden;
        if (bezig && Voortgang.Maximum <= 1) Voortgang.IsIndeterminate = true; else Voortgang.IsIndeterminate = false;
    }

    void Log(string regel) => Dispatcher.Invoke(() =>
    {
        Logboek.AppendText($"{DateTime.Now:HH:mm:ss}  {regel}{Environment.NewLine}");
        Logboek.ScrollToEnd();
    });

    void KopieerLog(object s, RoutedEventArgs e) { Clipboard.SetText(Logboek.Text); ZetStatus("Logboek gekopieerd."); }

    /* ------------------------------------------------------------ dark title bar */

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    void DonkereTitelbalk()
    {
        var aan = 1; // DWMWA_USE_IMMERSIVE_DARK_MODE = 20 (Windows 10 20H1+)
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref aan, sizeof(int));
    }

    /* ------------------------------------------------------------ README screenshots */

    async Task RenderAllesAsync(string map)
    {
        Directory.CreateDirectory(map);
        // A realistic example selection for the pictures
        foreach (var a in _apps) a.Selected = !a.Installed && a.Item.Key is "steam" or "discord" or "minecraft";
        foreach (var t in _tweaks) t.Selected = t.Tweak.Key is "suggesties" or "bing" or "gamedvr";
        string[] namen = ["apps", "opschonen", "logboek"];
        for (var p = 0; p < 3; p++)
        {
            if (p == 2)
            {
                // Fill the log with a dry run of the example selection (render mode always runs in dry-run mode).
                Installeer(this, new RoutedEventArgs());
                while (_bezig) await Task.Delay(50);
                await TweaksAsync(terug: false);
            }
            (p == 0 ? NavApps : p == 1 ? NavTweaks : NavLog).IsChecked = true;
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var dpi = VisualTreeHelper.GetDpi(Root);
            var bmp = new RenderTargetBitmap((int)(Root.ActualWidth * dpi.DpiScaleX), (int)(Root.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            bmp.Render(Root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            await using var f = File.Create(Path.Combine(map, $"{namen[p]}.png"));
            enc.Save(f);
        }
        Close();
    }
}
