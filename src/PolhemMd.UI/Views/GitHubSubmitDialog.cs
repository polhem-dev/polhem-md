using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Asks for the commit message of a change to a GitHub file, saying where the change goes, and for the name of the new
/// branch when it goes through a pull request.
/// </summary>
internal static class GitHubSubmitDialog
{
    /// <summary>The dialog, whose answer is the message and the branch, or <see langword="null"/> when cancelled.</summary>
    public static DialogForm<(string Message, string Branch)?> Create(GitHubFile file, GitHubSubmitPlan plan)
    {
        var form = new DialogForm<(string Message, string Branch)?>(Loc.T(nameof(Strings.GitHub_SubmitTitle)), 520, null);
        var where = nameof(Strings.GitHub_SubmitPullRequest);
        if (plan.Direct)
        {
            where = nameof(Strings.GitHub_SubmitDirect);
        }
        else if (plan.Fork)
        {
            where = nameof(Strings.GitHub_SubmitFork);
        }
        var message = new TextBox
        {
            Text = Loc.F(nameof(Strings.GitHub_DefaultMessage), file.Name),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
        };
        var branch = new TextBox { Text = plan.SuggestedBranch, IsVisible = !plan.Direct };
        var branchLabel = new TextBlock { Text = Loc.T(nameof(Strings.GitHub_Branch)), IsVisible = !plan.Direct };
        var error = DialogLayout.Error();
        // The button says where the change goes, so the user knows before it does.
        var submit = DialogLayout.Button(Loc.F(plan.Direct ? nameof(Strings.GitHub_CommitTo) : nameof(Strings.GitHub_OpenPullRequestTo), file.Branch), isDefault: true);
        var cancel = DialogLayout.CancelButton();
        submit.Click += (_, _) =>
        {
            var text = message.Text?.Trim() ?? string.Empty;
            var name = branch.Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                error.Text = Loc.T(nameof(Strings.GitHub_MessageEmpty));
            }
            else if (!plan.Direct && !GitHubSubmitter.IsValidBranch(name))
            {
                error.Text = Loc.T(nameof(Strings.GitHub_BranchInvalid));
            }
            else
            {
                form.Close((text, name));
                return;
            }
            error.IsVisible = true;
        };
        cancel.Click += (_, _) => form.Cancel();
        form.Input = message;
        form.Content = DialogLayout.Stack(
            DialogLayout.Heading(form.Title),
            DialogLayout.Text(Loc.F(where, file.FullName, file.Branch)),
            new TextBlock { Text = Loc.T(nameof(Strings.GitHub_Message)), Margin = new Thickness(0, AppTheme.Space2, 0, 0) },
            message,
            branchLabel,
            branch,
            error,
            DialogLayout.Buttons(cancel, submit));
        return form;
    }
}
