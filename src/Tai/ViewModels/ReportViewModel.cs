using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Tai.Core.Fichas;
using Tai.Core.Informes;
using Tai.Core.Ocr;
using Tai.Input;
using Tai.Settings;

namespace Tai.ViewModels;

/// <summary>
/// El Informe TI en fiscalia-documento. Aquí solo se escribe lo que la ficha no dice; quién
/// firma y quién lo pide se recuerdan de una vez para otra.
/// </summary>
internal sealed class ReportViewModel : Observable
{
    private readonly SettingsSession _settings;
    private readonly Func<Ficha> _currentFicha;
    private readonly Action<string, StatusKind> _showStatus;

    private string _ticket = string.Empty;
    private string _match = string.Empty;
    private string _rolesLink = string.Empty;
    private byte[]? _capture;
    private Box? _photo;

    public ReportViewModel(SettingsSession settings, Func<Ficha> currentFicha, Action<string, StatusKind> showStatus)
    {
        _settings = settings;
        _currentFicha = currentFicha;
        _showStatus = showStatus;
        OpenCommand = new DelegateCommand(Open);
    }

    public string Agent
    {
        get => _settings.Current.Agent;
        set => Remember(_settings.Current with { Agent = value ?? string.Empty }, nameof(Agent));
    }

    public string Requester
    {
        get => _settings.Current.Requester;
        set => Remember(_settings.Current with { Requester = value ?? string.Empty }, nameof(Requester));
    }

    public bool NeedsAgent => Agent.Trim().Length == 0;

    public string Ticket
    {
        get => _ticket;
        set => Set(ref _ticket, value ?? string.Empty);
    }

    public string Match
    {
        get => _match;
        set => Set(ref _match, value ?? string.Empty);
    }

    public string RolesLink
    {
        get => _rolesLink;
        set => Set(ref _rolesLink, value ?? string.Empty);
    }

    public ICommand OpenCommand { get; }

    /// <summary>La captura leída y dónde está su foto, para recortarla al abrir el informe.</summary>
    public void UseCapture(byte[] capture, Box? photo)
    {
        _capture = capture;
        _photo = photo;
    }

    private void Remember(UserSettings changed, string property)
    {
        if (changed == _settings.Current)
        {
            return;
        }

        if (!_settings.Update(_ => changed))
        {
            _showStatus("No he podido guardar tus datos; se usarán hasta que cierres Tai.", StatusKind.Warning);
        }

        Notify(property);
        Notify(nameof(NeedsAgent));
    }

    private void Open()
    {
        var input = new ReportInput(Ticket, Agent, Requester, Match, RolesLink);
        var link = TiReport.Link(TiReport.DefaultWeb, _currentFicha(), input);
        var photoCopied = TryCopyPhoto();

        try
        {
            Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            _showStatus("No he podido abrir el navegador. Comprueba que tienes uno predeterminado.", StatusKind.Error);
            return;
        }

        _showStatus(
            photoCopied
                ? "Informe abierto en el navegador. La foto de la ficha está copiada: pégala en el informe con Ctrl+V."
                : "Informe abierto en el navegador con los datos de la ficha.",
            StatusKind.Success);
    }

    private bool TryCopyPhoto()
    {
        if (_capture is null || _photo is not { } photo || !_currentFicha().PhotoLoaded)
        {
            return false;
        }

        try
        {
            FacePhoto.CopyToClipboard(FacePhoto.Crop(_capture, photo));
            return true;
        }
        catch (Exception e) when (e is ExternalException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }
}
