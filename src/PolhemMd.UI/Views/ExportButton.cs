using Avalonia.Controls;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The toolbar button that exports the document shown, for a layout with no menu bar to hold the export items.
/// </summary>
internal static class ExportButton
{
    /// <summary>A button whose menu exports <paramref name="document"/>'s document as an HTML page or a PDF.</summary>
    /// <param name="document">The view of the document shown when the user picks a format.</param>
    public static IconButton Create(Func<DocumentView> document)
    {
        var html = LocBindings.Bind(new MenuItem(), MenuItem.HeaderProperty, nameof(Strings.MenuItem_ExportHtml));
        html.Click += (_, _) => _ = document().ExportHtmlAsync();
        var pdf = LocBindings.Bind(new MenuItem(), MenuItem.HeaderProperty, nameof(Strings.MenuItem_ExportPdf));
        pdf.Click += (_, _) => _ = document().ExportPdfAsync();
        return new IconButton(AppIcons.FileUp, nameof(Strings.MenuItem_Export))
        {
            Flyout = new MenuFlyout { Items = { html, pdf } },
        };
    }
}
