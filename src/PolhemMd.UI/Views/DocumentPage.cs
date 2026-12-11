using Avalonia.Controls;

namespace PolhemMd.Views;

/// <summary>The single-view UI's page for one document, with its name at the top.</summary>
internal sealed class DocumentPage : ContentPage
{
    public DocumentPage(string name)
    {
        Header = MainView.PageTitle(name);
    }

    protected override Type StyleKeyOverride => typeof(ContentPage);
}
