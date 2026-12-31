using Specs.Core;

namespace Specs.ViewModels;

/// <summary>Una sección del menú lateral y cómo se ve su título.</summary>
public sealed class NavSection : ObservableObject
{
    public NavSection(string name, Action<string> toggle, Action<bool> all)
    {
        Name = name;
        ToggleCommand = new RelayCommand(() => toggle(name));
        FoldAllCommand = new RelayCommand(() => all(true));
        UnfoldAllCommand = new RelayCommand(() => all(false));
    }

    /// <summary>En español: se traduce al mostrarlo.</summary>
    public string Name { get; }
    public RelayCommand ToggleCommand { get; }
    public RelayCommand FoldAllCommand { get; }
    public RelayCommand UnfoldAllCommand { get; }
    public string FoldAllText => L.T("Plegar todas");
    public string UnfoldAllText => L.T("Desplegar todas");

    public bool CanFold { get; private set; }
    public bool IsFolded { get; private set; }
    /// <summary>Plegada y escondiendo la página abierta o el punto de versión nueva.</summary>
    public bool Highlight { get; private set; }
    public bool ShowDot { get; private set; }
    /// <summary>Plegada y con la página abierta adentro: el Tab entra al menú por este título.</summary>
    public bool IsTabStop { get; private set; }
    public string Sign => !CanFold ? "" : IsFolded ? "+" : "−";
    /// <summary>Lo que dice el lector de pantalla.</summary>
    public string Spoken => L.F(IsFolded ? "{0}, plegada" : "{0}, desplegada", L.T(Name));

    public void Show(bool canFold, bool folded, bool hasSelected, bool hasDot)
    {
        CanFold = canFold;
        IsFolded = folded;
        IsTabStop = folded && hasSelected;
        Highlight = NavRules.Highlight(folded, hasSelected, hasDot);
        ShowDot = folded && hasDot;
        OnPropertyChanged(string.Empty);
    }
}
