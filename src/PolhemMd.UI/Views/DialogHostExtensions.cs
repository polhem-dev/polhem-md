using Avalonia;
using Avalonia.VisualTree;

namespace PolhemMd.Views;

/// <summary>Finds the <see cref="IDialogHost"/> a control is shown in.</summary>
internal static class DialogHostExtensions
{
    /// <summary>
    /// The nearest <see cref="IDialogHost"/> among the control and the controls it is in, or <see langword="null"/>
    /// while the control is not shown.
    /// </summary>
    public static IDialogHost? FindDialogHost(this Visual visual) =>
        visual as IDialogHost ?? visual.GetVisualAncestors().OfType<IDialogHost>().FirstOrDefault();
}
