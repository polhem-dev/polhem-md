namespace PolhemMd.Settings;

/// <summary>
/// What a document window showed before it had a Read and an Edit mode. Settings saved then are read into
/// <see cref="AppSettings.Mode"/> and <see cref="AppSettings.SplitPreview"/>.
/// </summary>
internal enum ViewMode
{
    /// <summary>The editor and the preview side by side.</summary>
    Split,
    EditorOnly,
    PreviewOnly,
}
