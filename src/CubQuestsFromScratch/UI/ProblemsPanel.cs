using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Панель проблем валидатора (html якорь problemsHTML): каждая проблема —
/// кликабельная (data-act="prob-goto"), переход открывает квест/блок.
/// </summary>
public sealed class ProblemsPanel : UserControl
{
    private readonly EditorContext _context;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _body;

    public ProblemsPanel() : this(new EditorContext())
    {
    }

    public ProblemsPanel(EditorContext context)
    {
        _context = context;

        _body = new StackPanel
        {
            Margin = new Thickness(10),
            Spacing = 8,
        };
        _scroll = new ScrollViewer { Content = _body };
        Content = _scroll;

        _context.Changed += OnContextChanged;
        _context.Selection.Changed += OnSelectionChanged;

        Rebuild();
    }

    private void OnContextChanged()
    {
        Rebuild();
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        Rebuild();
    }

    private void Rebuild()
    {
        _body.Children.Clear();

        var project = _context.ActiveProject;
        var issues = project is null ? Array.Empty<ValidationIssue>() : _context.Validator.Validate(project);

        if (issues.Count == 0)
        {
            _body.Children.Add(new TextBlock
            {
                Text = "✓ Ошибок нет — квесты готовы к экспорте",
            });
            return;
        }

        foreach (var issue in issues)
        {
            var item = new StackPanel { Spacing = 2 };
            var msg = new TextBlock
            {
                Text = issue.Message,
            };
            var file = new TextBlock
            {
                Text = issue.File,
                FontSize = 11,
            };
            item.Children.Add(msg);
            item.Children.Add(file);
            var button = new Button { Content = item };
            button.Click += (_, _) => GoToIssue(issue);
            _body.Children.Add(button);
        }
    }

    public void GoToIssue(ValidationIssue issue)
    {
        _context.Qid = issue.QuestId;
        if (issue.BlockId is { Length: > 0 } blockId)
        {
            _context.Selection.Set(blockId);
        }
        else
        {
            _context.Selection.SelectQuest();
        }

        _context.RightTab = "ins";
        _context.Refresh();
    }
}
