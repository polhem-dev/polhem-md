using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using PolhemMd.GitHub;
using PolhemMd.Localization;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class GitHubSubmitDialogTests : IDisposable
{
    private static readonly GitHubFile s_file = new("o", "r", "main", "README.md");

    private readonly Window _owner = new();

    public GitHubSubmitDialogTests() => _owner.Show();

    public void Dispose() => _owner.Close();

    [AvaloniaFact(DisplayName = "The submit dialog asks for a message, and commits to the branch it names")]
    public async Task SubmitsDirectly()
    {
        var showing = DialogWindow.ShowAsync(_owner, GitHubSubmitDialog.Create(s_file, new GitHubSubmitPlan(Direct: true, Fork: false, "polhem-md/update-readme")));
        var dialog = await Dialogs.NextAsync(_owner);
        var message = Dialogs.All<TextBox>(dialog).First();
        Assert.Equal(Loc.F(nameof(Strings.GitHub_DefaultMessage), "README.md"), message.Text);
        var submit = Dialogs.Button(dialog, Loc.F(nameof(Strings.GitHub_CommitTo), "main"));

        message.Text = "  ";
        Dialogs.Click(submit);
        Assert.True(dialog.IsVisible);
        message.Text = "Fix the title";
        Dialogs.Click(submit);

        Assert.Equal(("Fix the title", "polhem-md/update-readme"), await showing);
    }

    [AvaloniaFact(DisplayName = "The submit dialog takes a branch name Git accepts for a pull request, and returns nothing when cancelled")]
    public async Task SubmitsPullRequest()
    {
        var showing = DialogWindow.ShowAsync(_owner, GitHubSubmitDialog.Create(s_file, new GitHubSubmitPlan(Direct: false, Fork: true, "polhem-md/update-readme")));
        var dialog = await Dialogs.NextAsync(_owner);
        var boxes = Dialogs.All<TextBox>(dialog).ToList();
        var submit = Dialogs.Button(dialog, Loc.F(nameof(Strings.GitHub_OpenPullRequestTo), "main"));

        boxes[1].Text = "has space";
        Dialogs.Click(submit);
        Assert.True(dialog.IsVisible);
        boxes[1].Text = "fix/title";
        Dialogs.Click(submit);
        Assert.Equal(("Update README.md", "fix/title"), await showing);

        var cancelled = DialogWindow.ShowAsync(_owner, GitHubSubmitDialog.Create(s_file, new GitHubSubmitPlan(Direct: false, Fork: false, "b")));
        dialog = await Dialogs.NextAsync(_owner);
        Dialogs.Click(Dialogs.Button(dialog, Loc.T(nameof(Strings.Action_Cancel))));
        Assert.Null(await cancelled);
    }
}
