using Avalonia.Platform.Storage;

namespace PolhemMd.Views;

/// <summary>
/// Where the shared views ask the user something and open links: a window on the desktop, the main view on a phone or in
/// the browser. Find the one a control is in with <see cref="DialogHostExtensions.FindDialogHost"/>, and ask through
/// <see cref="DialogHostExtensions"/>.
/// </summary>
internal interface IDialogHost
{
    /// <summary>Opens links and files with the system.</summary>
    ILauncher Launcher { get; }

    /// <summary>Shows the dialog over this host and waits for its answer.</summary>
    Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form);
}
