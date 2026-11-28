using System.Windows.Input;

namespace PolhemMd.Views;

/// <summary>An <see cref="ICommand"/> that runs an action, for key bindings.</summary>
internal sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
