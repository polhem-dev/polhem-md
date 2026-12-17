using Avalonia.Controls;
using Avalonia.Media;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Settings;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// The user's own commands: a name, the instruction sent to the model, and the model it runs on. The page edits copies;
/// nothing changes until <see cref="Apply"/>.
/// </summary>
internal sealed class CommandSettingsPage : UserControl
{
    private readonly List<CustomCommand> _drafts;
    private readonly Func<IReadOnlyList<(string Id, string Name)>> _models;
    private readonly ListBox _list;
    private readonly TextBox _name;
    private readonly TextBox _prompt;
    private readonly ComboBox _model;
    private readonly Control _form;
    private readonly TextBlock _empty;
    private IReadOnlyList<(string Id, string Name)> _modelChoices = [];
    private bool _updating;

    /// <param name="settings">The settings the commands are read from.</param>
    /// <param name="models">The models as the settings window shows them, which a command can run on.</param>
    public CommandSettingsPage(AppSettings settings, Func<IReadOnlyList<(string Id, string Name)>> models)
    {
        _drafts = [.. settings.Commands.Select(c => new CustomCommand { Id = c.Id, Name = c.Name, Prompt = c.Prompt, ModelId = c.ModelId })];
        _models = models;

        _list = new ListBox();
        _list.SelectionChanged += (_, _) => ShowSelected();
        var add = new IconButton(AppIcons.Plus, nameof(Strings.Command_Add));
        add.Click += (_, _) => AddCommand();
        var remove = new IconButton(AppIcons.Minus, nameof(Strings.Command_Remove));
        remove.Click += (_, _) => RemoveSelected();

        _name = LocBindings.Bind(new TextBox(), TextBox.PlaceholderTextProperty, nameof(Strings.Command_NamePlaceholder));
        _prompt = LocBindings.Bind(
            new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 110 },
            TextBox.PlaceholderTextProperty,
            nameof(Strings.Command_PromptPlaceholder));
        _model = new ComboBox { MinWidth = 200 };
        _name.TextChanged += (_, _) => StoreFields();
        _prompt.TextChanged += (_, _) => StoreFields();
        _model.SelectionChanged += (_, _) => StoreFields();

        _form = SettingsLayout.Form(
            (nameof(Strings.Label_Name), _name),
            (nameof(Strings.Label_Instruction), _prompt),
            (nameof(Strings.Label_Model), _model));
        _empty = SettingsLayout.Note(nameof(Strings.Command_Empty));
        // Above the list, as the Models page puts its own, since it is about the page and not the command chosen.
        var intro = SettingsLayout.Note(() => Loc.F(
            nameof(Strings.Command_Note),
            Shortcuts.Display(Shortcuts.Command(Avalonia.Input.Key.J)),
            string.Join(Loc.T(nameof(Strings.List_Separator)), CommandLibrary.BuiltIn.Select(c => c.Name))));
        intro.Margin = new Avalonia.Thickness(0, 0, 0, AppTheme.Space3);
        DockPanel.SetDock(intro, Dock.Top);

        Content = new DockPanel
        {
            Children = { intro, SettingsLayout.ListAndForm(_list, add, remove, new Panel { Children = { _form, _empty } }) },
        };
        RefreshModels();
        RefreshList(_drafts.FirstOrDefault());
        // "Default model" and "New command" are in the interface language.
        Loc.Follow(this, () =>
        {
            RefreshModels();
            RefreshList(Selected);
        });
    }

    /// <summary>Reads the models again, after they were changed on the models page.</summary>
    public void RefreshModels()
    {
        _modelChoices = _models();
        _updating = true;
        _model.ItemsSource = new[] { Loc.T(nameof(Strings.Command_DefaultModel)) }.Concat(_modelChoices.Select(m => m.Name)).ToList();
        _updating = false;
        ShowSelected();
    }

    /// <summary>Returns what is wrong with a command, choosing it, or <see langword="null"/> when every command can be saved.</summary>
    public string? Validate()
    {
        foreach (var draft in _drafts.Where(d => !IsBlank(d)))
        {
            string? error = null;
            if (draft.Name.Trim().Length == 0)
            {
                error = Loc.T(nameof(Strings.Command_NameError));
            }
            else if (draft.Prompt.Trim().Length == 0)
            {
                error = Loc.F(nameof(Strings.Command_PromptError), draft.Name.Trim());
            }
            if (error is not null)
            {
                _list.SelectedIndex = _drafts.IndexOf(draft);
                return error;
            }
        }
        return null;
    }

    /// <summary>Writes the commands to the settings; blank ones are dropped, as is a model that no longer exists.</summary>
    public void Apply(AppSettings settings)
    {
        settings.Commands =
        [
            .. _drafts.Where(d => !IsBlank(d)).Select(d => new CustomCommand
            {
                Id = d.Id,
                Name = d.Name.Trim(),
                Prompt = d.Prompt.Trim(),
                ModelId = settings.Models.Any(m => m.Id == d.ModelId) ? d.ModelId : null,
            }),
        ];
    }

    /// <summary>Raised when the user adds, removes or changes a command, so there is something to save.</summary>
    public event EventHandler? Edited;

    private CustomCommand? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _drafts.Count ? _drafts[_list.SelectedIndex] : null;

    private void AddCommand()
    {
        var draft = new CustomCommand();
        _drafts.Add(draft);
        RefreshList(draft);
        Edited?.Invoke(this, EventArgs.Empty);
        _name.Focus();
    }

    private void RemoveSelected()
    {
        if (Selected is not { } draft)
        {
            return;
        }
        var index = _drafts.IndexOf(draft);
        _drafts.Remove(draft);
        RefreshList(_drafts.Count == 0 ? null : _drafts[Math.Min(index, _drafts.Count - 1)]);
        Edited?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshList(CustomCommand? select)
    {
        _updating = true;
        _list.ItemsSource = _drafts.Select(d => d.Name.Trim().Length > 0 ? d.Name.Trim() : Loc.T(nameof(Strings.Command_New))).ToList();
        _list.SelectedIndex = select is null ? -1 : _drafts.IndexOf(select);
        _updating = false;
        ShowSelected();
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
        _name.Text = draft.Name;
        _prompt.Text = draft.Prompt;
        var index = _modelChoices.ToList().FindIndex(m => m.Id == draft.ModelId);
        _model.SelectedIndex = index + 1;
        _updating = false;
    }

    private void StoreFields()
    {
        if (_updating || Selected is not { } draft)
        {
            return;
        }
        var renamed = !string.Equals(draft.Name, _name.Text ?? string.Empty, StringComparison.Ordinal);
        var modelId = _model.SelectedIndex > 0 && _model.SelectedIndex <= _modelChoices.Count ? _modelChoices[_model.SelectedIndex - 1].Id : null;
        // Filling the fields and the model list also lands here, so only a value that differs counts as an edit.
        var changed = renamed
            || !string.Equals(draft.Prompt, _prompt.Text ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(draft.ModelId, modelId, StringComparison.Ordinal);
        draft.Name = _name.Text ?? string.Empty;
        draft.Prompt = _prompt.Text ?? string.Empty;
        draft.ModelId = modelId;
        if (renamed)
        {
            RefreshList(draft);
        }
        if (changed)
        {
            Edited?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool IsBlank(CustomCommand command) => command.Name.Trim().Length == 0 && command.Prompt.Trim().Length == 0;
}
