using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using DSCSetup.Core;
using static DSCSetup.Core.Lang;

namespace DSCSetup;

/// <summary>Tiny INotifyPropertyChanged base – no MVVM framework needed for one window.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
    }
    protected void Changed(string name) => PropertyChanged?.Invoke(this, new(name));
}

static class Kleuren
{
    static SolidColorBrush B(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!; b.Freeze(); return b; }
    public static readonly SolidColorBrush Ok = B("#5DFF9B"), Warn = B("#FF9F0A"), Bad = B("#FF6B5E"), Soft = B("#A6ABC8"), Blue = B("#4DB3FF");
}

/// <summary>What the app card shows under the description.</summary>
public enum AppState { Unknown, Installed, NotInstalled, Busy, Done, Failed, Cancelled }

public sealed class AppVm(AppItem item) : Observable
{
    public AppItem Item { get; } = item;
    public string Name => Item.Name;
    public string Description => T(Item.Description);
    public string Bron => Item.Source switch { AppSource.MsStore => "Microsoft Store", AppSource.Direct => T("Official download"), _ => "winget" };

    bool _selected;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }

    AppState _state;
    public AppState State { get => _state; set { Set(ref _state, value); Changed(nameof(Status)); Changed(nameof(StatusKleur)); } }

    public string Status => State switch
    {
        AppState.Installed => T("Installed"),
        AppState.NotInstalled => T("Not installed"),
        AppState.Busy => T("Working…"),
        AppState.Done => T("✓ Done"),
        AppState.Failed => T("Failed"),
        AppState.Cancelled => T("Cancelled"),
        _ => "…",
    };

    bool _installed;
    public bool Installed { get => _installed; set => Set(ref _installed, value); }

    public Brush StatusKleur => State switch
    {
        AppState.Installed or AppState.Done => Kleuren.Ok,
        AppState.Busy => Kleuren.Blue,
        AppState.Failed => Kleuren.Bad,
        _ => Kleuren.Soft,
    };
}

public sealed class TweakVm(Tweak tweak) : Observable
{
    public Tweak Tweak { get; } = tweak;
    public string Name => T(Tweak.Name);
    public string Description => T(Tweak.Description) + (Tweak.Undoable ? "" : T(" Can't be undone automatically (you can reinstall it from the Store)."));
    public string Niveau => T(Tweak.Level switch { TweakLevel.Aanbevolen => "Recommended", TweakLevel.LetOp => "Caution", _ => "Optional" });
    public Brush NiveauKleur => Tweak.Level switch { TweakLevel.Aanbevolen => Kleuren.Ok, TweakLevel.LetOp => Kleuren.Warn, _ => Kleuren.Soft };

    bool _selected;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }

    TweakStatus? _status;
    public TweakStatus? Status { get => _status; set { Set(ref _status, value); Changed(nameof(StatusTekst)); Changed(nameof(StatusKleur)); } }
    public string StatusTekst => Status switch
    {
        TweakStatus.Actief => T(Tweak.Undoable ? "● Active" : "● Removed"),
        TweakStatus.Gedeeltelijk => T("◐ Partly"),
        TweakStatus.NietActief => T("○ Not active"),
        _ => "…",
    };
    public Brush StatusKleur => Status switch { TweakStatus.Actief => Kleuren.Ok, TweakStatus.Gedeeltelijk => Kleuren.Warn, _ => Kleuren.Soft };
}

public sealed record Groep<T>(string Titel, IReadOnlyList<T> Items);
