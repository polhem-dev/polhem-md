using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>A button that shows an icon instead of words, named by its tooltip and for screen readers.</summary>
internal sealed class IconButton : Button
{
    /// <param name="icon">One of <see cref="AppIcons"/>.</param>
    /// <param name="name">What the button does, as a key of <see cref="Localization.Strings"/>, shown in its tooltip and read out by screen readers; a text that is no key shows as it is.</param>
    /// <param name="shortcut">The keys that do the same, shown in the tooltip.</param>
    public IconButton(Geometry icon, string name, KeyGesture? shortcut = null) =>
        IconButtonLook.Apply(this, icon, name, shortcut);

    protected override Type StyleKeyOverride => typeof(Button);
}
