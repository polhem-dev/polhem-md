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
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);

        window.Workbench.ActiveDocument.Review.Show(EditLocator.Locate(Text, [new ProposedEdit { Original = "Beta two.", Replacement = "Beta, rewritten." }], null));
        window.Workbench.ActiveDocument.Review.Accept(0);
        Assert.Equal([(12, 16)], window.Workbench.ActiveDocument.AiText.Ranges);
        Assert.Contains(window.Workbench.ActiveDocument.Editor.Marks, m => m.Owner == window.Workbench.ActiveDocument.AiText && m.Start == 12 && m.Length == 16);

        window.Workbench.ActiveDocument.Editor.Replace(18, 0, "nicely ");
        Assert.Equal([(12, 6), (25, 10)], window.Workbench.ActiveDocument.AiText.Ranges);

        await window.Workbench.ActiveDocument.SaveAsync();
        window.Close();
        var again = appSession.NewWindow();
        await again.Workbench.ActiveDocument.LoadFileAsync(path);
        Assert.Equal([(12, 6), (25, 10)], again.Workbench.ActiveDocument.AiText.Ranges);

        // Turned off in the settings, the tint goes but the AI text is still known.
        appSession.Settings.MarkAiText = false;
        again.Workbench.OnSettingsChanged();
        Assert.DoesNotContain(again.Workbench.ActiveDocument.Editor.Marks, m => m.Owner == again.Workbench.ActiveDocument.AiText);
        Assert.Equal(2, again.Workbench.ActiveDocument.AiText.Ranges.Count);
        again.Close();
    }

    [AvaloniaFact(DisplayName = "Accept All tints the text of every edit where it ends up")]
    public async Task AcceptAll()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(_temp.File("doc.md", Text));

        window.Workbench.ActiveDocument.Review.Show(EditLocator.Locate(Text, [
            new ProposedEdit { Original = "one", Replacement = "number one" },
            new ProposedEdit { Original = "two", Replacement = "2" },
        ], null));
        window.Workbench.ActiveDocument.Review.AcceptAll();

        Assert.Equal("Alpha number one.\n\nBeta 2.\n", window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.Equal([(6, 10), (24, 1)], window.Workbench.ActiveDocument.AiText.Ranges);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Undoing an accepted edit takes its tint away, and redoing it brings the tint back")]
    public async Task Undo()
    {
        var appSession = NewAppSession();
        var window = appSession.NewWindow();
        await window.Workbench.ActiveDocument.LoadFileAsync(_temp.File("doc.md", Text));
        window.Workbench.ActiveDocument.Review.Show(EditLocator.Locate(Text, [new ProposedEdit { Original = "Beta two.", Replacement = "B." }], null));
        window.Workbench.ActiveDocument.Review.Accept(0);

        window.Workbench.ActiveDocument.Editor.Undo();
        Assert.Empty(window.Workbench.ActiveDocument.AiText.Ranges);

        window.Workbench.ActiveDocument.Editor.Redo();
        Assert.Equal([(12, 2)], window.Workbench.ActiveDocument.AiText.Ranges);
        window.Close();
    }

    private AppSession NewAppSession() =>
        new(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
}
