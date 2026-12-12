using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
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
        var view = window.Workbench.ActiveDocument;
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

        await window.Workbench.ActiveDocument.AddImagesAsync([("logo.png", s_png), ("chart.png", s_png)]);

        Assert.Equal([9], await File.ReadAllBytesAsync(_temp.File("images/logo.png"), TestContext.Current.CancellationToken));
        Assert.Equal(s_png, await File.ReadAllBytesAsync(_temp.File("images/logo-2.png"), TestContext.Current.CancellationToken));
        Assert.Equal("![logo-2](images/logo-2.png)\n![chart](images/chart.png)", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A large image is added only once the user agrees")]
    public async Task AsksAboutLargeImage()
    {
        var path = _temp.File("guide.md", "");
        var window = await OpenAsync(path);
        var large = new byte[(int)PolhemMd.Documents.ImageNames.LargeBytes + 1];

        var adding = window.Workbench.ActiveDocument.AddImagesAsync([("big.png", large)]);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_Cancel)));
        await adding;

        Assert.False(File.Exists(Path.Combine(_temp.Path, "images", "big.png")));
        Assert.Equal("", window.Workbench.ActiveDocument.Editor.Markdown);

        adding = window.Workbench.ActiveDocument.AddImagesAsync([("big.png", large)]);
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
        var editor = window.Workbench.ActiveDocument.Editor;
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

    [AvaloniaFact(DisplayName = "Pasting into the editor takes image files from the clipboard before the file name a file manager puts with them")]
    public async Task PastesImageFiles()
    {
        var path = _temp.File("guide.md", "");
        var image = _temp.File("drop/chart.png", "");
        await File.WriteAllBytesAsync(image, s_png, TestContext.Current.CancellationToken);
        var window = await OpenAsync(path);
        var file = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(image));
        Assert.NotNull(file);
        var item = new DataTransferItem();
        item.SetFile(file);
        item.SetText("chart.png");
        await PasteAsync(window, item);

        Assert.Equal(s_png, await File.ReadAllBytesAsync(_temp.File("images/chart.png"), TestContext.Current.CancellationToken));
        Assert.Equal("![chart](images/chart.png)", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Pasting a picture with no file, such as a screenshot, keeps it as a PNG named by the time")]
    public async Task PastesBitmap()
    {
        var path = _temp.File("guide.md", "");
        var window = await OpenAsync(path);
        using var bitmap = new WriteableBitmap(new PixelSize(2, 3), new Vector(96, 96));
        var item = new DataTransferItem();
        item.SetBitmap(bitmap);
        await PasteAsync(window, item);

        using var written = new Bitmap(_temp.File("images/image-20261203-153012.png"));
        Assert.Equal(new PixelSize(2, 3), written.PixelSize);
        Assert.Equal("![image-20261203-153012](images/image-20261203-153012.png)", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "Pasting text pastes the text, with no images folder made")]
    public async Task PastesText()
    {
        var path = _temp.File("guide.md", "");
        var window = await OpenAsync(path);
        var item = new DataTransferItem();
        item.SetText("plain words");
        await PasteAsync(window, item);

        Assert.Equal("plain words", window.Workbench.ActiveDocument.Editor.Markdown);
        Assert.False(Directory.Exists(Path.Combine(_temp.Path, "images")));
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image file that cannot be read is said so, and nothing is added")]
    public async Task UnreadableFile()
    {
        var path = _temp.File("guide.md", "");
        var image = _temp.File("drop/gone.png", "");
        var window = await OpenAsync(path);
        var file = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(image));
        Assert.NotNull(file);
        File.Delete(image);
        var item = new DataTransferItem();
        item.SetFile(file);

        var pasting = PasteAsync(window, item);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await pasting;

        Assert.Equal("", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "An image that cannot be written beside the document is said so, and no link is added")]
    public async Task UnwritableFolder()
    {
        var path = _temp.File("guide.md", "");
        // A file where the folder should be.
        _temp.File("images", "");
        var window = await OpenAsync(path);

        var adding = window.Workbench.ActiveDocument.AddImagesAsync([(null, s_png)]);
        var dialog = await Dialogs.NextAsync(window);
        await Dialogs.ClickAsync(window, dialog, Loc.T(nameof(Strings.Action_OK)));
        await adding;

        Assert.Equal("", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "A document read from the web takes no images, as it is not changed until saved as a file")]
    public async Task NotIntoWebDocument()
    {
        var handler = new FakeHttpHandler().Text("https://example.com/guide.md", "# Guide\n");
        var appSession = NewAppSession();
        appSession.Http = handler.Client();
        var window = appSession.NewWindow();
        await appSession.OpenAddressAsync(new Uri("https://example.com/guide.md"), window.Workbench);

        await window.Workbench.ActiveDocument.AddImagesAsync([(null, s_png)]);

        Assert.Equal("# Guide\n", window.Workbench.ActiveDocument.Editor.Markdown);
        window.Close();
    }

    private static async Task PasteAsync(PolhemMd.Views.DocumentWindow window, DataTransferItem item)
    {
        var data = new DataTransfer();
        data.Add(item);
        await window.Clipboard!.SetDataAsync(data);
        window.Workbench.ActiveDocument.Editor.Focus();
        await window.Workbench.PasteAsync();
    }

    private async Task<PolhemMd.Views.DocumentWindow> OpenAsync(string path)
    {
        var window = NewAppSession().NewWindow();
        window.Show();
        await window.Workbench.ActiveDocument.LoadFileAsync(path);
        window.Workbench.ActiveDocument.ImageTime = () => s_time;
        return window;
    }

    private AppSession NewAppSession()
    {
        var appSession = new AppSession(new SettingsStore(Path.Combine(_temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        appSession.Settings.Mode = DocumentMode.Edit;
        return appSession;
    }
}
