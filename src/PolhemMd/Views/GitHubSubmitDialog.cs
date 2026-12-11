using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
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
    /// <summary>Shows the dialog and returns the message and the branch, or <see langword="null"/> when cancelled.</summary>
    public static async Task<(string Message, string Branch)?> ShowAsync(Window owner, GitHubFile file, GitHubSubmitPlan plan)
    {
        (string, string)? result = null;
        var dialog = new Window
        {
            Width = 520,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        LocBindings.Bind(dialog, Window.TitleProperty, nameof(Strings.GitHub_SubmitTitle));
        var where = nameof(Strings.GitHub_SubmitPullRequest);
        if (plan.Direct)
        {
            where = nameof(Strings.GitHub_SubmitDirect);
        }
        else if (plan.Fork)
        {
            where = nameof(Strings.GitHub_SubmitFork);
        }
        var explanation = AppTheme.Secondary(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.F(where, file.FullName, file.Branch) });
        var message = new TextBox
        {
            Text = Loc.F(nameof(Strings.GitHub_DefaultMessage), file.Name),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
        };
        var branch = new TextBox { Text = plan.SuggestedBranch, IsVisible = !plan.Direct };
        var branchLabel = LocBindings.Bind(new TextBlock { IsVisible = !plan.Direct }, TextBlock.TextProperty, nameof(Strings.GitHub_Branch));
        var error = AppTheme.Bind(new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false }, TextBlock.ForegroundProperty, AppTheme.ErrorText);
        var submit = new Button
        {
            MinWidth = 84,
            IsDefault = true,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            // The button says where the change goes, so the user knows before it does.
            Content = Loc.F(plan.Direct ? nameof(Strings.GitHub_CommitTo) : nameof(Strings.GitHub_OpenPullRequestTo), file.Branch),
        };
        submit.Classes.Add("accent");
        var cancel = LocBindings.Bind(new Button { MinWidth = 84, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }, ContentControl.ContentProperty, nameof(Strings.Action_Cancel));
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
                result = (text, name);
                dialog.Close();
                return;
            }
            error.IsVisible = true;
        };
        cancel.Click += (_, _) => dialog.Close();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                dialog.Close();
            }
        };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(AppTheme.Space4 + AppTheme.Space1),
            Spacing = AppTheme.Space2,
            Children =
            {
                LocBindings.Bind(new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 15 }, TextBlock.TextProperty, nameof(Strings.GitHub_SubmitTitle)),
                explanation,
                LocBindings.Bind(new TextBlock { Margin = new Thickness(0, AppTheme.Space2, 0, 0) }, TextBlock.TextProperty, nameof(Strings.GitHub_Message)),
                message,
                branchLabel,
                branch,
                error,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = AppTheme.Space2,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, AppTheme.Space2, 0, 0),
                    Children = { cancel, submit },
                },
            },
        };
        dialog.Opened += (_, _) =>
        {
            message.Focus();
            message.SelectAll();
        };
        await dialog.ShowDialog(owner);
        return result;
    }
}
