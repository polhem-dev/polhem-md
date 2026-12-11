namespace PolhemMd.Theme;

/// <summary>
/// The column the preview's text is in: centred in a wide pane, no wider than a comfortable reading width. An exported
/// page lays its text out in the same column.
/// </summary>
internal static class PreviewColumn
{
    /// <summary>The widest the column grows, its padding included.</summary>
    public const double MaxWidth = 820;

    /// <summary>The space at the left and the right of the text.</summary>
    public const double SidePadding = 32;

    /// <summary>The space above the text.</summary>
    public const double TopPadding = 20;

    /// <summary>The space below the text.</summary>
    public const double BottomPadding = 40;

    /// <summary>The widest the text itself grows.</summary>
    public const double TextMaxWidth = MaxWidth - (2 * SidePadding);
}
