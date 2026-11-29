using Avalonia.Headless.XUnit;
using PolhemMd.Theme;

namespace PolhemMd.UnitTests.Theme;

public sealed class StatusPickerTests
{
    [AvaloniaFact(DisplayName = "A status picker shows the chosen item as its text and reports a change only when the choice changes")]
    public void ShowsChoice()
    {
        var picker = new StatusPicker { Items = ["One", "Two"] };
        var changes = 0;
        picker.SelectionChanged += (_, _) => changes++;

        picker.SelectedIndex = 1;
        picker.SelectedIndex = 1;

        Assert.Equal(1, changes);
        Assert.Equal("Two", Assert.IsType<Avalonia.Controls.TextBlock>(picker.Content).Text);
    }
}
