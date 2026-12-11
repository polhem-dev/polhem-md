using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// One kind of settings in the single-view UI. The pages that keep drafts, models and commands, have Save in the top
/// bar, as the desktop's settings window has its Save button on them; what is wrong shows above the content.
/// </summary>
internal sealed class SettingsKindPage : ContentPage
{
    private readonly MainView _main;
    private readonly SettingsEditor _editor;
    private readonly TextBlock _error;

    public SettingsKindPage(MainView main, SettingsEditor editor, SettingsPage page, string titleKey)
    {
        _main = main;
        _editor = editor;
        Kind = page;
        Header = MainView.PageTitle(Loc.T(titleKey));
        _error = AppTheme.Bind(
            new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 0, 0, AppTheme.Space3) },
            TextBlock.ForegroundProperty,
            AppTheme.ErrorText);
        var body = editor.Page(page);
        // The page's content may still sit on the page shown before, when the user went back and came here again.
        if (body.Parent is ContentControl previous)
        {
            previous.Content = null;
        }
        var content = new DockPanel { Margin = new Thickness(AppTheme.Space4) };
        DockPanel.SetDock(_error, Dock.Top);
        content.Children.Add(_error);
        content.Children.Add(new ContentControl { Content = body });
        // The model and command lists fill the page and scroll on their own; the other kinds scroll as a whole.
        Content = page is SettingsPage.Models or SettingsPage.Commands ? content : new ScrollViewer { Content = content };

        if (page is SettingsPage.Models or SettingsPage.Commands)
        {
            SaveButton = LocBindings.Bind(new Button { IsEnabled = editor.CanSave, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, AppTheme.Space2, 0) }, ContentProperty, nameof(Strings.Action_Save));
            SaveButton.Classes.Add("accent");
            SaveButton.Click += (_, _) => Save();
            editor.CanSaveChanged += OnCanSaveChanged;
            editor.KeysFailed += OnKeysFailed;
            NavigationPage.SetTopCommandBar(this, SaveButton);
        }
        editor.OnShown(page);
    }

    /// <summary>The kind of settings shown.</summary>
    internal SettingsPage Kind { get; }

    /// <summary>Save, on the pages that keep drafts.</summary>
    internal Button? SaveButton { get; }

    /// <summary>What is wrong, or <see langword="null"/> while nothing is shown.</summary>
    internal string? Error => _error.IsVisible ? _error.Text : null;

    protected override Type StyleKeyOverride => typeof(ContentPage);

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _editor.CanSaveChanged -= OnCanSaveChanged;
        _editor.KeysFailed -= OnKeysFailed;
    }

    private void OnCanSaveChanged(object? sender, EventArgs e)
    {
        if (SaveButton is not null)
        {
            SaveButton.IsEnabled = _editor.CanSave;
        }
    }

    private void OnKeysFailed(object? sender, string error) => ShowError(error);

    private void Save()
    {
        if (_editor.Save() is { } failure)
        {
            if (failure.Page == Kind)
            {
                ShowError(failure.Message);
            }
            else
            {
                // The other kind that keeps drafts is the one that is not complete; it opens with what is wrong.
                var title = failure.Page == SettingsPage.Models ? nameof(Strings.Page_Models) : nameof(Strings.Page_Commands);
                var other = new SettingsKindPage(_main, _editor, failure.Page, title);
                other.ShowError(failure.Message);
                _ = _main.Pages.ReplaceAsync(other);
            }
            return;
        }
        _ = _main.Pages.PopAsync();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }
}
