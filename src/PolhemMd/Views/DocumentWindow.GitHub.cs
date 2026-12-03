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
    private Button _gitHubSubmit = null!;
    private bool _submitting;

    /// <summary>Whether the status bar shows the repository and branch of the document's file on GitHub; for tests.</summary>
    internal bool ShowsGitHubPlace => _gitHubPlace.IsVisible;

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

    /// <summary>Signs out of GitHub, and offers GitHub's page where the app's access can be taken back.</summary>
    public async Task SignOutOfGitHubAsync()
    {
        await _workspace.GitHubSession.SignOutAsync();
        var choice = await MessageDialog.ShowAsync(
            this,
            Loc.T(nameof(Strings.GitHub_SignedOutTitle)),
            Loc.T(nameof(Strings.GitHub_SignedOutMessage)),
            Loc.T(nameof(Strings.GitHub_OpenSettings)),
            Loc.T(nameof(Strings.Action_OK)));
        if (choice == 0)
        {
            await Launcher.LaunchUriAsync(GitHubApp.AuthorizationsPage);
        }
    }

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
                if (await MessageDialog.ShowAsync(this, title, Loc.T(nameof(Strings.GitHub_SignInAgain)), Loc.T(nameof(Strings.GitHub_SignIn)), Loc.T(nameof(Strings.Action_Cancel))) == 0)
                {
                    // The GitHub panel asks the user to sign in once they are signed out.
                    ShowPanel(PanelGitHub);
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
    /// Creates where a GitHub file shows what it is: its repository and branch at the left of the status bar, opening
    /// the file on GitHub when clicked, and Submit in the toolbar once it changed.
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
        };
        _gitHubSubmit = Loc.Bind(new Button { IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(AppTheme.Space3, 2), FontSize = 12 }, ContentControl.ContentProperty, nameof(Strings.GitHub_Submit));
        _gitHubSubmit.Classes.Add("accent");
        _gitHubSubmit.Click += (_, _) => _ = SubmitToGitHubAsync();
    }

    /// <summary>Shows the repository and branch while the document is a file opened from GitHub, with Submit once it changed.</summary>
    private void UpdateGitHubControls()
    {
        var file = CurrentGitHubFile;
        _gitHubPlace.IsVisible = file is not null;
        _gitHubSubmit.IsVisible = file is not null && _document.IsDirty;
        _gitHubSubmit.IsEnabled = !_submitting;
        if (file is not null)
        {
            _gitHubPlaceText.Text = $"{file.FullName} · {file.Branch}";
        }
    }

    /// <summary>Hides the loading bar when disposed.</summary>
    private sealed class Progress(Control bar) : IDisposable
    {
        public void Dispose() => bar.IsVisible = false;
    }
}
