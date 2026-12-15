using System;
using System.Collections.Generic;
using Avalonia;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// RegistryViewer: модалка реестра тегов (html openRegistry): вкладки «Теги»/«Как добавить»,
/// список тегов по категориям, XML выбранного тега (выделение hlXML) и пример из GUIDE.
/// </summary>
public static class RegistryViewer
{
    public static void Show(EditorContext context)
    {
        if (context.Dialogs is null)
        {
            return;
        }

        if (context.Dialogs is not DialogService service)
        {
            return;
        }

        var view = new RegistryView(context);
        service.ShowCustom("Реестр тегов", false, () => view.Build(), null);
    }
}

/// <summary>
/// Содержимое модалки реестра: regnote, seg (Теги/Как добавить), список тегов по категориям,
/// превью XML тега и GUIDE.
/// </summary>
public sealed class RegistryView
{
    private readonly EditorContext _context;
    private DialogService? _dialog;

    public RegistryView(EditorContext context)
    {
        _context = context;
        if (context.Dialogs is DialogService service)
        {
            _dialog = service;
            context.Changed += () => RefreshDialog();
        }
    }

    public Control Build()
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = "Реестр — данные, не код. Конечные пользователи его не редактируют: он вшивается при сборке.",
            FontSize = 12,
        });

        var seg = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        seg.Children.Add(MakeSegTab("Теги", _context.RegistryTab == "tags", () => SetTab("tags")));
        seg.Children.Add(MakeSegTab("Как добавить", _context.RegistryTab == "guide", () => SetTab("guide")));
        panel.Children.Add(seg);

        if (_context.RegistryTab == "tags")
        {
            panel.Children.Add(BuildTagList());
            panel.Children.Add(BuildTagPreview());
        }
        else
        {
            panel.Children.Add(BuildGuide());
        }

        var download = new Button { Content = "⇩ registry.xml" };
        download.Click += (_, _) => _context.Notify("registry.xml скачан");
        panel.Children.Add(download);
        return panel;
    }

    private Control BuildTagList()
    {
        var list = new StackPanel { Spacing = 2 };
        foreach (var category in PalettePanel.Categories)
        {
            list.Children.Add(new TextBlock
            {
                Text = category.Ru.ToUpperInvariant(),
                FontSize = 10.5,
                FontWeight = FontWeight.Bold,
                Foreground = Themes.TokenBrush("dim"),
            });
            foreach (var tag in _context.Registry.Tags.Values
                .Where(t => t.Category == category.Key)
                .OrderBy(t => t.Name))
            {
                var button = new Button { Content = "<" + tag.Name + ">" };
                button.Click += (_, _) =>
                {
                    _context.RegistryTag = tag.Name;
                    _context.Refresh();
                };
                if (tag.Name == _context.RegistryTag)
                {
                    button.Background = Themes.TokenBrush("sf3");
                }

                list.Children.Add(button);
            }
        }

        return list;
    }

    private Control BuildTagPreview()
    {
        var tag = _context.Registry.Find(_context.RegistryTag)
            ?? _context.Registry.Tags.Values.FirstOrDefault();
        if (tag is null)
        {
            return new TextBlock { Text = "" };
        }

        var xml = TagDefinitionXml(tag);
        var textBlock = new TextBlock
        {
            Inlines = XmlHighlight.Highlight(xml),
        };
        return textBlock;
    }

    private static Button MakeSegTab(string label, bool active, Action onClick)
    {
        var button = new Button
        {
            Content = label,
            Background = active ? Themes.TokenBrush("sf3") : Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(active ? 2 : 1),
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    public void SetTab(string tab)
    {
        _context.RegistryTab = tab;
        _context.Refresh();
    }

    private Control BuildGuide()
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = "Как добавить новый тег",
            FontSize = 13,
            FontWeight = FontWeight.Bold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "1. Открой константу REGISTRY_XML в этом файле — единственный источник правды." +
                  "\n2. Добавь запись <tag name=\"mytag\" ru=\"Название\" category=\"act\" family=\"node\" kind=\"s\">." +
                  "\n3. Атрибуты: <attr key=\"…\" ru=\"…” type=\"text|number|decimal|select|item|mob|npc|recipe|quest|step|ui|color|sprite\" required=\"true\" default=\"…” options=\"a|b\"/>." +
                  "\n4. Дети: <allowed>tag1 tag2</allowed> — кто может лежать внутри." +
                  "\n5. kind: s — простой, c — контейнер. family: step | node | cond | param — семейство и положение паза." +
                  "\n6. Палитра, инспектор, XML-экспорт и валидатор подхватят запись. Код менять не нужно.",
            FontSize = 12.5,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "«Монстр»: тег внутри тега внутри option — со своими детьми",
            FontSize = 13,
            FontWeight = FontWeight.Bold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Глубина не ограничена: каждый контейнер сам объявляет детей через allowed. Пример трёхуровневого босс-файта:",
            FontSize = 12.5,
        });
        var sample = new TextBlock
        {
            Inlines = XmlHighlight.Highlight(SampleXml),
        };
        panel.Children.Add(sample);
        return panel;
    }

    private void RefreshDialog()
    {
        if (_dialog is not null)
        {
            _dialog.SetContent(Build());
        }
    }

    private static string TagDefinitionXml(TagDefinition tag)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<tag name=\"").Append(Escape(tag.Name)).Append("\" ru=\"").Append(Escape(tag.Ru))
          .Append("\" category=\"").Append(Escape(tag.Category)).Append("\" family=\"").Append(Escape(tag.Family))
          .Append("\" kind=\"").Append(Escape(tag.Kind)).Append("\"");
        if (tag.IsText)
        {
            sb.Append(" text=\"true\"");
        }

        if (!string.IsNullOrEmpty(tag.Condition))
        {
            sb.Append(" condition=\"").Append(Escape(tag.Condition)).Append("\"");
        }

        sb.Append(">\n");
        sb.Append("  <description>").Append(Escape(tag.Description)).Append("</description>\n");
        foreach (var attribute in tag.Attributes)
        {
            sb.Append("  <attr key=\"").Append(Escape(attribute.Key)).Append("\" ru=\"").Append(Escape(attribute.Ru))
              .Append("\" type=\"").Append(Escape(attribute.Type)).Append("\"");
            if (attribute.Required)
            {
                sb.Append(" required=\"true\"");
            }

            if (attribute.Default.Length > 0)
            {
                sb.Append(" default=\"").Append(Escape(attribute.Default)).Append("\"");
            }

            if (attribute.Placeholder.Length > 0)
            {
                sb.Append(" placeholder=\"").Append(Escape(attribute.Placeholder)).Append("\"");
            }

            if (attribute.List.Length > 0)
            {
                sb.Append(" list=\"").Append(Escape(attribute.List)).Append("\"");
            }

            if (attribute.Options is { Count: > 0 })
            {
                sb.Append(" options=\"").Append(Escape(string.Join("|", attribute.Options))).Append("\"");
            }

            sb.Append("/>\n");
        }

        if (tag.Allowed.Count > 0)
        {
            sb.Append("  <allowed>").Append(string.Join(" ", tag.Allowed)).Append("</allowed>\n");
        }

        sb.Append("</tag>");
        return sb.ToString();
    }

    private const string SampleXml =
        "<tag name=\"bossfight\" ru=\"Босс-файт\" category=\"act\" family=\"node\" kind=\"c\">\n" +
        "  <description>Многофазный бой.</description>\n" +
        "  <attr key=\"boss\" ru=\"Босс\" type=\"mob\" required=\"true\"/>\n" +
        "  <allowed>phase</allowed>\n" +
        "</tag>\n" +
        "<tag name=\"phase\" ru=\"Фаза\" category=\"act\" family=\"node\" kind=\"c\">\n" +
        "  <attr key=\"hp\" ru=\"Порог HP, %\" type=\"number\" default=\"50\"/>\n" +
        "  <allowed>spawn kill reward notify</allowed>\n" +
        "</tag>\n" +
        "<!-- в allowed тега option дописать: bossfight -->";

    private static string Escape(string value) => value.Replace("\"", "&quot;");
}
