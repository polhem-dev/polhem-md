using System.Windows.Input;

namespace PolhemMd.Views;

/// <summary>An <see cref="ICommand"/> that runs an action, for key bindings.</summary>
internal sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        // The command can always run, so there is never a change to report.
        add { /* Nothing to subscribe to. */ }
        remove { /* Nothing to unsubscribe from. */ }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
