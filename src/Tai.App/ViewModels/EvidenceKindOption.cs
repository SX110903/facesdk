using System.Collections.ObjectModel;

namespace Tai.App.ViewModels;

/// <summary>
/// Una casilla de «Tipos de pruebas a presentar». Como en la web, marcarla añade una prueba de
/// ese tipo para detallarla y desmarcarla quita las que haya.
/// </summary>
internal sealed class EvidenceKindOption(string name, ObservableCollection<EvidenceViewModel> evidence) : Observable
{
    public string Name { get; } = name;

    public bool IsChecked
    {
        get => evidence.Any(item => item.Kind == Name);
        set
        {
            if (value == IsChecked)
            {
                return;
            }

            if (value)
            {
                evidence.Add(new EvidenceViewModel(Name));
                return;
            }

            foreach (var item in evidence.Where(item => item.Kind == Name).ToList())
            {
                evidence.Remove(item);
            }
        }
    }

    /// <summary>Las pruebas han cambiado por otro lado: la casilla vuelve a mirar si hay alguna de su tipo.</summary>
    public void Refresh() => Notify(nameof(IsChecked));
}
