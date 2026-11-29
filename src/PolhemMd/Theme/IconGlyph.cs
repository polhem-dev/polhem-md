using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>
/// One of <see cref="AppIcons"/> at a given size, stroked in the text color around it, so it follows the theme and a
/// button's hover and disabled states like the button's text would.
/// </summary>
internal sealed class IconGlyph : Viewbox
{
    public IconGlyph(Geometry icon, double size = 16)
    {
        Width = size;
        Height = size;
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = icon,
            StrokeThickness = 2,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };
        path[!Shape.StrokeProperty] = path[!TextElement.ForegroundProperty];
        Child = new Canvas { Width = 24, Height = 24, Children = { path } };
    }
}
