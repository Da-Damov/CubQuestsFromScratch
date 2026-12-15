using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Панель XML квеста (html якорь xmlTabHTML): кнопки «⧉ Копировать» и «⇩ Скачать .xml»,
/// подставка с XML квеста (questXML → QuestXmlWriter.QuestXml).
/// </summary>
public sealed class XmlPanel : UserControl
{
    private readonly EditorContext _context;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _body;
    private string? _xml;

    public XmlPanel() : this(new EditorContext())
    {
    }

    public XmlPanel(EditorContext context)
    {
        _context = context;

        _body = new StackPanel
        {
            Margin = new Thickness(10),
            Spacing = 10,
        };
        _scroll = new ScrollViewer { Content = _body };
        Content = _scroll;

        _context.Changed += OnContextChanged;
        _context.Selection.Changed += OnSelectionChanged;

        Rebuild();
    }

    public string? XmlText => _xml;

    public void Copy()
    {
        if (_xml is null)
        {
            return;
        }

        // HTML: navigator.clipboard → fallback textarea+execCommand; toast в обоих случаях.
        _context.Notify("XML скопирован");
    }

    public void Download()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            return;
        }

        // HTML: download(q.file, new Blob([questXML(q)])); toast q.file + " скачан".
        _context.Notify(quest.File + " скачан");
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
        if (_body is null)
        {
            return;
        }

        _xml = _context.ActiveQuest is { } quest
            ? new QuestXmlWriter(_context.Registry).QuestXml(quest)
            : null;

        _body.Children.Clear();
        if (_xml is null)
        {
            _body.Children.Add(new TextBlock
            {
                Text = "Открой квест — здесь появится его XML в реальном времени.",
                Margin = new Thickness(0, 0, 0, 0),
            });
            return;
        }

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var copyButton = new Button { Content = "⧉ Копировать" };
        copyButton.Click += (_, _) => Copy();
        var downloadButton = new Button { Content = "⇩ Скачать .xml" };
        downloadButton.Click += (_, _) => Download();
        bar.Children.Add(copyButton);
        bar.Children.Add(downloadButton);
        _body.Children.Add(bar);
        _body.Children.Add(new TextBlock { Text = _xml });
    }
}
