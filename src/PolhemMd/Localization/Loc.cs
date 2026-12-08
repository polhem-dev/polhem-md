using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;

namespace PolhemMd.Localization;

/// <summary>
/// The language of the interface: the texts of <see cref="Strings"/> in it, and bindings that put them on controls and
/// change them as soon as the language changes, without a restart.
/// </summary>
/// <remarks>
/// A binding to a text is an <see cref="IObservable{T}"/> that publishes the text again on every change, as the
/// avalonia-i18n notes recommend: Avalonia pushes each new value to the target, also inside templates. The bindings are
/// held weakly here, so a closed window's controls are not kept alive by the language.
/// </remarks>
internal static class Loc
{
    private static readonly List<WeakReference<Subscription>> s_subscriptions = [];
    private static CultureInfo s_culture = Resolve(null);

    /// <summary>The languages the app is translated into, by the culture each is shown in, and their own names.</summary>
    public static IReadOnlyList<(string Culture, string Name)> Languages { get; } =
    [
        ("en-US", "English"),
        ("zh-TW", "繁體中文"),
        ("zh-CN", "简体中文"),
        ("ja-JP", "日本語"),
    ];

    /// <summary>The culture of the interface: its texts and how numbers are written.</summary>
    public static CultureInfo Culture => s_culture;

    /// <summary>Raised after the language changed, once every bound text shows the new one.</summary>
    public static event EventHandler? CultureChanged;

    /// <summary>
    /// The culture for a language the user chose, or with <see langword="null"/> the system's when the app is translated
    /// into its language, and else English.
    /// </summary>
    public static CultureInfo Resolve(string? culture)
    {
        if (culture is not null && Languages.Any(l => string.Equals(l.Culture, culture, StringComparison.OrdinalIgnoreCase)))
        {
            return CultureInfo.GetCultureInfo(culture);
        }
        var system = CultureInfo.CurrentUICulture;
        return LanguageOf(system) is not null ? system : CultureInfo.GetCultureInfo("en-US");
    }

    /// <summary>Changes the interface language, updating every bound text.</summary>
    public static void SetCulture(CultureInfo culture)
    {
        if (string.Equals(s_culture.Name, culture.Name, StringComparison.Ordinal))
        {
            return;
        }
        s_culture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        lock (s_subscriptions)
        {
            s_subscriptions.RemoveAll(w => !w.TryGetTarget(out _));
        }
        foreach (var subscription in Live())
        {
            subscription.Publish();
        }
        CultureChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>The text of a key of <see cref="Strings"/> in the interface language; the key itself when it has none.</summary>
    public static string T(string key) => Strings.ResourceManager.GetString(key, s_culture) ?? key;

    /// <summary>A text with values put in, numbers and dates written for the interface language.</summary>
    public static string F(string key, params object?[] args) => string.Format(s_culture, T(key), args);

    /// <summary>A text that follows the language: published now and again on every change.</summary>
    public static IObservable<string> Observe(Func<string> text) => new Text(text);

    /// <summary>Binds a property to a text that follows the language. Returns the target.</summary>
    public static TTarget Bind<TTarget>(TTarget target, AvaloniaProperty property, Func<string> text)
        where TTarget : AvaloniaObject
    {
        target.Bind(property, Observe(text));
        return target;
    }

    /// <summary>Binds a property to a key of <see cref="Strings"/>. Returns the target.</summary>
    public static TTarget Bind<TTarget>(TTarget target, AvaloniaProperty property, string key)
        where TTarget : AvaloniaObject => Bind(target, property, () => T(key));

    /// <summary>Calls an action now and again whenever the language changes, for as long as the owner lives.</summary>
    public static void Follow(object owner, Action action)
    {
        action();
        var subscription = new Subscription(_ => action());
        lock (s_subscriptions)
        {
            s_subscriptions.Add(new WeakReference<Subscription>(subscription));
            // The owner keeps its subscriptions alive, through a table that holds the owner weakly.
            s_owners.GetOrCreateValue(owner).Add(subscription);
        }
    }

    private static readonly ConditionalWeakTable<object, List<Subscription>> s_owners = [];

    /// <summary>The language of the interface: en, zh-Hant, zh-Hans or ja.</summary>
    public static string Language => LanguageOf(s_culture) ?? "en";

    /// <summary>The interface language's own name, as <see cref="Languages"/> gives it: English, 繁體中文, 简体中文 or 日本語.</summary>
    public static string LanguageName =>
        Languages.First(l => LanguageOf(CultureInfo.GetCultureInfo(l.Culture)) == Language).Name;

    /// <summary>The language a culture is translated into: zh-Hant, zh-Hans, ja or en, or null for others.</summary>
    private static string? LanguageOf(CultureInfo culture)
    {
        for (var c = culture; !c.Equals(CultureInfo.InvariantCulture); c = c.Parent)
        {
            if (c.Name is "zh-Hant" or "zh-Hans" or "ja" or "en")
            {
                return c.Name;
            }
        }
        return null;
    }

    private static IEnumerable<Subscription> Live()
    {
        lock (s_subscriptions)
        {
            return [.. s_subscriptions.Select(w => w.TryGetTarget(out var s) ? s : null).OfType<Subscription>()];
        }
    }

    private sealed class Text(Func<string> text) : IObservable<string>
    {
        public IDisposable Subscribe(IObserver<string> observer)
        {
            var subscription = new Subscription(o => o.OnNext(text())) { Observer = observer };
            subscription.Publish();
            lock (s_subscriptions)
            {
                s_subscriptions.Add(new WeakReference<Subscription>(subscription));
            }
            // The binding keeps the returned subscription alive for as long as it lasts.
            return subscription;
        }
    }

    private sealed class Subscription(Action<IObserver<string>> publish) : IDisposable
    {
        private bool _disposed;

        public IObserver<string>? Observer { get; init; }

        public void Publish()
        {
            if (!_disposed)
            {
                publish(Observer!);
            }
        }

        public void Dispose() => _disposed = true;
    }
}
