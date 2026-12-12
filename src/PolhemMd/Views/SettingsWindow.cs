using Avalonia.Controls;
using Avalonia.Layout;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>The desktop's settings window, which holds a <see cref="SettingsSheet"/>.</summary>
internal sealed class SettingsWindow : Window, IDialogHost
{
    public SettingsWindow(AppSession appSession)
    {
        LocBindings.Bind(this, TitleProperty, nameof(Strings.Settings_Title));
        Width = 680;
        Height = 620;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        List<(string Label, Control Control)> platformRows = [];
        if (appSession.DefaultApp is { } defaultApp)
        {
            platformRows.Add((nameof(Strings.Settings_DefaultApp), DefaultAppControl(defaultApp)));
        }
        Sheet = new SettingsSheet(appSession, platformRows);
        Sheet.CloseRequested += (_, _) => Close();
        Closed += (_, _) => Sheet.Detach();
        Content = Sheet;
        // Escape closes the window on every page, as Cancel does where the footer shows, so the button is not marked
        // IsCancel as well.
        Shortcuts.BindClose(this, escape: true);
    }

    /// <summary>What the window shows.</summary>
    public SettingsSheet Sheet { get; }

    /// <summary>
    /// Whether Polhem MD opens Markdown files, with a button to make it so. It is read again whenever the window comes
    /// back to the front, because the user may have changed it in the system's settings or dialog meanwhile.
    /// </summary>
    private StackPanel DefaultAppControl(Associations.IDefaultAppRegistration registration)
    {
        var isDefault = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Settings_DefaultApp_IsDefault));
        var other = LocBindings.Bind(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, TextBlock.TextProperty, nameof(Strings.Settings_DefaultApp_Other));
        var choose = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Choose));
        var confirm = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Confirm));
        var failed = SettingsLayout.Note(nameof(Strings.Settings_DefaultApp_Failed));
        choose.IsVisible = confirm.IsVisible = failed.IsVisible = false;
        MakeDefaultButton = LocBindings.Bind(new Button(), ContentProperty, nameof(Strings.Settings_DefaultApp_Make));
        void Show(bool shown)
        {
            IsDefaultApp = isDefault.IsVisible = shown;
            other.IsVisible = MakeDefaultButton.IsVisible = !shown;
            if (shown)
            {
                choose.IsVisible = confirm.IsVisible = failed.IsVisible = false;
            }
        }
        MakeDefaultButton.Click += async (_, _) =>
        {
            var result = registration.MakeDefault();
            Show(result == Associations.DefaultAppResult.Default);
            choose.IsVisible = result == Associations.DefaultAppResult.ChooseInSystemSettings;
            confirm.IsVisible = result == Associations.DefaultAppResult.ConfirmInSystemDialog;
            failed.IsVisible = result == Associations.DefaultAppResult.Failed;
            if (result == Associations.DefaultAppResult.ChooseInSystemSettings && registration.SystemSettingsPage is { } page)
            {
                await Launcher.LaunchUriAsync(page);
            }
        };
        Activated += (_, _) => Show(registration.IsDefault());
        Show(registration.IsDefault());
        return new StackPanel
        {
            Spacing = AppTheme.Space1,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space3, Children = { isDefault, other, MakeDefaultButton } },
                choose,
                confirm,
                failed,
            },
        };
    }

    /// <summary>The button that makes Polhem MD the default for Markdown files; for tests.</summary>
    internal Button? MakeDefaultButton { get; private set; }

    /// <summary>Whether the General page shows Polhem MD as the app that opens Markdown files; for tests.</summary>
    internal bool IsDefaultApp { get; private set; }

    /// <inheritdoc/>
    public Task<TResult> ShowAsync<TResult>(DialogForm<TResult> form) => DialogWindow.ShowAsync(this, form);
}
