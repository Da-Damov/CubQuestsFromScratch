using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Общая оболочка блока: силуэт-фон, строка заголовка, кнопки управления.
/// Разметка соответствует blkHTML(label/ctlHTML) desktop-HTML.
/// </summary>
public abstract class BlockBase : Panel
{
    private const double ControlSize = 22;
    private readonly BlockSilhouette _silhouette;
    private readonly StackPanel _controls;
    private readonly Button _upButton;
    private readonly Button _downButton;
    private readonly Button _duplicateButton;
    private readonly Button _deleteButton;
    private TextBlock _titleText = null!;
    private TextBlock _summaryText = null!;
    private TextBlock? _iconText;
    private bool _hovered;
    private bool _selected;
    private bool _isSystem;
    private BlockGeometryOptions _options = new();
    private double _baseFontSize = 13;
    private Color _ink = Themes.TokenColor("tx");
    private string _summary = "";
    private string _body = "";

    protected BlockBase(bool container)
    {
        Background = Brushes.Transparent;
        ClipToBounds = false;

        _silhouette = new BlockSilhouette
        {
            Kind = container ? BlockSilhouetteKind.Container : BlockSilhouetteKind.Simple,
            IsHitTestVisible = false,
        };
        Children.Add(_silhouette);

        ContentRoot = new Grid();
        Children.Add(ContentRoot);

        _upButton = CreateControlButton(Icons.Glyph(Icons.Kind.Up), "Выше");
        _downButton = CreateControlButton(Icons.Glyph(Icons.Kind.Down), "Ниже");
        _duplicateButton = CreateControlButton(Icons.Glyph(Icons.Kind.Duplicate), "Дублировать");
        _deleteButton = CreateControlButton(Icons.Glyph(Icons.Kind.Delete), "Удалить");

        _upButton.Click += (_, _) => MoveUpRequested?.Invoke(this, EventArgs.Empty);
        _downButton.Click += (_, _) => MoveDownRequested?.Invoke(this, EventArgs.Empty);
        _duplicateButton.Click += (_, _) => DuplicateRequested?.Invoke(this, EventArgs.Empty);
        _deleteButton.Click += (_, _) => DeleteRequested?.Invoke(this, EventArgs.Empty);

        _controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            IsVisible = false,
        };
        _controls.Children.Add(_upButton);
        _controls.Children.Add(_downButton);
        _controls.Children.Add(_duplicateButton);
        _controls.Children.Add(_deleteButton);
        Children.Add(_controls);

        _silhouette.Options = _options;
        Margin = new Thickness(0, 0, 0, _options.MarginBottom());

        PointerEntered += (_, _) => IsHovered = true;
        PointerExited += (_, _) => IsHovered = false;
    }

    public event EventHandler? MoveUpRequested;

    public event EventHandler? MoveDownRequested;

    public event EventHandler? DuplicateRequested;

    public event EventHandler? DeleteRequested;

    /// <summary>Тег блока (ключ реестра).</summary>
    public string TagName { get; set; } = "";

    public string Category { get; set; } = "";

    protected Grid ContentRoot { get; }

    /// <summary>Цвет плашки тега.</summary>
    public Color Tint
    {
        get => _silhouette.Tint;
        set
        {
            _silhouette.Tint = value;
            InvalidateVisual();
        }
    }

    /// <summary>Цвет текста категории (CSS .cat-* --ink).</summary>
    public Color Ink
    {
        get => _ink;
        set
        {
            _ink = value;
            TextElement.SetForeground(this, new SolidColorBrush(value));
        }
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            _silhouette.Selected = value;
            _controls.IsVisible = value || _hovered;
        }
    }

    public bool AutoOption
    {
        get => _silhouette.AutoOption;
        set => _silhouette.AutoOption = value;
    }

    public bool IsHovered
    {
        get => _hovered;
        set
        {
            _hovered = value;
            _silhouette.Hover = value;
            _controls.IsVisible = value || _selected;
        }
    }

    /// <summary>Системный шаг: дублирование/удаление запрещены (SYS_STEPS).</summary>
    public bool IsSystem
    {
        get => _isSystem;
        set
        {
            _isSystem = value;
            _duplicateButton.IsEnabled = !value;
            _deleteButton.IsEnabled = !value;
        }
    }

    public string Title
    {
        get => _titleText.Text ?? "";
        set => _titleText.Text = value;
    }

    public string Summary
    {
        get => _summary;
        set
        {
            _summary = value;
            ColoredText.Apply(_summaryText, value);
            _summaryText.IsVisible = !string.IsNullOrEmpty(value);
        }
    }

    /// <summary>Глиф перед названием (hexIco условий, ⚡ авто-опции).</summary>
    public string? IconGlyph
    {
        get => _iconText?.Text;
        set
        {
            if (_iconText is null)
            {
                return;
            }

            _iconText.Text = value;
            _iconText.IsVisible = !string.IsNullOrEmpty(value);
        }
    }

    public BlockGeometryOptions Options
    {
        get => _options;
        set
        {
            _options = value;
            _silhouette.Options = value;
            Margin = new Thickness(0, 0, 0, value.MarginBottom());
            UpdatePadding();
        }
    }

    public double BaseFontSize
    {
        get => _baseFontSize;
        set
        {
            _baseFontSize = value;
            _titleText.FontSize = value;
            _summaryText.FontSize = value * 0.88;
            ApplyFontSizes();
        }
    }

    protected void SetContainerState(bool container)
    {
        _silhouette.Kind = container ? BlockSilhouetteKind.Container : BlockSilhouetteKind.Simple;
    }

    protected Grid BuildLabelRow(bool chevron, out Button? chevronButton, out TextBlock icon, out TextBlock title, out TextBlock summary)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*"),
            VerticalAlignment = VerticalAlignment.Center,
        };

        chevronButton = null;
        var column = 0;
        if (chevron)
        {
            chevronButton = new Button
            {
                Content = new TextBlock
                {
                    Text = Icons.Glyph(Icons.Kind.ChevronDown),
                    FontFamily = ThemeResource<FontFamily>(Themes.IconFontKey) ?? FontFamily.Default,
                    FontSize = 10,
                    Opacity = 0.75,
                },
                Width = 18,
                Height = 18,
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            grid.Children.Add(chevronButton);
            Grid.SetColumn(chevronButton, column++);
        }

        icon = new TextBlock
        {
            FontFamily = ThemeResource<FontFamily>(Themes.IconFontKey) ?? FontFamily.Default,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            IsVisible = false,
        };
        grid.Children.Add(icon);
        Grid.SetColumn(icon, column++);

        title = new TextBlock
        {
            FontWeight = FontWeight.Bold,
            FontSize = _baseFontSize,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
        };
        grid.Children.Add(title);
        Grid.SetColumn(title, column++);

        summary = new TextBlock
        {
            FontFamily = ThemeResource<FontFamily>(Themes.MonoFontKey) ?? FontFamily.Default,
            FontSize = _baseFontSize * 0.88,
            Opacity = 0.9,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsVisible = false,
        };
        grid.Children.Add(summary);
        Grid.SetColumn(summary, column);

        _iconText = icon;
        _titleText = title;
        _summaryText = summary;
        return grid;
    }

    protected TextBlock BuildBodyText()
    {
        var text = new TextBlock
        {
            FontWeight = FontWeight.Medium,
            FontSize = _baseFontSize * 0.92,
            Opacity = 0.97,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 5, 0, 0),
            IsVisible = false,
        };
        _bodyText = text;
        return text;
    }

    private TextBlock? _bodyText;

    public string BodyText
    {
        get => _body;
        set
        {
            _body = value;
            if (_bodyText is null)
            {
                return;
            }

            ColoredText.Apply(_bodyText, value);
            _bodyText.IsVisible = !string.IsNullOrEmpty(value);
        }
    }

    protected virtual void ApplyFontSizes()
    {
        if (_bodyText is not null)
        {
            _bodyText.FontSize = _baseFontSize * 0.92;
        }
    }

    protected virtual void UpdatePadding()
    {
    }

    /// <summary>Позиция оверлея кнопок: у простого блока top=-4 right=0, у контейнера 6/8.</summary>
    protected void SetControlsMargin(Thickness margin) => _controls.Margin = margin;

    /// <summary>Кисть из темы (ключ токена: dim, tx, acc, line, sf3); без хардкода в контролах.</summary>
    protected IBrush ThemeBrush(string cssVar) =>
        this.TryFindResource(key: Themes.KeyOf(cssVar), out var value) && value is IBrush brush
            ? brush
            : new SolidColorBrush(Themes.TokenColor(cssVar));

    protected T? ThemeResource<T>(string key) where T : class =>
        this.TryFindResource(key, out var value) ? value as T : null;

    private static Button CreateControlButton(string glyph, string tooltip)
    {
        var button = new Button
        {
            Width = ControlSize,
            Height = ControlSize,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Focusable = false,
            Content = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily(Themes.IconFontUri),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        ToolTip.SetTip(button, tooltip);
        return button;
    }
}
