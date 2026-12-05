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
internal sealed partial class DocumentView
{
    private bool _submitting;

    /// <summary>Whether the changes are on their way to GitHub, while Submit waits.</summary>
    internal bool IsSubmitting => _submitting;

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
        var submitter = new GitHubSubmitter(_appSession.GitHubClient);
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
            if (await GitHubSubmitDialog.ShowAsync(_window, original.File, plan) is not { } answer)
            {
                return false;
            }
            var text = new DocumentText(_document.Text, original.Text.HasByteOrderMark);
            GitHubSubmitResult result;
            using (ShowGitHubProgress(Loc.F(nameof(Strings.GitHub_Submitting), original.File.FullName)))
            {
                result = await submitter.SubmitAsync(original, text, _document.ImagesToSubmit(), answer.Message, plan, answer.Branch, CancellationToken.None);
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
            ShowState();
        }
    }

    /// <summary>
    /// Reads the GitHub file and shows it to edit, with the changes kept from before. A file that cannot be read is said
    /// so in a message, unless <paramref name="quiet"/> is set.
    /// </summary>
    /// <returns>Why the file could not be read, or <see langword="null"/> once it shows.</returns>
    internal async Task<GitHubFailure?> OpenGitHubFileAsync(GitHubFile file, bool quiet = false)
    {
        var (content, failure) = await ReadGitHubFileAsync(file, quiet);
        if (content is not null)
        {
            await ShowGitHubFileAsync(content);
        }
        return failure;
    }

    private async Task<(GitHubFileContent? Content, GitHubFailure? Failure)> ReadGitHubFileAsync(GitHubFile file, bool quiet = false)
    {
        try
        {
            using (ShowGitHubProgress(Loc.F(nameof(Strings.Remote_Loading), file.WebAddress)))
            {
                return (await _appSession.GitHubClient.ReadFileAsync(file, CancellationToken.None), null);
            }
        }
        catch (GitHubException ex)
        {
            if (!quiet)
            {
                await ShowGitHubFailureAsync(ex, file, nameof(Strings.GitHub_ReadFailed));
            }
            return (null, ex.Failure);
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
        IReadOnlyList<PastedImage> images = [];
        if (_appSession.GitHubDrafts.Load(content.File) is { } draft)
        {
            images = _appSession.GitHubDrafts.LoadImages(content.File);
            if (draft.Original.BlobSha == content.BlobSha)
            {
                text = draft.Text;
            }
            else
            {
                backup = TryBackup(content.File, new DocumentText(draft.Text, draft.Original.Text.HasByteOrderMark), images);
                if (backup is not null)
                {
                    DeleteGitHubDraft(content.File);
                    images = [];
                }
                else
                {
                    // The changes could not be put in a backup, so they are kept as they were and shown again.
                    text = draft.Text;
                    content = draft.Original;
                }
            }
        }
        // A file read to edit opens in Edit; the mode new windows open in stays as it was.
        if (_window.Mode == DocumentMode.Read)
        {
            _window.SetMode(DocumentMode.Edit, remember: false);
        }
        SetDocument(MarkdownDocument.FromGitHub(content, text, images));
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
                if (await MessageDialog.ShowAsync(_window, Loc.T(nameof(Strings.GitHub_PullRequestTitle)), message, Loc.T(nameof(Strings.GitHub_OpenPullRequest)), Loc.T(nameof(Strings.Action_OK))) == 0)
                {
                    await _window.Launcher.LaunchUriAsync(result.Page!);
                }
                return true;

            case GitHubSubmitOutcome.PullRequestToOpen:
                TakeSubmitted(original, result.Content!);
                if (await MessageDialog.ShowAsync(_window, Loc.T(nameof(Strings.GitHub_PullRequestToOpenTitle)), Loc.F(nameof(Strings.GitHub_PullRequestToOpenMessage), result.Content!.File.FullName, result.Content.File.Branch), Loc.T(nameof(Strings.GitHub_OpenOnGitHub)), Loc.T(nameof(Strings.Action_OK))) == 0)
                {
                    await _window.Launcher.LaunchUriAsync(result.Page!);
                }
                return true;

            default:
                // The file changed on GitHub since it was read: the user's text goes to a backup, and the file as it is
                // now takes its place, to make the changes to again.
                if (TryBackup(original.File, text, _document.PendingImages) is not { } backup)
                {
                    return false;
                }
                DeleteGitHubDraft(original.File);
                if ((await ReadGitHubFileAsync(original.File)).Content is { } content)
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
        _appSession.UpdateRecentTitle(_document);
        UpdateViewerBase();
        HighlightInSidebar();
        // Text typed while the change was on its way, if any, is kept as a draft of the file it now belongs to.
        KeepGitHubDraft();
    }

    private async Task OfferBackupAsync(string title, string message, string backup)
    {
        if (await MessageDialog.ShowAsync(_window, title, message, Loc.T(nameof(Strings.GitHub_OpenBackup)), Loc.T(nameof(Strings.Action_OK))) == 0)
        {
            await _appSession.OpenFileAsync(backup, _window);
        }
    }

    private Task ShowGitHubFailureAsync(GitHubException ex, GitHubFile file, string titleKey) =>
        GitHubFailureDialog.ShowAsync(_window, _appSession, ex, file, titleKey);

    /// <summary>Keeps the changes not yet submitted at once, rather than when auto save would, as before another file takes their place.</summary>
    internal void KeepGitHubDraftNow()
    {
        _autoSave.Cancel();
        KeepGitHubDraft();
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
                _appSession.GitHubDrafts.Save(original, _document.Text);
            }
            else
            {
                _appSession.GitHubDrafts.Delete(original.File);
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
            _appSession.GitHubDrafts.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A draft left behind is offered again, as a backup, when the file is next read to edit.
        }
    }

    private string? TryBackup(GitHubFile file, DocumentText text, IReadOnlyList<PastedImage> images)
    {
        try
        {
            return _appSession.GitHubDrafts.Backup(file, text, images, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = Loc.F(nameof(Strings.GitHub_DraftFailed), ex.Message);
            ShowState();
            return null;
        }
    }

    /// <summary>Shows the loading bar with the text until the result is disposed.</summary>
    internal Progress ShowGitHubProgress(string text)
    {
        _loadingBarText.Text = text;
        _loadingBar.IsVisible = true;
        return new Progress(_loadingBar);
    }

    /// <summary>Hides the loading bar when disposed.</summary>
    internal sealed class Progress(Control bar) : IDisposable
    {
        public void Dispose() => bar.IsVisible = false;
    }
}
