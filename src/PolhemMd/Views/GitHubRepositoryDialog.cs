using Avalonia;
using Avalonia.Controls;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The desktop's window for <see cref="RepositoryPicker"/>, modal over a document window.</summary>
internal sealed class GitHubRepositoryDialog : Window
{
    public GitHubRepositoryDialog(IGitHubSession session, Func<GitHubClient> client)
    {
        Width = 460;
        Height = 480;
        MinHeight = 320;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        LocBindings.Bind(this, TitleProperty, nameof(Strings.Repository_Title));
        Picker = new RepositoryPicker(session, client) { Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1) };
        Picker.Finished += (_, _) => Close();
        Content = Picker;
        Opened += (_, _) => _ = Picker.LoadAsync();
    }

    /// <summary>What the window shows.</summary>
    public RepositoryPicker Picker { get; }

    /// <summary>
    /// Shows the dialog over <paramref name="owner"/>. Returns the repository picked, or <see langword="null"/> when it was
    /// cancelled; <paramref name="showSettings"/> is called when the user asked for the settings' Connections page.
    /// </summary>
    public static async Task<GitHubRepository?> ShowAsync(Window owner, IGitHubSession session, Func<GitHubClient> client, Action showSettings)
    {
        var dialog = new GitHubRepositoryDialog(session, client);
        await dialog.ShowDialog(owner);
        if (dialog.Picker.SettingsRequested)
        {
            showSettings();
        }
        return dialog.Picker.Result;
    }
}
