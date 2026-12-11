namespace Tai.App.ViewModels;

/// <summary>
/// Los delitos de la solicitud, que se eligen con el buscador del Código Penal sin salir de la
/// ventana que los pide. Se trabaja sobre una copia hasta que el usuario acepta.
/// </summary>
internal sealed class ChargesDatum : MissingDatum
{
    private readonly ChargeSelection _target;

    public ChargesDatum(string label, ChargeSelection target)
        : base(label)
    {
        _target = target;
        Charges.CopyFrom(target);
        Charges.Changed += (_, _) => Notify(nameof(IsFilled));
    }

    public ChargeSelection Charges { get; } = new();

    public override bool IsFilled => Charges.HasAny;

    public override void Apply() => _target.CopyFrom(Charges);
}
