using System.Windows.Input;

namespace GpuStick.App;

/// <summary>A button's action that is always available.</summary>
/// <param name="action">What the button does. Gets the parameter of the button.</param>
internal sealed class Command(Action<object> action) : ICommand
{
    /// <inheritdoc />
    public event EventHandler CanExecuteChanged
    {
        add
        {
            // Never raised: the action is always available.
        }

        remove
        {
            // Never raised: the action is always available.
        }
    }

    /// <inheritdoc />
    public bool CanExecute(object parameter) => true;

    /// <inheritdoc />
    public void Execute(object parameter) => action(parameter);
}
