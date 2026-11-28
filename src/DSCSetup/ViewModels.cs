using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using DSCSetup.Core;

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

public sealed class AppVm(AppItem item) : Observable
{
    public AppItem Item { get; } = item;
    public string Name => Item.Name;
    public string Description => Item.Description;
    public string Bron => Item.Source switch { AppSource.MsStore => "Microsoft Store", AppSource.Direct => "Officiële download", _ => "winget" };

    bool _selected;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }

    string _status = "…";
    public string Status { get => _status; set { Set(ref _status, value); Changed(nameof(StatusKleur)); } }

    bool _installed;
    public bool Installed { get => _installed; set => Set(ref _installed, value); }

    public Brush StatusKleur => Status switch
    {
        "Geïnstalleerd" or "✓ Klaar" => Kleuren.Ok,
        "Bezig…" => Kleuren.Blue,
        "Mislukt" => Kleuren.Bad,
        _ => Kleuren.Soft,
    };
}

public sealed class TweakVm(Tweak tweak) : Observable
{
    public Tweak Tweak { get; } = tweak;
    public string Name => Tweak.Name;
    public string Description => Tweak.Description + (Tweak.Undoable ? "" : " Niet automatisch terug te zetten (wel opnieuw te installeren via de Store).");
    public string Niveau => Tweak.Level switch { TweakLevel.Aanbevolen => "Aanbevolen", TweakLevel.LetOp => "Let op", _ => "Optioneel" };
    public Brush NiveauKleur => Tweak.Level switch { TweakLevel.Aanbevolen => Kleuren.Ok, TweakLevel.LetOp => Kleuren.Warn, _ => Kleuren.Soft };

    bool _selected;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }

    TweakStatus? _status;
    public TweakStatus? Status { get => _status; set { Set(ref _status, value); Changed(nameof(StatusTekst)); Changed(nameof(StatusKleur)); } }
    public string StatusTekst => Status switch
    {
        TweakStatus.Actief => Tweak.Undoable ? "● Actief" : "● Verwijderd",
        TweakStatus.Gedeeltelijk => "◐ Gedeeltelijk",
        TweakStatus.NietActief => "○ Niet actief",
        _ => "…",
    };
    public Brush StatusKleur => Status switch { TweakStatus.Actief => Kleuren.Ok, TweakStatus.Gedeeltelijk => Kleuren.Warn, _ => Kleuren.Soft };
}

public sealed record Groep<T>(string Titel, IReadOnlyList<T> Items);
