namespace PolhemMd.Views;

/// <summary>The files of the folder the user includes in the AI chat.</summary>
internal sealed partial class FolderSidebar
{
    private readonly List<string> _included = [];

    /// <summary>The files the user included in the AI chat changed.</summary>
    public event EventHandler? IncludedChanged;

    /// <summary>The files the user included in the AI chat, in the order they were included.</summary>
    public IReadOnlyList<string> IncludedFiles => _included;

    /// <summary>Includes a file in the AI chat, or takes it out.</summary>
    public void SetIncluded(string path, bool include)
    {
        var index = _included.FindIndex(p => AppSession.PathsEqual(p, path));
        if (include == index >= 0)
        {
            return;
        }
        if (include)
        {
            _included.Add(path);
        }
        else
        {
            _included.RemoveAt(index);
        }
        Refresh();
        IncludedChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool IsIncluded(string path) => _included.Exists(p => AppSession.PathsEqual(p, path));

    private void ClearIncluded()
    {
        if (_included.Count > 0)
        {
            // The included files belong to the folder that was shown.
            _included.Clear();
            IncludedChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
