using Avalonia.Controls;
using PolhemMd.AI;
using PolhemMd.Credentials;
using PolhemMd.Settings;
using PolhemMd.Theme;
using PolhemMd.Localization;

namespace PolhemMd.Views;

/// <summary>
/// The models the user connects, each with its address, model name and API key, and which of them is the default. The
/// page edits copies; nothing changes until <see cref="Apply"/>.
/// </summary>
internal sealed class ModelSettingsPage : UserControl
{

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
    private readonly CheckBox _keepKeys;
    private readonly TextBlock _appleNote;
    private readonly TextBlock _localNote;
    private readonly string? _pageOrigin;
    private readonly Control _form;
    private readonly TextBlock _empty;
    private readonly System.Runtime.CompilerServices.StrongBox<bool> _filling = new();
    private ICredentialStore? _store;
    private string? _defaultId;
    private bool _updating;

    /// <param name="settings">The settings whose models the page edits.</param>
    /// <param name="pageOrigin">The origin of the web page the app runs in, if it runs in one.</param>
    public ModelSettingsPage(AppSettings settings, string? pageOrigin = null)
    {
        _pageOrigin = pageOrigin;
        _drafts = [.. settings.Models.Select(m => new Draft(m.Id) { Name = m.Name, BaseUrl = m.BaseUrl, ModelName = m.ModelName })];
        _savedIds = [.. settings.Models.Select(m => m.Id)];
        _defaultId = settings.DefaultModel?.Id;

        _list = new ListBox();
        _list.SelectionChanged += (_, _) => ShowSelected();
        var add = new IconButton(AppIcons.Plus, nameof(Strings.Model_Add));
        add.Click += (_, _) => AddModel();
        var remove = new IconButton(AppIcons.Minus, nameof(Strings.Model_Remove));
        remove.Click += (_, _) => RemoveSelected();

        _preset = new ComboBox { MinWidth = 200 };
        SettingsLayout.Choices(_preset, () => [Loc.T(nameof(Strings.Model_ChooseTemplate)), .. ModelPreset.All.Select(p => p.Name)], 0, _filling);
        _preset.SelectionChanged += (_, _) => ApplyPreset();
        _name = LocBindings.Bind(new TextBox(), TextBox.PlaceholderTextProperty, nameof(Strings.Model_NamePlaceholder));
        _baseUrl = new TextBox { PlaceholderText = "https://api.openai.com/v1" };
        _apiKey = new TextBox { PasswordChar = '•', IsEnabled = false };
        _modelName = LocBindings.Bind(new TextBox(), TextBox.PlaceholderTextProperty, nameof(Strings.Model_ModelPlaceholder));
        _isDefault = LocBindings.Bind(new CheckBox(), ContentProperty, nameof(Strings.Model_UseByDefault));
        _keyNote = AppTheme.Secondary(new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 });
        // Where the user chooses whether keys are kept at all, as in a browser, the choice stands in for the note.
        _keepKeys = new CheckBox
        {
            IsVisible = false,
            Content = new StackPanel
            {
                Children =
                {
                    LocBindings.Bind(new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap }, TextBlock.TextProperty, nameof(Strings.Model_KeepKeys)),
                    LocBindings.Bind(AppTheme.Secondary(new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 }), TextBlock.TextProperty, nameof(Strings.Model_KeepKeysNote)),
                },
            },
        };
        _keepKeys.IsCheckedChanged += (_, _) =>
        {
            if (!_updating)
            {
                Edited?.Invoke(this, EventArgs.Empty);
            }
        };
        _appleNote = AppTheme.Secondary(new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, IsVisible = false });
        _localNote = AppTheme.Secondary(new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, IsVisible = false });
        foreach (var box in new[] { _name, _baseUrl, _apiKey, _modelName })
        {
            box.TextChanged += (_, _) => StoreFields();
        }
        _isDefault.IsCheckedChanged += (_, _) => StoreFields();

        _form = SettingsLayout.Form(
            (nameof(Strings.Label_Template), _preset),
            (nameof(Strings.Label_Name), _name),
            (nameof(Strings.Label_BaseUrl), _baseUrl),
            // One row for both notes: a grid row left empty still takes its spacing.
            (string.Empty, new StackPanel { Children = { _appleNote, _localNote } }),
            (nameof(Strings.Label_ApiKey), _apiKey),
            (string.Empty, _keyNote),
            (string.Empty, _keepKeys),
            (nameof(Strings.Label_Model), _modelName),
            (string.Empty, _isDefault));
        _empty = SettingsLayout.Note(nameof(Strings.Model_Empty));
        var right = new Panel { Children = { _form, _empty } };

        Content = SettingsLayout.ListAndForm(_list, add, remove, right);
        RefreshList(_drafts.FirstOrDefault());
        // The texts that depend on the page's state are set again in a new language.
        Loc.Follow(this, () =>
        {
            ShowKeyState();
            RefreshList(Selected);
            ShowAppleState();
        });
    }

    /// <summary>Whether the keys are kept, where the store lets the user choose; hidden where it does not.</summary>
    internal CheckBox KeepKeys => _keepKeys;

    /// <summary>Says where the keys are kept, where the store does not let the user choose.</summary>
    internal TextBlock KeyNote => _keyNote;

    /// <summary>Raised when a model is added, removed or renamed, for the pages that offer the models.</summary>
    public event EventHandler? ModelsChanged;

    /// <summary>Raised when the user adds, removes or changes a model, so there is something to save.</summary>
    public event EventHandler? Edited;

    /// <summary>The models as they stand on the page, by ID and name.</summary>
    public IReadOnlyList<(string Id, string Name)> Models() =>
        [.. _drafts.Where(d => !d.IsBlank).Select(d => (d.Id, d.DisplayName))];

    /// <summary>Reads the stored API keys. Returns a message when the store could not read one.</summary>
    public async Task<string?> LoadKeysAsync(ICredentialStore store)
    {
        var drafts = _drafts.ToList();
        var accounts = drafts.Select(d => new ModelSettings { Id = d.Id }.CredentialAccount).ToList();
        // The keychain can wait for the user to allow it in a system dialog, so the keys are read off the UI thread.
        var (keys, error) = await Task.Run(() => ReadKeys(store, accounts));
        for (var i = 0; i < drafts.Count; i++)
        {
            drafts[i].StoredKey = keys[i];
            drafts[i].Key = keys[i] ?? string.Empty;
        }
        _store = store;
        if (store is IOptionalCredentialStore optional)
        {
            _updating = true;
            _keepKeys.IsChecked = optional.KeepsSecrets;
            _updating = false;
        }
        ShowKeyState();
        _apiKey.IsEnabled = true;
        ShowSelected();
        return error;
    }

    private static (string?[] Keys, string? Error) ReadKeys(ICredentialStore store, List<string> accounts)
    {
        var keys = new string?[accounts.Count];
        string? error = null;
        for (var i = 0; i < accounts.Count; i++)
        {
            try
            {
                keys[i] = store.Get(accounts[i]);
            }
            catch (CredentialStoreException ex)
            {
                error = ex.Message;
            }
        }
        return (keys, error);
    }

    /// <summary>Returns what is wrong with a model, choosing it, or <see langword="null"/> when every model can be saved.</summary>
    public string? Validate()
    {
        foreach (var draft in _drafts.Where(d => !d.IsBlank))
        {
            string? error = null;
            if (!Uri.TryCreate(draft.BaseUrl.Trim(), UriKind.Absolute, out var uri) || !ModelSettings.IsAddress(uri))
            {
                error = Loc.T(nameof(Strings.Model_BaseUrlError));
            }
            else if (draft.ModelName.Trim().Length == 0)
            {
                error = Loc.T(nameof(Strings.Model_NameError));
            }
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
        if (store is IOptionalCredentialStore optional)
        {
            optional.KeepsSecrets = _keepKeys.IsChecked == true;
        }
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

    /// <summary>Says where the keys are kept, once the store is known, and what the key box is for.</summary>
    private void ShowKeyState()
    {
        if (_store is null)
        {
            _keyNote.Text = string.Empty;
        }
        else
        {
            _keyNote.Text = _store.IsPersistent ? Loc.F(nameof(Strings.Model_KeyKept), _store.Description) : Loc.T(nameof(Strings.Model_KeyInMemory));
        }
        _apiKey.PlaceholderText = Loc.T(_store is null ? nameof(Strings.Model_Loading) : nameof(Strings.Model_KeyNotNeeded));
    }

    private Draft? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _drafts.Count ? _drafts[_list.SelectedIndex] : null;

    private void AddModel()
    {
        var draft = new Draft(Guid.NewGuid().ToString("N"));
        _drafts.Add(draft);
        _defaultId ??= draft.Id;
        RefreshList(draft);
        Edited?.Invoke(this, EventArgs.Empty);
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
        Edited?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshList(Draft? select)
    {
        _updating = true;
        _list.ItemsSource = _drafts.Select(d => d.Id == _defaultId && _drafts.Count > 1 ? Loc.F(nameof(Strings.Model_Default), d.DisplayName) : d.DisplayName).ToList();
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
        ShowAppleState();
    }

    /// <summary>
    /// For Apple's on-device model, says whether it can be used on this computer, and if not, what to do: it has no
    /// key or server to get wrong, so this is what can stand in its way.
    /// </summary>
    private void ShowAppleState()
    {
        var apple = Selected is { } draft && new ModelSettings { BaseUrl = draft.BaseUrl }.IsAppleOnDevice;
        _appleNote.IsVisible = apple;
        // The model takes no key, so where a key would be kept says nothing about it.
        var choosing = _store is IOptionalCredentialStore;
        _keyNote.IsVisible = !apple && !choosing;
        _keepKeys.IsVisible = choosing;
        _appleNote.Text = apple ? AppleModelMessages.Availability(AppleModelSupport.CurrentAvailability()) : string.Empty;
        var local = _pageOrigin is not null && Selected is { } selected && IsLocalServer(selected.BaseUrl);
        _localNote.IsVisible = local;
        _localNote.Text = local ? Loc.F(nameof(Strings.Model_LocalServerOrigin), _pageOrigin!) : string.Empty;
    }

    /// <summary>The note a web page shows for a local server, which answers it only once it allows the page; for tests.</summary>
    internal string? LocalServerNote => _localNote.IsVisible ? _localNote.Text : null;

    /// <summary>Whether <paramref name="baseUrl"/> is a server on this computer, such as Ollama or LM Studio.</summary>
    private static bool IsLocalServer(string baseUrl) =>
        Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase));

    private void StoreFields()
    {
        if (_updating || Selected is not { } draft)
        {
            return;
        }
        var renamed = !string.Equals(draft.Name, _name.Text ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(draft.ModelName, _modelName.Text ?? string.Empty, StringComparison.Ordinal);
        // Filling the fields also lands here, so only a value that differs counts as an edit.
        var changed = renamed
            || !string.Equals(draft.BaseUrl, _baseUrl.Text ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(draft.Key, _apiKey.Text ?? string.Empty, StringComparison.Ordinal);
        draft.Name = _name.Text ?? string.Empty;
        draft.BaseUrl = _baseUrl.Text ?? string.Empty;
        draft.Key = _apiKey.Text ?? string.Empty;
        draft.ModelName = _modelName.Text ?? string.Empty;
        ShowAppleState();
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
        if (changed || defaultChanged)
        {
            Edited?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ApplyPreset()
    {
        if (_updating || _filling.Value || _preset.SelectedIndex <= 0 || Selected is null)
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

        public string DisplayName
        {
            get
            {
                if (Name.Trim().Length > 0)
                {
                    return Name.Trim();
                }
                return ModelName.Trim().Length > 0 ? ModelName.Trim() : Loc.T(nameof(Strings.Model_New));
            }
        }

        public bool IsBlank =>
            Name.Trim().Length == 0 && BaseUrl.Trim().Length == 0 && ModelName.Trim().Length == 0 && Key.Trim().Length == 0;
    }
}
