using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Tai.Core.Penal;

namespace Tai.App.ViewModels;

/// <summary>
/// Los delitos de una solicitud y el buscador con el que se eligen del Código Penal. Es el mismo
/// en la ventana principal, en la ventana que pide lo que falta y en la propia solicitud.
/// </summary>
internal sealed class ChargeSelection : Observable
{
    private const int MaxMatches = 6;

    private string _search = string.Empty;
    private IReadOnlyList<PenalArticle> _matches = [];

    public ChargeSelection()
    {
        AddCommand = new DelegateCommand(parameter =>
        {
            if (parameter is PenalArticle article)
            {
                Add(article);
            }
        });
        RemoveCommand = new DelegateCommand(parameter =>
        {
            if (parameter is ChargeViewModel charge)
            {
                Remove(charge);
            }
        });
        AddByHandCommand = new DelegateCommand(AddByHand);
    }

    /// <summary>Ha cambiado la lista o lo escrito en alguno de sus delitos.</summary>
    public event EventHandler? Changed;

    /// <summary>De cuándo es la tabla en la que se busca, para decírselo a quien no encuentre un delito.</summary>
    public static string Source => "Código Penal consultado el " + PenalCode.ConsultedOn;

    public ObservableCollection<ChargeViewModel> Chosen { get; } = [];

    /// <summary>Lo que se escribe en el buscador: un nombre («robo») o un número («8.7»).</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (Set(ref _search, value ?? string.Empty))
            {
                UpdateMatches();
            }
        }
    }

    /// <summary>Los artículos que casan con lo escrito y aún no están elegidos.</summary>
    public IReadOnlyList<PenalArticle> Matches
    {
        get => _matches;
        private set
        {
            _matches = value;
            Notify(nameof(Matches));
            Notify(nameof(HasMatches));
            Notify(nameof(NothingFound));
        }
    }

    public bool HasMatches => _matches.Count > 0;

    /// <summary>Se ha escrito algo y el código que lleva Tai no lo trae: toca añadirlo a mano.</summary>
    public bool NothingFound => _search.Trim().Length > 0 && _matches.Count == 0;

    /// <summary>Hay al menos un delito de verdad; las filas en blanco no cuentan.</summary>
    public bool HasAny => Chosen.Any(charge => !charge.IsBlank);

    public ICommand AddCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand AddByHandCommand { get; }

    public void Add(PenalArticle article)
    {
        if (!IsChosen(article))
        {
            Append(ChargeViewModel.From(article));
        }

        Search = string.Empty;
    }

    /// <summary>Para Intro en el buscador: entra el primero de la lista.</summary>
    public void AddFirstMatch()
    {
        if (_matches.Count > 0)
        {
            Add(_matches[0]);
        }
    }

    /// <summary>Una fila para escribir el delito a mano, con lo buscado como nombre de partida.</summary>
    public void AddByHand()
    {
        Append(new ChargeViewModel(string.Empty, _search.Trim(), string.Empty));
        Search = string.Empty;
    }

    public void Remove(ChargeViewModel charge)
    {
        if (!Chosen.Remove(charge))
        {
            return;
        }

        charge.PropertyChanged -= OnChargeChanged;
        OnChosenChanged();
    }

    public void Clear()
    {
        while (Chosen.Count > 0)
        {
            Remove(Chosen[^1]);
        }

        Search = string.Empty;
    }

    /// <summary>Deja los mismos delitos que la otra selección, con copias propias.</summary>
    public void CopyFrom(ChargeSelection other)
    {
        var copies = other.Chosen.Select(charge => new ChargeViewModel(charge.Article, charge.Name, charge.Severity)).ToList();
        Clear();
        foreach (var copy in copies)
        {
            Append(copy);
        }
    }

    private void Append(ChargeViewModel charge)
    {
        charge.PropertyChanged += OnChargeChanged;
        Chosen.Add(charge);
        OnChosenChanged();
    }

    private void OnChargeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ChargeViewModel.Number))
        {
            Notify(nameof(HasAny));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnChosenChanged()
    {
        for (var i = 0; i < Chosen.Count; i++)
        {
            Chosen[i].Number = i + 1;
        }

        Notify(nameof(HasAny));
        UpdateMatches();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Se piden de más para que, quitados los ya elegidos, sigan saliendo los que caben.
    private void UpdateMatches() =>
        Matches = [.. PenalCode.Search(_search, MaxMatches + Chosen.Count).Where(article => !IsChosen(article)).Take(MaxMatches)];

    private bool IsChosen(PenalArticle article) => Chosen.Any(charge => charge.Article == article.Citation);
}
