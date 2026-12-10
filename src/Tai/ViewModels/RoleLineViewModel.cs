using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.ViewModels;

internal sealed class RoleLineViewModel : Observable
{
    private static readonly TimeSpan CopiedFeedback = TimeSpan.FromSeconds(1.6);

    private readonly DispatcherTimer _copiedTimer;
    private readonly Action _copyFailed;
    private RoleLine _line;
    private bool _justCopied;

    public RoleLineViewModel(int number, RoleLine line, Action copyFailed)
    {
        Number = number;
        _line = line;
        _copyFailed = copyFailed;
        _copiedTimer = new DispatcherTimer { Interval = CopiedFeedback };
        _copiedTimer.Tick += (_, _) =>
        {
            _copiedTimer.Stop();
            JustCopied = false;
        };
        CopyCommand = new DelegateCommand(Copy, () => IsReady);
    }

    public int Number { get; }

    public string Shortcut => $"Ctrl+{Number}";

    public string Command => _line.Command;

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

    public DelegateCommand CopyCommand { get; }

    public void Update(RoleLine line)
    {
        _line = line;
        Notify(nameof(Command));
        Notify(nameof(Text));
        Notify(nameof(IsReady));
        Notify(nameof(Length));
        Notify(nameof(MissingHint));
    }

    public void Copy()
    {
        if (!IsReady)
        {
            return;
        }

        try
        {
            Clipboard.SetText(_line.ChatMessage);
        }
        catch (ExternalException)
        {
            _copyFailed();
            return;
        }

        JustCopied = true;
        _copiedTimer.Stop();
        _copiedTimer.Start();
    }
}
