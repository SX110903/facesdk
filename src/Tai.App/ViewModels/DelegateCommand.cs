using System.Windows.Input;

namespace Tai.App.ViewModels;

internal sealed class DelegateCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    public DelegateCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    // Una lambda async void: lo que falle dentro llega al manejador de excepciones de la ventana, no se pierde.
    public DelegateCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this((Action)(async () => await execute().ConfigureAwait(true)), canExecute)
    {
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => execute(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
