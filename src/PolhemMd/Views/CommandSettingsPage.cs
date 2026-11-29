using Avalonia.Controls;
using Avalonia.Media;
using PolhemMd.AI;
using PolhemMd.Settings;

namespace PolhemMd.Views;

/// <summary>
/// The user's own commands: a name, the instruction sent to the model, and the model it runs on. The page edits copies;
/// nothing changes until <see cref="Apply"/>.
/// </summary>
internal sealed class CommandSettingsPage : UserControl
{
    private const string DefaultModelChoice = "Default model";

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
        var add = new Button();
        ToolTip.SetTip(add, "Add a command");
        add.Click += (_, _) => AddCommand();
        var remove = new Button();
        ToolTip.SetTip(remove, "Remove the command");
        remove.Click += (_, _) => RemoveSelected();

        _name = new TextBox { PlaceholderText = "Newsletter tone" };
        _prompt = new TextBox
        {
            PlaceholderText = "What to do with the text, such as: Rewrite this in a friendly tone for a newsletter.",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 110,
        };
        _model = new ComboBox { MinWidth = 200 };
        _name.TextChanged += (_, _) => StoreFields();
        _prompt.TextChanged += (_, _) => StoreFields();
        _model.SelectionChanged += (_, _) => StoreFields();

        _form = SettingsLayout.Form(("Name", _name), ("Instruction", _prompt), ("Model", _model));
        _empty = SettingsLayout.Note("Save the instructions you use often as commands with +.");
        var builtIn = string.Join(", ", CommandLibrary.BuiltIn.Select(c => c.Name));
        var notes = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new Panel { Children = { _form, _empty } },
                SettingsLayout.Note(
                    $"Commands run on the selection with {Shortcuts.Command(Avalonia.Input.Key.J).ToString("p", null)} in the editor, "
                    + "and type / in the chat to put one in the prompt. In the chat, a command uses the chat's model. "
                    + $"Built in: {builtIn}."),
            },
        };

        Content = SettingsLayout.ListAndForm(_list, add, remove, notes);
        RefreshModels();
        RefreshList(_drafts.FirstOrDefault());
    }

    /// <summary>Reads the models again, after they were changed on the models page.</summary>
    public void RefreshModels()
    {
        _modelChoices = _models();
        _updating = true;
        _model.ItemsSource = new[] { DefaultModelChoice }.Concat(_modelChoices.Select(m => m.Name)).ToList();
        _updating = false;
        ShowSelected();
    }

    /// <summary>Returns what is wrong with a command, choosing it, or <see langword="null"/> when every command can be saved.</summary>
    public string? Validate()
    {
        foreach (var draft in _drafts.Where(d => !IsBlank(d)))
        {
            var error = draft.Name.Trim().Length == 0 ? "Enter a name for the command."
                : draft.Prompt.Trim().Length == 0 ? $"{draft.Name.Trim()}: enter the instruction the command sends."
                : null;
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

    private CustomCommand? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _drafts.Count ? _drafts[_list.SelectedIndex] : null;

    private void AddCommand()
    {
        var draft = new CustomCommand();
        _drafts.Add(draft);
        RefreshList(draft);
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
    }

    private void RefreshList(CustomCommand? select)
    {
        _updating = true;
        _list.ItemsSource = _drafts.Select(d => d.Name.Trim().Length > 0 ? d.Name.Trim() : "New command").ToList();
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
        draft.Name = _name.Text ?? string.Empty;
        draft.Prompt = _prompt.Text ?? string.Empty;
        draft.ModelId = _model.SelectedIndex > 0 && _model.SelectedIndex <= _modelChoices.Count ? _modelChoices[_model.SelectedIndex - 1].Id : null;
        if (renamed)
        {
            RefreshList(draft);
        }
    }

    private static bool IsBlank(CustomCommand command) => command.Name.Trim().Length == 0 && command.Prompt.Trim().Length == 0;
}
