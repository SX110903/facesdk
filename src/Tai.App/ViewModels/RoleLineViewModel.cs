using System.Runtime.InteropServices;
using Tai.App.Platform;
using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.App.ViewModels;

internal sealed class RoleLineViewModel : Observable
{
    private static readonly TimeSpan CopiedFeedback = TimeSpan.FromSeconds(1.6);

    private readonly IClipboardAccess _clipboard;
    private readonly Action _copyFailed;
    private RoleLine _line;
    private bool _justCopied;
    private bool _isNext;
    private int _copies;

    public RoleLineViewModel(int number, RoleLine line, IClipboardAccess clipboard, Action copyFailed)
    {
        Number = number;
        _line = line;
        _clipboard = clipboard;
        _copyFailed = copyFailed;
        CopyCommand = new DelegateCommand(CopyAsync, () => IsReady);
    }

    public event EventHandler? Copied;

    public int Number { get; }

    public string Shortcut => $"Ctrl+{Number}";

    public string Command => _line.Command;

    public bool IsDo => _line.Command == "/do";

    public string Text => _line.Text;

    public bool IsReady => _line.IsReady;

    public int Length => _line.ChatMessage.Length;

    public string? MissingHint => IsReady
        ? null
        : "Falta " + string.Join(", ", _line.Missing.Select(FichaFields.Describe)) + ".";

    public bool JustCopied
    {
        get => _justCopied;
        private set => Set(ref _justCopied, value);
    }

    /// <summary>El siguiente que toca copiar: su botón es el protagonista hasta que se copie.</summary>
    public bool IsNext
    {
        get => _isNext;
        set => Set(ref _isNext, value);
    }

    public DelegateCommand CopyCommand { get; }

    public void Update(RoleLine line)
    {
        _line = line;
        Notify(nameof(Command));
        Notify(nameof(IsDo));
        Notify(nameof(Text));
        Notify(nameof(IsReady));
        Notify(nameof(Length));
        Notify(nameof(MissingHint));
        CopyCommand.RaiseCanExecuteChanged();
    }

    public async Task CopyAsync()
    {
        if (!IsReady)
        {
            return;
        }

        try
        {
            await _clipboard.SetTextAsync(_line.ChatMessage).ConfigureAwait(true);
        }
        catch (ExternalException)
        {
            _copyFailed();
            return;
        }

        Copied?.Invoke(this, EventArgs.Empty);
        _ = ShowCopiedAsync();
    }

    // Si se copia otra vez antes de que pase el tiempo, la confirmación se alarga en vez de parpadear.
    private async Task ShowCopiedAsync()
    {
        var copy = ++_copies;
        JustCopied = true;
        await Task.Delay(CopiedFeedback).ConfigureAwait(true);
        if (copy == _copies)
        {
            JustCopied = false;
        }
    }
}
