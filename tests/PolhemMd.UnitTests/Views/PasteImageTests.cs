using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using PolhemMd.Credentials;
using PolhemMd.Localization;
using PolhemMd.Settings;

namespace PolhemMd.UnitTests.Views;

public sealed class PasteImageTests : IDisposable
{
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly DateTime s_time = new(2026, 12, 3, 15, 30, 12);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [AvaloniaFact(DisplayName = "An image pasted into a file document is written to the images folder beside it and linked in place of the selection")]
    public async Task WritesBesideFile()
    {
        var path = _temp.File("guide.md", "# Guide\n\nSee here.\n");
        var window = await OpenAsync(path);
        var view = window.ActiveDocument;
        view.Editor.Select("# Guide\n\nSee ".Length, "here".Length);

        await view.AddImagesAsync([(null, s_png)]);

        Assert.Equal(s_png, await File.ReadAllBytesAsync(_temp.File("images/image-20261203-153012.png"), TestContext.Current.CancellationToken));
        Assert.Equal("# Guide\n\nSee ![image-20261203-153012](images/image-20261203-153012.png).\n", view.Editor.Markdown);
        Assert.Equal("# Guide\n\nSee ![image-20261203-153012](images/image-20261203-153012.png)".Length, view.Editor.CaretOffset);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Image files keep their names, and a name a file in the folder has gets a number instead of replacing it")]
    public async Task NeverOverwrites()
    {
        var path = _temp.File("guide.md", "");
        await File.WriteAllBytesAsync(_temp.File("images/logo.png"), [9], TestContext.Current.CancellationToken);
        var window = await OpenAsync(path);

        await window.ActiveDocument.AddImagesAsync([("logo.png", s_png), ("chart.png", s_png)]);

        Assert.Equal([9], await File.ReadAllBytesAsync(_temp.File("images/logo.png"), TestContext.Current.CancellationToken));
        Assert.Equal(s_png, await File.ReadAllBytesAsync(_temp.File("images/logo-2.png"), TestContext.Current.CancellationToken));
        Assert.Equal("![logo-2](images/logo-2.png)\n![chart](images/chart.png)", window.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A large image is added only once the user agrees")]
    public async Task AsksAboutLargeImage()
    {
        var path = _temp.File("guide.md", "");
        var window = await OpenAsync(path);
        var large = new byte[(int)PolhemMd.Documents.ImageNames.LargeBytes + 1];

        var adding = window.ActiveDocument.AddImagesAsync([("big.png", large)]);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));
        await adding;

        Assert.False(File.Exists(Path.Combine(_temp.Path, "images", "big.png")));
        Assert.Equal("", window.ActiveDocument.Editor.Markdown);

        adding = window.ActiveDocument.AddImagesAsync([("big.png", large)]);
        dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Image_AddAnyway)));
        await adding;

        Assert.True(File.Exists(Path.Combine(_temp.Path, "images", "big.png")));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image file dragged over the editor shows it will be copied, and dropping it adds it to the document")]
    public async Task DropsImageFile()
    {
        var path = _temp.File("guide.md", "");
        var image = _temp.File("drop/chart.png", "");
        await File.WriteAllBytesAsync(image, s_png, TestContext.Current.CancellationToken);
        var window = await OpenAsync(path);
        var editor = window.ActiveDocument.Editor;
        var point = editor.TranslatePoint(new Point(editor.Bounds.Width / 2, editor.Bounds.Height / 2), window)!.Value;
        var data = new DataTransfer();
        var file = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(image));
        Assert.NotNull(file);
        data.Add(DataTransferItem.CreateFile(file));

        // Nothing is hit until a frame is rendered.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var effects = DragDropEffects.None;
        window.AddHandler(DragDrop.DragOverEvent, (_, e) => effects = e.DragEffects, handledEventsToo: true);
        window.DragDrop(point, RawDragEventType.DragEnter, data, DragDropEffects.Copy | DragDropEffects.Move, RawInputModifiers.None);
        window.DragDrop(point, RawDragEventType.DragOver, data, DragDropEffects.Copy | DragDropEffects.Move, RawInputModifiers.None);
        window.DragDrop(point, RawDragEventType.Drop, data, DragDropEffects.Copy | DragDropEffects.Move, RawInputModifiers.None);
        // The drop adds the image after the event returns.
        for (var i = 0; i < 200 && string.IsNullOrEmpty(editor.Markdown); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(DragDropEffects.Copy, effects);
        Assert.Equal(s_png, await File.ReadAllBytesAsync(Path.Combine(_temp.Path, "images", "chart.png"), TestContext.Current.CancellationToken));
        Assert.Equal("![chart](images/chart.png)", editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document read from the web takes no images, as it is not changed until saved as a file")]
    public async Task NotIntoWebDocument()
    {
        var handler = new FakeHttpHandler().Text("https://example.com/guide.md", "# Guide\n");
        var workspace = NewWorkspace();
        workspace.Http = handler.Client();
        var window = workspace.NewWindow();
        await workspace.OpenAddressAsync(new Uri("https://example.com/guide.md"), window);

        await window.ActiveDocument.AddImagesAsync([(null, s_png)]);

        Assert.Equal("# Guide\n", window.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    private async Task<PolhemMd.Views.DocumentWindow> OpenAsync(string path)
    {
        var window = NewWorkspace().NewWindow();
        window.Show();
        await window.ActiveDocument.LoadFileAsync(path);
        window.ActiveDocument.ImageTime = () => s_time;
        return window;
    }

    private Workspace NewWorkspace()
    {
        var workspace = new Workspace(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        workspace.Settings.Mode = DocumentMode.Edit;
        return workspace;
    }
}
