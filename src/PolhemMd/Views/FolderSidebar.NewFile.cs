using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PolhemMd.Folders;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// New File in the explorer: a box to name the file in, which creates it in the folder, on this computer or on Google
/// Drive, and opens it.
/// </summary>
internal sealed partial class FolderSidebar
{
    private TextBox _newFileName = null!;
    private TextBlock _newFileError = null!;

    /// <summary>New File created a file, to be opened for writing in it.</summary>
    public event EventHandler<string>? FileCreated;

    /// <summary>Creates the box New File names the file in, with the line that says what is wrong with the name.</summary>
    private StackPanel CreateNewFilePanel()
    {
        _newFileName = LocBindings.Bind(new TextBox { FontSize = 12 }, TextBox.PlaceholderTextProperty, nameof(Strings.Sidebar_NewFilePlaceholder));
        _newFileName.KeyDown += OnNewFileKeyDown;
        _newFileName.LostFocus += (_, _) => EndNewFile();
        _newFileError = AppTheme.Bind(new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        return new StackPanel
        {
            Spacing = AppTheme.Space1,
            Margin = new Thickness(AppTheme.Space2, 0, AppTheme.Space2, AppTheme.Space2),
            IsVisible = false,
            Children = { _newFileName, _newFileError },
        };
    }

    /// <summary>
    /// Creates the named file in the Drive folder shown and opens it, as the window does it; returns what went wrong, or
    /// <see langword="null"/> once the file is made.
    /// </summary>
    public Func<string, Task<string?>>? CreateDriveFile { get; set; }

    private bool _creatingDriveFile;

    private void BeginNewFile()
    {
        if ((_folder is null && _drive is null) || _repository is not null)
        {
            return;
        }
        _newFileName.Text = string.Empty;
        _newFileError.IsVisible = false;
        _newFilePanel.IsVisible = true;
        Dispatcher.UIThread.Post(() => _newFileName.Focus(), DispatcherPriority.Loaded);
    }

    private void EndNewFile()
    {
        if (_creatingDriveFile)
        {
            // The box stays until Drive answers, so a failure can be said in it.
            return;
        }
        _newFilePanel.IsVisible = false;
        _newFileError.IsVisible = false;
    }

    private void OnNewFileKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            EndNewFile();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _drive is not null)
        {
            e.Handled = true;
            _ = CreateDriveFileAsync(_newFileName.Text ?? string.Empty);
        }
        else if (e.Key == Key.Enter && _folder is not null)
        {
            e.Handled = true;
            var (path, error) = NewFile.Resolve(_folder, _newFileName.Text ?? string.Empty);
            if (path is not null)
            {
                try
                {
                    NewFile.Create(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    error = ex.Message;
                }
            }
            if (error is not null)
            {
                _newFileError.Text = error;
                _newFileError.IsVisible = true;
                return;
            }
            EndNewFile();
            Refresh();
            FileCreated?.Invoke(this, path!);
        }
    }

    /// <summary>Starts naming a new file, as the New File button does; for tests.</summary>
    internal void StartNewFile(string name)
    {
        BeginNewFile();
        _newFileName.Text = name;
    }

    /// <summary>Creates the file named in the box, as Enter does; for tests. Returns the error shown, if any.</summary>
    internal string? ConfirmNewFile()
    {
        var args = new KeyEventArgs { Key = Key.Enter, RoutedEvent = KeyDownEvent };
        OnNewFileKeyDown(_newFileName, args);
        return _newFileError.IsVisible ? _newFileError.Text : null;
    }

    /// <summary>The Drive file being created, done once Drive answered; for tests.</summary>
    internal Task CreatingDriveFile { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Creates the file named in the Drive folder shown, unless a file the explorer lists there has the name. Drive
    /// allows two files of one name, so a file of the name the app may not read is not found, and the new file is made
    /// beside it.
    /// </summary>
    private Task CreateDriveFileAsync(string typed)
    {
        if (_creatingDriveFile || CreateDriveFile is not { } create)
        {
            return Task.CompletedTask;
        }
        var (name, error) = NewFile.Name(typed);
        if (name is not null && _tree.ItemsSource is IReadOnlyList<FolderEntry> entries
            && entries.Any(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            error = Loc.F(nameof(Strings.NewFile_Exists), name);
        }
        if (name is null || error is not null)
        {
            ShowNewFileError(error);
            return Task.CompletedTask;
        }
        CreatingDriveFile = RunAsync();
        return CreatingDriveFile;

        async Task RunAsync()
        {
            _creatingDriveFile = true;
            _newFileName.IsEnabled = false;
            string? failure;
            try
            {
                failure = await create(name);
            }
            finally
            {
                _creatingDriveFile = false;
                _newFileName.IsEnabled = true;
            }
            if (failure is not null)
            {
                ShowNewFileError(failure);
                _newFileName.Focus();
                return;
            }
            EndNewFile();
        }
    }

    private void ShowNewFileError(string? error)
    {
        _newFileError.Text = error;
        _newFileError.IsVisible = true;
    }
}
