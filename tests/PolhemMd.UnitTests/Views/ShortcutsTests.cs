using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Views;

namespace PolhemMd.UnitTests.Views;

public sealed class ShortcutsTests
{
    [Fact(DisplayName = "The command key is Command on macOS and Ctrl on Windows and Linux")]
    public void CommandModifier()
    {
        Assert.Equal(KeyModifiers.Meta, Shortcuts.CommandModifier(isMacOS: true));
        Assert.Equal(KeyModifiers.Control, Shortcuts.CommandModifier(isMacOS: false));
    }

    [Theory(DisplayName = "A shortcut is written with the character on its key, not Avalonia's name for the key")]
    [InlineData(Key.OemComma, true, "⌘,")]
    [InlineData(Key.OemComma, false, "Ctrl+,")]
    [InlineData(Key.OemOpenBrackets, true, "⌘[")]
    [InlineData(Key.OemCloseBrackets, false, "Ctrl+]")]
    [InlineData(Key.D0, true, "⌘0")]
    [InlineData(Key.D5, false, "Ctrl+5")]
    [InlineData(Key.NumPad3, false, "Ctrl+3")]
    [InlineData(Key.OemPeriod, false, "Ctrl+.")]
    [InlineData(Key.OemMinus, false, "Ctrl+-")]
    [InlineData(Key.OemSemicolon, false, "Ctrl+;")]
    [InlineData(Key.OemQuotes, false, "Ctrl+'")]
    [InlineData(Key.OemQuestion, false, "Ctrl+/")]
    [InlineData(Key.OemPipe, false, "Ctrl+\\")]
    [InlineData(Key.OemTilde, false, "Ctrl+`")]
    [InlineData(Key.J, true, "⌘J")]
    [InlineData(Key.Tab, false, "Ctrl+Tab")]
    public void KeyCharacter(Key key, bool isMacOS, string expected) =>
        Assert.Equal(expected, Shortcuts.Display(new KeyGesture(key, Shortcuts.CommandModifier(isMacOS)), isMacOS));

    [Theory(DisplayName = "The arrow keys are written as arrows")]
    [InlineData(Key.Right, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta, true, "⌃⇧⌘→")]
    [InlineData(Key.Left, KeyModifiers.Shift | KeyModifiers.Alt, false, "Alt+Shift+←")]
    public void ArrowNames(Key key, KeyModifiers modifiers, bool isMacOS, string expected) =>
        Assert.Equal(expected, Shortcuts.Display(new KeyGesture(key, modifiers), isMacOS));

    [Fact(DisplayName = "Escape is written as Esc")]
    public void EscapeName() => Assert.Equal("Esc", Shortcuts.Display(new KeyGesture(Key.Escape), isMacOS: false));

    [AvaloniaTheory(DisplayName = "A window without a menu bar of its own closes with the command key and W, and with Escape when asked")]
    [InlineData(false, PhysicalKey.W, true)]
    [InlineData(true, PhysicalKey.Escape, false)]
    [InlineData(true, PhysicalKey.W, true)]
    public void BindClose(bool escape, PhysicalKey key, bool command)
    {
        var window = new Window();
        Shortcuts.BindClose(window, escape);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        window.Show();

        window.KeyPressQwerty(key, command ? CommandKey : RawInputModifiers.None);

        Assert.True(closed);
    }

    [AvaloniaFact(DisplayName = "Escape does not close a window that did not ask for it")]
    public void EscapeNotBound()
    {
        var window = new Window();
        Shortcuts.BindClose(window);
        window.Show();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);

        Assert.True(window.IsVisible);
        window.Close();
    }

    [AvaloniaFact(DisplayName = "The settings window closes with the command key and W")]
    public void SettingsCloses()
    {
        using var temp = new TempDirectory();
        var appSession = new AppSession(new SettingsStore(Path.Combine(temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        window.Show();

        window.KeyPressQwerty(PhysicalKey.W, CommandKey);

        Assert.True(closed);
    }

    [AvaloniaTheory(DisplayName = "The settings window closes with Escape on every page")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SettingsClosesWithEscape(int page)
    {
        using var temp = new TempDirectory();
        var appSession = new AppSession(new SettingsStore(Path.Combine(temp.Path, "settings.json")), Task.FromResult<ICredentialStore>(new InMemoryCredentialStore()));
        var window = new SettingsWindow(appSession);
        var closed = 0;
        window.Closed += (_, _) => closed++;
        window.Show();
        window.Sheet.SelectPage((SettingsPage)page);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);

        Assert.Equal(1, closed);
    }

    private static RawInputModifiers CommandKey => OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;

    [Theory(DisplayName = "A shortcut is written as the platform writes it: symbols on macOS, names joined with + elsewhere")]
    [InlineData(true, KeyModifiers.Meta, "⌘J")]
    [InlineData(true, KeyModifiers.Meta | KeyModifiers.Shift, "⇧⌘J")]
    [InlineData(true, KeyModifiers.Control | KeyModifiers.Alt, "⌃⌥J")]
    [InlineData(false, KeyModifiers.Control, "Ctrl+J")]
    [InlineData(false, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+J")]
    [InlineData(false, KeyModifiers.Alt, "Alt+J")]
    public void Display(bool isMacOS, KeyModifiers modifiers, string expected)
    {
        Assert.Equal(expected, Shortcuts.Display(new KeyGesture(Key.J, modifiers), isMacOS));
    }
}
