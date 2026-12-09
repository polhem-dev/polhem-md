using PolhemMd.Associations;

namespace PolhemMd.UnitTests.Associations;

/// <summary>The files are only written and read, so these run on every system.</summary>
public sealed class LinuxDefaultAppTests : IDisposable
{
    private const string Executable = "/opt/Polhem MD/polhem-md";
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string DataHome => Path.Combine(_temp.Path, "data");

    private string ConfigHome => Path.Combine(_temp.Path, "config");

    private LinuxDefaultApp App(string executable = Executable, params string[] desktops) =>
        new(DataHome, ConfigHome, executable, desktops, () => new MemoryStream([1, 2, 3]));

    [Fact(DisplayName = "Making the app the default writes its desktop entry and icon, and names it for Markdown")]
    public void MakesDefault()
    {
        var app = App();
        Assert.False(app.IsDefault());

        Assert.Equal(DefaultAppResult.Default, app.MakeDefault());

        Assert.True(app.IsDefault());
        var entry = File.ReadAllText(app.DesktopEntryPath);
        Assert.Contains("Exec=\"/opt/Polhem MD/polhem-md\" %F\n", entry, StringComparison.Ordinal);
        Assert.Contains("MimeType=text/markdown;text/x-markdown;\n", entry, StringComparison.Ordinal);
        Assert.Contains("Icon=polhem-md\n", entry, StringComparison.Ordinal);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(app.IconPath));
        var list = Path.Combine(ConfigHome, "mimeapps.list");
        Assert.Equal(LinuxDefaultApp.DesktopEntryName, LinuxDefaultApp.DefaultFor(list, "text/x-markdown"));
    }

    [Fact(DisplayName = "The user's other choices in mimeapps.list are kept, and the app comes first among the added ones")]
    public void KeepsOtherChoices()
    {
        var list = _temp.File(Path.Combine("config", "mimeapps.list"), """
            [Default Applications]
            text/markdown=org.gnome.TextEditor.desktop;
            image/png=org.gnome.Loupe.desktop;

            [Added Associations]
            text/markdown=org.gnome.TextEditor.desktop;
            """);

        App().MakeDefault();

        Assert.Equal(
            """
            [Default Applications]
            text/markdown=polhem-md.desktop;
            image/png=org.gnome.Loupe.desktop;
            text/x-markdown=polhem-md.desktop;

            [Added Associations]
            text/markdown=polhem-md.desktop;org.gnome.TextEditor.desktop;
            text/x-markdown=polhem-md.desktop;

            """.ReplaceLineEndings("\n"),
            File.ReadAllText(list));
    }

    [Fact(DisplayName = "A desktop's own list overrides the shared one, and making the app the default changes both")]
    public void DesktopListFirst()
    {
        var own = _temp.File(Path.Combine("config", "gnome-mimeapps.list"), "[Default Applications]\ntext/markdown=org.gnome.TextEditor.desktop;\n");
        _temp.File(Path.Combine("config", "mimeapps.list"), "[Default Applications]\ntext/markdown=polhem-md.desktop;\n");
        var app = App(desktops: ["gnome"]);
        Assert.False(app.IsDefault());

        Assert.Equal(DefaultAppResult.Default, app.MakeDefault());

        Assert.Equal(LinuxDefaultApp.DesktopEntryName, LinuxDefaultApp.DefaultFor(own, "text/markdown"));
    }

    [Fact(DisplayName = "A registered app that moved points its desktop entry at its new place when it starts")]
    public void RefreshesAfterMove()
    {
        App().MakeDefault();
        var moved = App("/home/u/Apps/polhem-md");

        moved.Refresh();

        Assert.Contains("Exec=\"/home/u/Apps/polhem-md\" %F", File.ReadAllText(moved.DesktopEntryPath), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "An app never made the default writes nothing when it starts")]
    public void RefreshWithoutRegistration()
    {
        var app = App();

        app.Refresh();

        Assert.False(File.Exists(app.DesktopEntryPath));
    }

    [Fact(DisplayName = "When the files cannot be written, making the app the default fails and changes nothing")]
    public void FailsWhenUnwritable()
    {
        // The data folder is a file, so nothing can be made inside it.
        _temp.File("data", "not a folder");

        Assert.Equal(DefaultAppResult.Failed, App().MakeDefault());

        Assert.False(File.Exists(Path.Combine(ConfigHome, "mimeapps.list")));
    }

    [Fact(DisplayName = "A desktop entry that cannot be rewritten after a move is left as it is")]
    public void RefreshWhenUnwritable()
    {
        App().MakeDefault();
        var moved = App("/home/u/Apps/polhem-md");
        File.SetAttributes(moved.DesktopEntryPath, FileAttributes.ReadOnly);
        try
        {
            moved.Refresh();

            Assert.Contains($"Exec=\"{Executable}\" %F", File.ReadAllText(moved.DesktopEntryPath), StringComparison.Ordinal);
        }
        finally
        {
            File.SetAttributes(moved.DesktopEntryPath, FileAttributes.Normal);
        }
    }

    [Fact(DisplayName = "The registration for the current user starts the app's own executable")]
    public void ForCurrentUser()
    {
        var app = LinuxDefaultApp.ForCurrentUser(() => new MemoryStream());

        Assert.Equal(DefaultApps.Executable() is null, app is null);
    }

    [Theory(DisplayName = "The executable is quoted and escaped as the Exec key requires")]
    [InlineData("/opt/polhem-md", "\"/opt/polhem-md\"")]
    [InlineData("/opt/100%/md", "\"/opt/100%%/md\"")]
    [InlineData("/opt/a\"b$c`d/md", "\"/opt/a\\\\\"b\\\\$c\\\\`d/md\"")]
    [InlineData(@"/opt/a\b", "\"/opt/a\\\\\\\\b\"")]
    public void EscapesExec(string path, string expected) => Assert.Equal(expected, LinuxDefaultApp.ExecValue(path));
}
