using Avalonia.Controls;
using PolhemMd.Credentials;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// The models the user connects, each with its address, model name and API key, and which of them is the default. The
/// page edits copies; nothing changes until <see cref="Apply"/>.
/// </summary>
internal sealed class ModelSettingsPage : UserControl
{
    private static readonly string[] s_presets = ["Choose a template…", .. ModelPreset.All.Select(p => p.Name)];

    private readonly List<Draft> _drafts;
    private readonly HashSet<string> _savedIds;
    private readonly ListBox _list;
    private readonly ComboBox _preset;
    private readonly TextBox _name;
    private readonly TextBox _baseUrl;
    private readonly TextBox _apiKey;
    private readonly TextBox _modelName;
    private readonly CheckBox _isDefault;
    private readonly TextBlock _keyNote;
    private readonly Control _form;
    private readonly TextBlock _empty;
    private string? _defaultId;
    private bool _updating;

    public ModelSettingsPage(AppSettings settings)
    {
        _drafts = [.. settings.Models.Select(m => new Draft(m.Id) { Name = m.Name, BaseUrl = m.BaseUrl, ModelName = m.ModelName })];
        _savedIds = [.. settings.Models.Select(m => m.Id)];
        _defaultId = settings.DefaultModel?.Id;

        _list = new ListBox();
        _list.SelectionChanged += (_, _) => ShowSelected();
        var add = new Button();
        ToolTip.SetTip(add, "Add a model");
        add.Click += (_, _) => AddModel();
        var remove = new Button();
        ToolTip.SetTip(remove, "Remove the model");
        remove.Click += (_, _) => RemoveSelected();

        _preset = new ComboBox { ItemsSource = s_presets, SelectedIndex = 0, MinWidth = 200 };
        _preset.SelectionChanged += (_, _) => ApplyPreset();
        _name = new TextBox { PlaceholderText = "My model" };
        _baseUrl = new TextBox { PlaceholderText = "https://api.openai.com/v1" };
        _apiKey = new TextBox { PasswordChar = '•', PlaceholderText = "Loading…", IsEnabled = false };
        _modelName = new TextBox { PlaceholderText = "The model name the service expects" };
        _isDefault = new CheckBox { Content = "Use by default" };
        _keyNote = SettingsLayout.Note(string.Empty);
        foreach (var box in new[] { _name, _baseUrl, _apiKey, _modelName })
        {
            box.TextChanged += (_, _) => StoreFields();
        }
        _isDefault.IsCheckedChanged += (_, _) => StoreFields();

        _form = SettingsLayout.Form(
            ("Template", _preset),
            ("Name", _name),
            ("Base URL", _baseUrl),
            ("API key", _apiKey),
            (string.Empty, _keyNote),
            ("Model", _modelName),
            (string.Empty, _isDefault));
        _empty = SettingsLayout.Note("No model is connected. Add one with + to ask the AI for help; the editor works without one.");
        var right = new Panel { Children = { _form, _empty } };

        Content = SettingsLayout.ListAndForm(_list, add, remove, right);
        RefreshList(_drafts.FirstOrDefault());
    }

    /// <summary>Raised when a model is added, removed or renamed, for the pages that offer the models.</summary>
    public event EventHandler? ModelsChanged;

    /// <summary>The models as they stand on the page, by ID and name.</summary>
    public IReadOnlyList<(string Id, string Name)> Models =>
        [.. _drafts.Where(d => !d.IsBlank).Select(d => (d.Id, d.DisplayName))];

    /// <summary>Reads the stored API keys. Returns a message when the store could not read one.</summary>
    public string? LoadKeys(ICredentialStore store)
    {
        string? error = null;
        foreach (var draft in _drafts)
        {
            try
            {
                draft.StoredKey = store.Get(new ModelSettings { Id = draft.Id }.CredentialAccount);
                draft.Key = draft.StoredKey ?? string.Empty;
            }
            catch (CredentialStoreException ex)
            {
                error = ex.Message;
            }
        }
        _keyNote.Text = store.IsPersistent
            ? $"The key is kept in {store.Description}, not in the settings file."
            : "This system has no keyring, so the key is kept in memory and must be entered again after Polhem MD restarts.";
        _apiKey.PlaceholderText = "Not needed for a local server";
        _apiKey.IsEnabled = true;
        ShowSelected();
        return error;
    }

    /// <summary>Returns what is wrong with a model, choosing it, or <see langword="null"/> when every model can be saved.</summary>
    public string? Validate()
    {
        foreach (var draft in _drafts.Where(d => !d.IsBlank))
        {
            var error = !Uri.TryCreate(draft.BaseUrl.Trim(), UriKind.Absolute, out var uri) || !ModelSettings.IsHttp(uri)
                ? "Enter the base URL as a full http or https address, such as https://api.openai.com/v1."
                : draft.ModelName.Trim().Length == 0 ? "Enter the name of the model to use." : null;
            if (error is not null)
            {
                _list.SelectedIndex = _drafts.IndexOf(draft);
                return $"{draft.DisplayName}: {error}";
            }
        }
        return null;
    }

    /// <summary>Writes the models to the settings and their keys to the store; blank models are dropped.</summary>
    /// <exception cref="CredentialStoreException">The store could not write or remove a key.</exception>
    public void Apply(AppSettings settings, ICredentialStore? store)
    {
        var kept = _drafts.Where(d => !d.IsBlank).ToList();
        foreach (var draft in kept)
        {
            var account = new ModelSettings { Id = draft.Id }.CredentialAccount;
            var key = draft.Key.Trim();
            if (!string.Equals(key, draft.StoredKey ?? string.Empty, StringComparison.Ordinal))
            {
                if (key.Length > 0)
                {
                    store?.Set(account, key);
                }
                else
                {
                    store?.Remove(account);
                }
                draft.StoredKey = key.Length > 0 ? key : null;
            }
        }
        foreach (var removed in _savedIds.Except(kept.Select(d => d.Id)).ToList())
        {
            store?.Remove(new ModelSettings { Id = removed }.CredentialAccount);
            _savedIds.Remove(removed);
        }
        settings.Models =
        [
            .. kept.Select(d => new ModelSettings
            {
                Id = d.Id,
                Name = d.DisplayName,
                BaseUrl = d.BaseUrl.Trim(),
                ModelName = d.ModelName.Trim(),
            }),
        ];
        settings.DefaultModelId = kept.Any(d => d.Id == _defaultId) ? _defaultId : null;
    }

    private Draft? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _drafts.Count ? _drafts[_list.SelectedIndex] : null;

    private void AddModel()
    {
        var draft = new Draft(Guid.NewGuid().ToString("N"));
        _drafts.Add(draft);
        _defaultId ??= draft.Id;
        RefreshList(draft);
        _preset.Focus();
    }

    private void RemoveSelected()
    {
        if (Selected is not { } draft)
        {
            return;
        }
        var index = _drafts.IndexOf(draft);
        _drafts.Remove(draft);
        if (_defaultId == draft.Id)
        {
            _defaultId = _drafts.FirstOrDefault()?.Id;
        }
        RefreshList(_drafts.Count == 0 ? null : _drafts[Math.Min(index, _drafts.Count - 1)]);
    }

    private void RefreshList(Draft? select)
    {
        _updating = true;
        _list.ItemsSource = _drafts.Select(d => d.Id == _defaultId && _drafts.Count > 1 ? $"{d.DisplayName} (default)" : d.DisplayName).ToList();
        _list.SelectedIndex = select is null ? -1 : _drafts.IndexOf(select);
        _updating = false;
        ShowSelected();
        ModelsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowSelected()
    {
        if (_updating)
        {
            return;
        }
        var draft = Selected;
        _form.IsVisible = draft is not null;
        _empty.IsVisible = draft is null;
        if (draft is null)
        {
            return;
        }
        _updating = true;
        _preset.SelectedIndex = 0;
        _name.Text = draft.Name;
        _baseUrl.Text = draft.BaseUrl;
        _apiKey.Text = draft.Key;
        _modelName.Text = draft.ModelName;
        _isDefault.IsChecked = draft.Id == _defaultId;
        _isDefault.IsEnabled = _drafts.Count > 1;
        _updating = false;
    }

    private void StoreFields()
    {
        if (_updating || Selected is not { } draft)
        {
            return;
        }
        var renamed = !string.Equals(draft.Name, _name.Text ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(draft.ModelName, _modelName.Text ?? string.Empty, StringComparison.Ordinal);
        draft.Name = _name.Text ?? string.Empty;
        draft.BaseUrl = _baseUrl.Text ?? string.Empty;
        draft.Key = _apiKey.Text ?? string.Empty;
        draft.ModelName = _modelName.Text ?? string.Empty;
        var defaultChanged = false;
        if (_isDefault.IsChecked == true && _defaultId != draft.Id)
        {
            _defaultId = draft.Id;
            defaultChanged = true;
        }
        else if (_isDefault.IsChecked != true && _defaultId == draft.Id)
        {
            // Another model becomes the default by checking it there, so the default stays checked here.
            _updating = true;
            _isDefault.IsChecked = true;
            _updating = false;
        }
        if (renamed || defaultChanged)
        {
            RefreshList(draft);
        }
    }

    private void ApplyPreset()
    {
        if (_updating || _preset.SelectedIndex <= 0 || Selected is null)
        {
            return;
        }
        var preset = ModelPreset.All[_preset.SelectedIndex - 1];
        _name.Text = preset.Name;
        _baseUrl.Text = preset.BaseUrl;
        _modelName.Text = preset.ModelName;
    }

    /// <summary>A model as the page edits it, with the key typed and the key the store holds.</summary>
    private sealed class Draft(string id)
    {
        public string Id { get; } = id;

        public string Name { get; set; } = string.Empty;

        public string BaseUrl { get; set; } = string.Empty;

        public string ModelName { get; set; } = string.Empty;

        public string Key { get; set; } = string.Empty;

        public string? StoredKey { get; set; }

        public string DisplayName =>
            Name.Trim().Length > 0 ? Name.Trim() : ModelName.Trim().Length > 0 ? ModelName.Trim() : "New model";

        public bool IsBlank =>
            Name.Trim().Length == 0 && BaseUrl.Trim().Length == 0 && ModelName.Trim().Length == 0 && Key.Trim().Length == 0;
    }
}
