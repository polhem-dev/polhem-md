using Avalonia;

namespace PolhemMd.Localization;

/// <summary>Binds Avalonia properties to texts of <see cref="Loc"/>, so they change as soon as the language changes.</summary>
/// <remarks>
/// Avalonia pushes each new value of the observable to the target, also inside templates, as the avalonia-i18n notes
/// recommend.
/// </remarks>
internal static class LocBindings
{
    /// <summary>Binds a property to a text that follows the language. Returns the target.</summary>
    public static TTarget Bind<TTarget>(TTarget target, AvaloniaProperty property, Func<string> text)
        where TTarget : AvaloniaObject
    {
        target.Bind(property, Loc.Observe(text));
        return target;
    }

    /// <summary>Binds a property to a key of <see cref="Strings"/>. Returns the target.</summary>
    public static TTarget Bind<TTarget>(TTarget target, AvaloniaProperty property, string key)
        where TTarget : AvaloniaObject => Bind(target, property, () => Loc.T(key));
}
