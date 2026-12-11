using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Polhem.Markdown;
using Polhem.Markdown.Avalonia;
using PolhemMd.AI;
using PolhemMd.Localization;
using PolhemMd.Theme;

namespace PolhemMd.Views;

/// <summary>
/// Shows the edits the model proposed in the editor for the user to accept or reject one by one or all together.
/// </summary>
/// <remarks>
/// The document is not touched until an edit is accepted: the text an edit replaces is marked, and the new text shows
/// in a card under it. Accepting replaces the range in one step, so one undo restores the text, and auto save never
/// writes a document that holds a proposal. The marks move with the user's own edits; an edit whose original text the
/// user changed can no longer be accepted.
/// </remarks>
internal sealed class EditReview
{
    private readonly MarkdownEditor _editor;
    private readonly Canvas _overlay;
    private readonly List<Proposal> _proposals = [];
    private readonly TextBlock _barText;
    private int _current;

    /// <param name="editor">The editor the edits are shown in.</param>
    /// <param name="overlay">A canvas laid over the editor, where the cards go.</param>
    public EditReview(MarkdownEditor editor, Canvas overlay)
    {
        _editor = editor;
        _overlay = overlay;

        _barText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        var previous = new IconButton(AppIcons.ChevronUp, nameof(Strings.Review_Previous));
        previous.Click += (_, _) => ShowChange(-1);
        var next = new IconButton(AppIcons.ChevronDown, nameof(Strings.Review_Next));
        next.Click += (_, _) => ShowChange(1);
        var rejectAll = new IconButton(AppIcons.X, nameof(Strings.Review_RejectAll));
        rejectAll.Click += (_, _) => RejectAll();
        var acceptAll = AcceptLook(new IconButton(AppIcons.CheckCheck, nameof(Strings.Review_AcceptAll)));
        acceptAll.Click += (_, _) => AcceptAll();
        var bar = new DockPanel { Margin = new Thickness(AppTheme.Space3, 0, AppTheme.Space1, 0), Height = 32 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { previous, next, new Border { Width = AppTheme.Space2 }, rejectAll, acceptAll },
        };
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);
        bar.Children.Add(_barText);
        Bar = new Border
        {
            Child = bar,
            Background = ProposalStyle.AddedBackground,
            BorderBrush = ProposalStyle.AddedBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            IsVisible = false,
        };

        // The count in the bar is in the interface language.
        Loc.Follow(this, () =>
        {
            if (_proposals.Count > 0)
            {
                Refresh();
            }
        });

        // The cards follow their text when the editor scrolls, wraps its lines again, or is resized.
        editor.ViewChanged += (_, _) => Place();
        editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == MarkdownEditor.MarkdownProperty && _proposals.Count > 0)
            {
                Refresh();
            }
        };
    }

    /// <summary>A bar that counts the edits waiting and accepts or rejects them all; it hides while none wait.</summary>
    public Border Bar { get; }

    public int PendingCount => _proposals.Count;

    /// <summary>Raised after edits were applied, with the ranges their new text now takes in the document.</summary>
    public event EventHandler<IReadOnlyList<(int Start, int Length)>>? Applied;

    /// <summary>The edits waiting for the user, in document order.</summary>
    internal IReadOnlyList<LocatedEdit> Pending() => [.. _proposals.Select(p => p.Edit)];

    /// <summary>
    /// Shows the edits. Any still waiting from an earlier proposal that overlap them are dropped, as the new ones
    /// replace them.
    /// </summary>
    public void Show(EditPlan plan)
    {
        foreach (var edit in plan.Edits)
        {
            foreach (var old in _proposals.Where(p => Overlaps(p, edit.Start, edit.Length)).ToList())
            {
                Remove(old);
            }
            var background = _editor.AddMark(edit.Start, edit.Length, MarkdownRangeMarkStyle.Background, ProposalStyle.RemovedBackground, this);
            var strike = _editor.AddMark(edit.Start, edit.Length, MarkdownRangeMarkStyle.Strikethrough, ProposalStyle.RemovedLine, this);
            var proposal = new Proposal(edit, background, strike);
            proposal.Card = CreateCard(proposal);
            _overlay.Children.Add(proposal.Card);
            _proposals.Add(proposal);
        }
        _proposals.Sort((a, b) => a.Background.Start.CompareTo(b.Background.Start));
        _current = 0;
        Refresh();
        if (_proposals.FirstOrDefault() is { } first)
        {
            Reveal(first.Background.Start);
        }
    }

    /// <summary>Applies every edit that still applies, as one step to undo.</summary>
    public void AcceptAll()
    {
        var applicable = _proposals.Where(IsApplicable).ToList();
        var replacements = applicable.Select(p => new MarkdownReplacement(p.Background.Start, p.Background.Length, p.Edit.Replacement)).ToList();
        Clear();
        if (replacements.Count > 0)
        {
            _editor.Replace(replacements);
            // Each edit's text starts where its original did, moved by what the edits before it added or removed.
            var applied = new List<(int Start, int Length)>();
            var shift = 0;
            foreach (var replacement in replacements.OrderBy(r => r.Start))
            {
                applied.Add((replacement.Start + shift, replacement.Text.Length));
                shift += replacement.Text.Length - replacement.Length;
            }
            Applied?.Invoke(this, applied);
        }
        _editor.Focus();
    }

    /// <summary>Scrolls to the next change waiting, or with a negative step the previous one, going round at the ends.</summary>
    internal void ShowChange(int step)
    {
        var count = _proposals.Count;
        if (count == 0)
        {
            return;
        }
        _current = (((_current + step) % count) + count) % count;
        Reveal(_proposals[_current].Background.Start);
    }

    /// <summary>
    /// Scrolls a change to the top of the editor only when its line is out of view. A change already in view stays
    /// where it is, so the document does not jump and stay scrolled after the review is over.
    /// </summary>
    private void Reveal(int offset)
    {
        if (_editor.GetTextBounds(offset, 0) is { } line && line.Top >= 0 && line.Bottom <= _editor.Bounds.Height)
        {
            return;
        }
        _editor.ScrollToSourceOffset(offset);
    }

    /// <summary>Which change <see cref="ShowChange"/> went to last, counted from the first in the document.</summary>
    internal int CurrentChange => _current;

    public void RejectAll()
    {
        Clear();
        _editor.Focus();
    }

    /// <summary>Drops every edit without changing the document, as when another document takes the window.</summary>
    public void Clear()
    {
        foreach (var proposal in _proposals.ToList())
        {
            Remove(proposal);
        }
        Refresh();
    }

    internal void Accept(int index) => Accept(_proposals[index]);

    internal void Reject(int index) => Reject(_proposals[index]);

    private void Accept(Proposal proposal)
    {
        if (!IsApplicable(proposal))
        {
            return;
        }
        var (start, length) = (proposal.Background.Start, proposal.Background.Length);
        Remove(proposal);
        _editor.Replace(start, length, proposal.Edit.Replacement);
        Applied?.Invoke(this, [(start, proposal.Edit.Replacement.Length)]);
        Refresh();
        _editor.Focus();
    }

    private void Reject(Proposal proposal)
    {
        Remove(proposal);
        Refresh();
        _editor.Focus();
    }

    /// <summary>Whether the marked text is still the text the edit was proposed for.</summary>
    private bool IsApplicable(Proposal proposal)
    {
        var mark = proposal.Background;
        var text = _editor.Markdown ?? string.Empty;
        return !mark.IsRemoved
            && mark.Length == proposal.Edit.Original.Length
            && mark.Start + mark.Length <= text.Length
            && text.AsSpan(mark.Start, mark.Length).SequenceEqual(proposal.Edit.Original);
    }

    private void Remove(Proposal proposal)
    {
        _editor.RemoveMark(proposal.Background);
        _editor.RemoveMark(proposal.Strike);
        if (proposal.Card is { } card)
        {
            _overlay.Children.Remove(card);
        }
        _proposals.Remove(proposal);
    }

    private void Refresh()
    {
        foreach (var proposal in _proposals.Where(p => p.Background.IsRemoved).ToList())
        {
            // The user deleted all of the text the edit was for, so there is nothing left to replace.
            Remove(proposal);
        }
        foreach (var proposal in _proposals)
        {
            proposal.AcceptButton!.IsEnabled = IsApplicable(proposal);
            ToolTip.SetTip(proposal.AcceptButton, Loc.T(proposal.AcceptButton.IsEnabled ? nameof(Strings.Action_Accept) : nameof(Strings.Review_TextChanged)));
        }
        var count = _proposals.Count;
        Bar.IsVisible = count > 0;
        _barText.Text = count == 1 ? Loc.T(nameof(Strings.Review_OneChange)) : Loc.F(nameof(Strings.Review_Changes), count);
        _current = Math.Min(_current, Math.Max(0, count - 1));
        Place();
    }

    private Border CreateCard(Proposal proposal)
    {
        var accept = AcceptLook(new IconButton(AppIcons.Check, nameof(Strings.Action_Accept)));
        ToolTip.SetShowOnDisabled(accept, true);
        accept.Click += (_, _) => Accept(proposal);
        var reject = new IconButton(AppIcons.X, nameof(Strings.Action_Reject));
        reject.Click += (_, _) => Reject(proposal);
        proposal.AcceptButton = accept;

        var replacement = proposal.Edit.Replacement;
        Control body = replacement.Length == 0
            ? AppTheme.Secondary(new TextBlock { Text = Loc.T(nameof(Strings.Review_DeleteMarked)), FontStyle = FontStyle.Italic })
            : new ScrollViewer
            {
                MaxHeight = 180,
                Content = new SelectableTextBlock
                {
                    Text = replacement,
                    TextWrapping = TextWrapping.Wrap,
                    FontFamily = _editor.CodeFontFamily,
                },
            };

        var card = ProposalStyle.Card(
            new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new Border { Background = ProposalStyle.AddedBackground, CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 4), Child = body },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { accept, reject } },
                },
            },
            ProposalStyle.AddedBorder);
        card.IsVisible = false;
        return card;
    }

    /// <summary>Draws the icon of a button that accepts an edit in the green of added text.</summary>
    internal static IconButton AcceptLook(IconButton button)
    {
        button.Foreground = ProposalStyle.AcceptForeground;
        return button;
    }

    /// <summary>Puts each card under its marked text, or hides it while that text is out of view.</summary>
    private void Place()
    {
        foreach (var proposal in _proposals)
        {
            var card = proposal.Card!;
            var mark = proposal.Background;
            if (mark.IsRemoved || _editor.GetTextBounds(mark.Start, Math.Max(mark.Length, 1)) is not { } bounds
                || _editor.TranslatePoint(bounds.BottomLeft, _overlay) is not { } point)
            {
                card.IsVisible = false;
                continue;
            }
            Canvas.SetLeft(card, Math.Max(4, Math.Min(point.X, _overlay.Bounds.Width - 200)));
            Canvas.SetTop(card, point.Y + 4);
            card.MaxWidth = Math.Max(200, Math.Min(560, _overlay.Bounds.Width - 16));
            card.IsVisible = true;
        }
    }

    private static bool Overlaps(Proposal proposal, int start, int length) =>
        !proposal.Background.IsRemoved && start < proposal.Background.Start + proposal.Background.Length && proposal.Background.Start < start + length;

    private sealed class Proposal(LocatedEdit edit, MarkdownRangeMark background, MarkdownRangeMark strike)
    {
        public LocatedEdit Edit { get; } = edit;

        public MarkdownRangeMark Background { get; } = background;

        public MarkdownRangeMark Strike { get; } = strike;

        public Border? Card { get; set; }

        public Button? AcceptButton { get; set; }
    }
}
