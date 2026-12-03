using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The welcome the preview shows in place of a blank page while the view holds only a new, empty document: what the
/// app does, and the buttons to open a file or a folder.
/// </summary>
internal sealed partial class DocumentView
{
    private TextBlock _welcomeTypingHint = null!;

    /// <summary>Whether the preview shows the welcome rather than the document.</summary>
    internal bool ShowsWelcome => _welcome.IsVisible;

    private ScrollViewer CreateWelcome()
    {
        // The hint to start typing only makes sense while the editor shows.
        _welcomeTypingHint = Loc.Bind(
            AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
            TextBlock.TextProperty,
            nameof(Strings.Welcome_StartTyping));
        var openFile = Loc.Bind(new Button(), ContentProperty, nameof(Strings.Welcome_OpenFile));
        openFile.Classes.Add("accent");
        openFile.Click += (_, _) => _ = _window.OpenAsync();
        var openFolder = Loc.Bind(new Button(), ContentProperty, nameof(Strings.Welcome_OpenFolder));
        openFolder.Click += (_, _) => _ = _window.OpenFolderAsync();

        var editWithAi = Shortcuts.Display(Shortcuts.Command(Key.J));
        var features = new StackPanel
        {
            Spacing = AppTheme.Space4,
            Margin = new Thickness(0, AppTheme.Space4, 0, AppTheme.Space2),
            Children =
            {
                Feature(AppIcons.Eye, nameof(Strings.Welcome_ReadTitle), () => Loc.T(nameof(Strings.Welcome_ReadText))),
                Feature(AppIcons.PencilLine, nameof(Strings.Welcome_WriteTitle), () => Loc.T(nameof(Strings.Welcome_WriteText))),
                Feature(AppIcons.Sparkles, nameof(Strings.Welcome_AiTitle), () => Loc.F(nameof(Strings.Welcome_AiText), editWithAi)),
                Feature(AppIcons.FolderOpen, nameof(Strings.Welcome_FolderTitle), () => Loc.T(nameof(Strings.Welcome_FolderText))),
            },
        };

        var content = new StackPanel
        {
            MaxWidth = 520,
            Margin = new Thickness(AppTheme.Space4 * 2, AppTheme.Space4 * 3),
            Spacing = AppTheme.Space2,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Image { Source = AppTheme.AppIcon, Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Center },
                Loc.Bind(
                    new TextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center },
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Title)),
                Loc.Bind(
                    AppTheme.Secondary(new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Subtitle)),
                features,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = AppTheme.Space2,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { openFile, openFolder },
                },
                _welcomeTypingHint,
                new Border { Height = AppTheme.Space4 },
                Loc.Bind(
                    AppTheme.Secondary(new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }),
                    TextBlock.TextProperty,
                    nameof(Strings.Welcome_Star)),
                ProjectLinks.RepositoryButton(),
            },
        };
        return new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    }

    /// <summary>One of the app's features: an icon, a title and a line of text.</summary>
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="title">A key of <see cref="Strings"/>.</param>
    /// <param name="text">The text in the interface language, read again when the language changes.</param>
    private static Grid Feature(Geometry icon, string title, Func<string> text)
    {
        var glyph = new IconGlyph(icon, 20) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        TextElement.SetForeground(glyph, AppTheme.AccentForeground);
        var words = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Loc.Bind(new TextBlock { FontWeight = FontWeight.SemiBold }, TextBlock.TextProperty, title),
                Loc.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap }), TextBlock.TextProperty, text),
            },
        };
        Grid.SetColumn(words, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("32,*"), Children = { glyph, words } };
    }

    /// <summary>Shows the welcome while the view holds only a new, empty document, and the document otherwise.</summary>
    private void UpdateWelcome()
    {
        _welcome.IsVisible = IsBlank;
        _previewContent.IsVisible = !IsBlank;
        _welcomeTypingHint.IsVisible = _window.ViewMode != ViewMode.PreviewOnly;
    }

    /// <summary>Whether the welcome asks to start typing; for tests.</summary>
    internal bool WelcomeAsksToType => _welcomeTypingHint.IsVisible;
}
