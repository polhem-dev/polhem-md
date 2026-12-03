using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PolhemMd.Documents;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Files on GitHub: reading one from a repository to edit, keeping the changes not yet submitted, and submitting
/// them, committed to the file's branch or through a pull request.
/// </summary>
internal sealed partial class DocumentWindow
{
    private Button _gitHubPlace = null!;
    private TextBlock _gitHubPlaceText = null!;
    private Button _gitHubBranch = null!;
    private TextBlock _gitHubBranchText = null!;
    private MenuFlyout _gitHubBranchMenu = null!;
    private Button _gitHubSubmit = null!;
    private bool _submitting;

    /// <summary>Whether the status bar shows a GitHub repository, the document's or the one listed; for tests.</summary>
    internal bool ShowsGitHubPlace => _gitHubPlace.IsVisible;

    /// <summary>What the status bar says of the repository; for tests.</summary>
    internal string? GitHubPlaceText => _gitHubPlace.IsVisible ? _gitHubPlaceText.Text : null;

    /// <summary>The branch the status bar offers to switch from, or <see langword="null"/> when it offers none; for tests.</summary>
    internal string? GitHubBranchText => _gitHubBranch.IsVisible ? _gitHubBranchText.Text : null;

    /// <summary>The branches the status bar's branch offers to switch to; for tests.</summary>
    internal IEnumerable<string> GitHubBranchChoices => _gitHubBranchMenu.Items.OfType<MenuItem>().Select(i => (string)i.Header!);

    /// <summary>Switches the repository listed to <paramref name="branch"/>, as its item in the branch menu does; for tests.</summary>
    internal Task SwitchBranchAsync(string branch) =>
        _gitHubPanel.ShownRepository is { } repository ? ListRepositoryAsync(repository, branch) : Task.CompletedTask;

    /// <summary>Whether the toolbar offers to submit the changes to GitHub; for tests.</summary>
    internal bool ShowsGitHubSubmit => _gitHubSubmit.IsVisible;

    /// <summary>The GitHub file the document is, when it was opened from a repository.</summary>
    private GitHubFile? CurrentGitHubFile => _document.GitHub?.File;

    /// <summary>
    /// Submits the changes to the GitHub file: asks for the commit message, then commits or opens a pull request as the
    /// branch allows. Returns whether the changes reached GitHub.
    /// </summary>
    public async Task<bool> SubmitToGitHubAsync()
    {
        if (_document.GitHub is not { } original || _submitting)
        {
            return false;
        }
        _autoSave.Cancel();
        KeepGitHubDraft();
        if (!_document.IsDirty)
        {
            return true;
        }
        var submitter = new GitHubSubmitter(_workspace.GitHubClient);
        _submitting = true;
        // The text is not changed while it goes to GitHub, so what was submitted is what the editor shows after.
        _editor.IsReadOnly = true;
        try
        {
            GitHubSubmitPlan plan;
            using (ShowGitHubProgress(Loc.T(nameof(Strings.GitHub_Checking))))
            {
                plan = await submitter.PlanAsync(original.File, CancellationToken.None);
            }
            if (await GitHubSubmitDialog.ShowAsync(this, original.File, plan) is not { } answer)
            {
                return false;
            }
            var text = new DocumentText(_document.Text, original.Text.HasByteOrderMark);
            GitHubSubmitResult result;
            using (ShowGitHubProgress(Loc.F(nameof(Strings.GitHub_Submitting), original.File.FullName)))
            {
                result = await submitter.SubmitAsync(original, text, answer.Message, plan, answer.Branch, CancellationToken.None);
            }
            return await AfterSubmitAsync(original, text, result);
        }
        catch (GitHubException ex)
        {
            await ShowGitHubFailureAsync(ex, original.File, nameof(Strings.GitHub_SubmitFailed));
            return false;
        }
        finally
        {
            _submitting = false;
            _editor.IsReadOnly = _document.IsReadOnly;
            UpdateTitle();
            UpdateStatus();
        }
    }

    /// <summary>Disconnects GitHub, as the settings' Connections page does.</summary>
    public Task SignOutOfGitHubAsync() => _workspace.SignOutOfGitHubAsync(this);

    private async Task<GitHubFileContent?> ReadGitHubFileAsync(GitHubFile file)
    {
        try
        {
            using (ShowGitHubProgress(Loc.F(nameof(Strings.Remote_Loading), file.WebAddress)))
            {
                return await _workspace.GitHubClient.ReadFileAsync(file, CancellationToken.None);
            }
        }
        catch (GitHubException ex)
        {
            await ShowGitHubFailureAsync(ex, file, nameof(Strings.GitHub_ReadFailed));
            return null;
        }
    }

    /// <summary>
    /// Shows the GitHub file to edit, with the changes kept from before when the file on GitHub is still the one they
    /// were made to. Changes to a file that changed on GitHub since are put in a backup instead.
    /// </summary>
    private async Task ShowGitHubFileAsync(GitHubFileContent content)
    {
        string? text = null;
        string? backup = null;
        if (_workspace.GitHubDrafts.Load(content.File) is { } draft)
        {
            if (draft.Original.BlobSha == content.BlobSha)
            {
                text = draft.Text;
            }
            else
            {
                backup = TryBackup(content.File, new DocumentText(draft.Text, draft.Original.Text.HasByteOrderMark));
                if (backup is not null)
                {
                    DeleteGitHubDraft(content.File);
                }
                else
                {
                    // The changes could not be put in a backup, so they are kept as they were and shown again.
                    text = draft.Text;
                    content = draft.Original;
                }
            }
        }
        // A file read to edit opens with the editor beside the preview; the user's own view mode stays as it was.
        if (_viewMode == ViewMode.PreviewOnly)
        {
            SetViewMode(ViewMode.Split, remember: false);
        }
        SetDocument(MarkdownDocument.FromGitHub(content, text));
        if (backup is not null)
        {
            await OfferBackupAsync(Loc.T(nameof(Strings.GitHub_ConflictTitle)), Loc.F(nameof(Strings.GitHub_DraftConflictMessage), content.File.Name), backup);
        }
    }

    private async Task<bool> AfterSubmitAsync(GitHubFileContent original, DocumentText text, GitHubSubmitResult result)
    {
        switch (result.Outcome)
        {
            case GitHubSubmitOutcome.Committed:
                TakeSubmitted(original, result.Content!);
                return true;

            case GitHubSubmitOutcome.PullRequestOpened:
                TakeSubmitted(original, result.Content!);
                var message = Loc.F(
                    result.WasRefusedDirectly ? nameof(Strings.GitHub_PullRequestRefused) : nameof(Strings.GitHub_PullRequestMessage),
                    original.File.Branch,
                    result.Content!.File.Branch);
                if (await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.GitHub_PullRequestTitle)), message, Loc.T(nameof(Strings.GitHub_OpenPullRequest)), Loc.T(nameof(Strings.Action_OK))) == 0)
                {
                    await Launcher.LaunchUriAsync(result.Page!);
                }
                return true;

            case GitHubSubmitOutcome.PullRequestToOpen:
                TakeSubmitted(original, result.Content!);
                if (await MessageDialog.ShowAsync(this, Loc.T(nameof(Strings.GitHub_PullRequestToOpenTitle)), Loc.F(nameof(Strings.GitHub_PullRequestToOpenMessage), result.Content!.File.FullName, result.Content.File.Branch), Loc.T(nameof(Strings.GitHub_OpenOnGitHub)), Loc.T(nameof(Strings.Action_OK))) == 0)
                {
                    await Launcher.LaunchUriAsync(result.Page!);
                }
                return true;

            default:
                // The file changed on GitHub since it was read: the user's text goes to a backup, and the file as it is
                // now takes the window, to make the changes to again.
                if (TryBackup(original.File, text) is not { } backup)
                {
                    return false;
                }
                DeleteGitHubDraft(original.File);
                if (await ReadGitHubFileAsync(original.File) is { } content)
                {
                    SetDocument(MarkdownDocument.FromGitHub(content));
                }
                await OfferBackupAsync(Loc.T(nameof(Strings.GitHub_ConflictTitle)), Loc.F(nameof(Strings.GitHub_ConflictMessage), original.File.Name), backup);
                return false;
        }
    }

    /// <summary>Takes the file as submitted; after a pull request, that is the file on the pull request's branch.</summary>
    private void TakeSubmitted(GitHubFileContent original, GitHubFileContent submitted)
    {
        DeleteGitHubDraft(original.File);
        _document.TakeGitHub(submitted);
        UpdateViewerBase();
        HighlightInSidebar(_document);
        // Text typed while the change was on its way, if any, is kept as a draft of the file it now belongs to.
        KeepGitHubDraft();
    }

    private async Task OfferBackupAsync(string title, string message, string backup)
    {
        if (await MessageDialog.ShowAsync(this, title, message, Loc.T(nameof(Strings.GitHub_OpenBackup)), Loc.T(nameof(Strings.Action_OK))) == 0)
        {
            await _workspace.OpenFileAsync(backup, null);
        }
    }

    /// <summary>Says what kept GitHub from doing what was asked, offering what the user can do about it.</summary>
    private async Task ShowGitHubFailureAsync(GitHubException ex, GitHubFile file, string titleKey)
    {
        var title = Loc.T(titleKey);
        switch (ex.Failure)
        {
            case GitHubFailure.SignInNeeded:
                if (await MessageDialog.ShowAsync(this, title, Loc.T(nameof(Strings.GitHub_SignInAgain)), Loc.T(nameof(Strings.GitHub_Connect)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    _workspace.ShowSettings(this, SettingsPage.Connections);
                }
                break;

            // GitHub answers a repository the app may not read as one that is not there, so both offer to install it.
            case GitHubFailure.NotFound:
            case GitHubFailure.NotInstalled:
                var key = ex.Failure == GitHubFailure.NotFound ? nameof(Strings.GitHub_NotFoundMessage) : nameof(Strings.GitHub_NotInstalledMessage);
                if (await MessageDialog.ShowAsync(this, title, Loc.F(key, file.FullName, file.Path, file.Branch), Loc.T(nameof(Strings.GitHub_Install)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    await Launcher.LaunchUriAsync(GitHubApp.InstallPage);
                }
                break;

            default:
                await MessageDialog.ShowAsync(this, title, ex.Message, Loc.T(nameof(Strings.Action_OK)));
                break;
        }
    }

    /// <summary>Keeps the changes not yet submitted, or drops the draft once there are none.</summary>
    private void KeepGitHubDraft()
    {
        if (_document.GitHub is not { } original)
        {
            return;
        }
        try
        {
            if (_document.IsDirty)
            {
                _workspace.GitHubDrafts.Save(original, _document.Text);
            }
            else
            {
                _workspace.GitHubDrafts.Delete(original.File);
            }
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.GitHub_DraftFailed), ex.Message);
        }
    }

    private void DeleteGitHubDraft(GitHubFile file)
    {
        try
        {
            _workspace.GitHubDrafts.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A draft left behind is offered again, as a backup, when the file is next read to edit.
        }
    }

    private string? TryBackup(GitHubFile file, DocumentText text)
    {
        try
        {
            return _workspace.GitHubDrafts.Backup(file, text, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.GitHub_DraftFailed), ex.Message);
            UpdateStatus();
            return null;
        }
    }

    /// <summary>Shows the loading bar with the text until the result is disposed.</summary>
    private Progress ShowGitHubProgress(string text)
    {
        _loadingBarText.Text = text;
        _loadingBar.IsVisible = true;
        return new Progress(_loadingBar);
    }

    /// <summary>
    /// Creates the GitHub controls: at the left of the status bar the repository, opening it or the document's file on
    /// GitHub when clicked, and the branch listed, switching to another when clicked, as VS Code's status bar does; and
    /// Submit in the toolbar once a GitHub file changed.
    /// </summary>
    private void CreateGitHubControls()
    {
        _gitHubPlaceText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var glyph = new IconGlyph(AppIcons.GitHub, 12) { VerticalAlignment = VerticalAlignment.Center };
        AppTheme.Bind(glyph, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _gitHubPlace = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space1, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { glyph, _gitHubPlaceText } },
        };
        Loc.Bind(_gitHubPlace, ToolTip.TipProperty, nameof(Strings.GitHub_OpenOnGitHub));
        _gitHubPlace.Click += (_, _) =>
        {
            if (CurrentGitHubFile is { } file)
            {
                _ = Launcher.LaunchUriAsync(file.WebAddress);
            }
            else if (_gitHubPanel.ShownRepository is { } repository)
            {
                _ = Launcher.LaunchUriAsync(new Uri(GitHubApp.Web, repository.FullName));
            }
        };

        _gitHubBranchText = AppTheme.Secondary(new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200 });
        var branchGlyph = AppTheme.Bind(new IconGlyph(AppIcons.GitBranch, 12) { VerticalAlignment = VerticalAlignment.Center }, TextElement.ForegroundProperty, AppTheme.SecondaryText);
        _gitHubBranch = new Button
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(AppTheme.Space1, 0),
            Margin = new Thickness(-AppTheme.Space2, 0, AppTheme.Space3, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.Space1, Children = { branchGlyph, _gitHubBranchText } },
        };
        Loc.Bind(_gitHubBranch, ToolTip.TipProperty, nameof(Strings.GitHub_SwitchBranch));
        Loc.Bind(_gitHubBranch, Avalonia.Automation.AutomationProperties.NameProperty, nameof(Strings.GitHub_SwitchBranch));
        // A menu with no items does not open, so its items are kept up to date rather than made as it opens.
        _gitHubBranchMenu = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        _gitHubBranch.Flyout = _gitHubBranchMenu;
        _gitHubSubmit = Loc.Bind(new Button { IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(AppTheme.Space3, 2), FontSize = 12 }, ContentControl.ContentProperty, nameof(Strings.GitHub_Submit));
        _gitHubSubmit.Classes.Add("accent");
        _gitHubSubmit.Click += (_, _) => _ = SubmitToGitHubAsync();
    }

    /// <summary>
    /// Shows the repository listed in the GitHub panel, or the one of the document's GitHub file, with the branch listed to
    /// switch from; and Submit once a GitHub file changed. The document's branch is named apart only when it is not the
    /// one listed.
    /// </summary>
    private void UpdateGitHubControls()
    {
        var file = CurrentGitHubFile;
        var listed = _gitHubPanel.ShownRepository;
        var branch = listed is null ? null : _gitHubPanel.Tree.Branch;
        _gitHubPlace.IsVisible = file is not null || listed is not null;
        _gitHubBranch.IsVisible = branch is not null;
        _gitHubBranchText.Text = branch;
        _gitHubBranchMenu.ItemsSource = BranchMenuItems();
        _gitHubSubmit.IsVisible = file is not null && _document.IsDirty;
        _gitHubSubmit.IsEnabled = !_submitting;
        if (file is null)
        {
            _gitHubPlaceText.Text = listed?.FullName;
        }
        else
        {
            var sameAsListed = listed is not null
                && string.Equals(listed.FullName, file.FullName, StringComparison.OrdinalIgnoreCase)
                && branch == file.Branch;
            _gitHubPlaceText.Text = sameAsListed ? file.FullName : $"{file.FullName} · {file.Branch}";
        }
    }

    /// <summary>The branch menu's items: the branches of the repository listed, the one listed checked.</summary>
    private List<MenuItem> BranchMenuItems()
    {
        var tree = _gitHubPanel.Tree;
        if (_gitHubPanel.ShownRepository is not { } repository)
        {
            return [];
        }
        return [.. tree.Branches.Select(branch =>
        {
            var item = new MenuItem { Header = branch, ToggleType = MenuItemToggleType.Radio, IsChecked = branch == tree.Branch };
            item.Click += (_, _) =>
            {
                if (branch != tree.Branch)
                {
                    _ = ListRepositoryAsync(repository, branch);
                }
            };
            return item;
        })];
    }

    /// <summary>Hides the loading bar when disposed.</summary>
    private sealed class Progress(Control bar) : IDisposable
    {
        public void Dispose() => bar.IsVisible = false;
    }
}
