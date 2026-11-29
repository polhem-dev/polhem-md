using Avalonia.Headless.XUnit;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Views;

public sealed class AiTextMarksTests : IDisposable
{
    private const string Text = "Alpha one.\n\nBeta two.\n";

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "Accepted AI text is tinted until the user changes it, and the tint comes back after the file is opened again")]
    public async Task AcceptedEditIsTinted()
    {
        var path = _temp.File("doc.md", Text);
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await window.LoadFileAsync(path);

        window.Review.Show(EditLocator.Locate(Text, [new ProposedEdit { Original = "Beta two.", Replacement = "Beta, rewritten." }], null));
        window.Review.Accept(0);
        Assert.Equal([(12, 16)], window.AiText.Ranges);
        Assert.Contains(window.Editor.Marks, m => m.Owner == window.AiText && m.Start == 12 && m.Length == 16);

        window.Editor.Replace(18, 0, "nicely ");
        Assert.Equal([(12, 6), (25, 10)], window.AiText.Ranges);

        await window.SaveAsync();
        window.Close();
        var again = workspace.NewWindow();
        await again.LoadFileAsync(path);
        Assert.Equal([(12, 6), (25, 10)], again.AiText.Ranges);

        // Turned off in the settings, the tint goes but the AI text is still known.
        workspace.Settings.MarkAiText = false;
        again.OnSettingsChanged();
        Assert.DoesNotContain(again.Editor.Marks, m => m.Owner == again.AiText);
        Assert.Equal(2, again.AiText.Ranges.Count);
        again.Close();
    }

    [AvaloniaFact(DisplayName = "Accept All tints the text of every edit where it ends up")]
    public async Task AcceptAll()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await window.LoadFileAsync(_temp.File("doc.md", Text));

        window.Review.Show(EditLocator.Locate(Text, [
            new ProposedEdit { Original = "one", Replacement = "number one" },
            new ProposedEdit { Original = "two", Replacement = "2" },
        ], null));
        window.Review.AcceptAll();

        Assert.Equal("Alpha number one.\n\nBeta 2.\n", window.Editor.Markdown);
        Assert.Equal([(6, 10), (24, 1)], window.AiText.Ranges);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Undoing an accepted edit takes its tint away, and redoing it brings the tint back")]
    public async Task Undo()
    {
        var workspace = NewWorkspace();
        var window = workspace.NewWindow();
        await window.LoadFileAsync(_temp.File("doc.md", Text));
        window.Review.Show(EditLocator.Locate(Text, [new ProposedEdit { Original = "Beta two.", Replacement = "B." }], null));
        window.Review.Accept(0);

        window.Editor.Undo();
        Assert.Empty(window.AiText.Ranges);

        window.Editor.Redo();
        Assert.Equal([(12, 2)], window.AiText.Ranges);
        window.Close();
    }

    private Workspace NewWorkspace() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
