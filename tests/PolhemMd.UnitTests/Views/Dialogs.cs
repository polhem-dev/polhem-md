using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PolhemMd.UnitTests.Views;

/// <summary>Finds and works the dialogs a window shows, in headless tests.</summary>
internal static class Dialogs
{
    /// <summary>Waits for the window to show a dialog, letting the work before it finish.</summary>
    public static async Task<Window> NextAsync(Window owner)
    {
        for (var i = 0; i < 400; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (owner.OwnedWindows.LastOrDefault(w => w.IsVisible) is { } dialog)
            {
                return dialog;
            }
            await Task.Delay(5);
        }
        throw new TimeoutException("No dialog showed.");
    }

    /// <summary>Waits until the window shows no dialog.</summary>
    public static async Task NoneAsync(Window owner)
    {
        for (var i = 0; i < 400 && owner.OwnedWindows.Any(w => w.IsVisible); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }
    }

    public static IEnumerable<T> All<T>(Avalonia.Visual root) => root.GetVisualDescendants().OfType<T>();

    public static Button Button(Avalonia.Visual dialog, string text) => All<Button>(dialog).Single(b => b.Content as string == text);

    public static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

    /// <summary>Clicks the dialog's button that says <paramref name="text"/>, and waits until it closed.</summary>
    public static async Task ClickAsync(Window owner, Window dialog, string text)
    {
        Click(Button(dialog, text));
        await NoneAsync(owner);
    }
}
