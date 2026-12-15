using System;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Контейнер (.blk.c): шапка 36px, рот слева 14px (у шага и справа 14), подвал 20px.
/// Пустой рот показывает подсказку из blkHTML.
/// </summary>
public class BlockContainer : BlockBase
{
    public const string EmptyText = "Пусто — перетащи блок сюда или выбери контейнер и нажми ＋ в палитре";

    private readonly Grid _grid;
    private readonly Border _outer;
    private readonly Border _headBorder;
    private readonly Border _mouthBorder;
    private readonly StackPanel _mouth;
    private readonly Border _empty;
    private readonly Border _dropBackdrop;
    private readonly Border _footBorder;
    private readonly Button _chevron;
    private bool _collapsed;

    public BlockContainer() : base(container: true)
    {
        SetControlsMargin(new Thickness(0, 6, 8, 0));

        var header = BuildLabelRow(chevron: true, out var chevron, out _, out _, out _);
        _chevron = chevron!;
        _chevron.Click += (_, _) => ToggleCollapsed();

        _headBorder = new Border
        {
            Height = BlockGeometry.Head,
            Padding = new Thickness(10, 0, 12, 0),
            Child = header,
        };

        _mouth = new StackPanel();
        _mouth.Children.CollectionChanged += OnMouthChanged;

        _empty = new Border
        {
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(11, 7, 11, 7),
            Margin = new Thickness(2, 10, 2, 10),
            BorderBrush = ThemeBrush("dim"),
            Child = new TextBlock
            {
                Text = EmptyText,
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold,
                Opacity = 0.9,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrush("tx"),
            },
        };

        _dropBackdrop = new Border
        {
            Background = new SolidColorBrush(WithAlpha(Themes.TokenColor("acc"), 0.12)),
            BorderBrush = ThemeBrush("acc"),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            IsVisible = false,
            IsHitTestVisible = false,
        };

        var mouthPanel = new Panel();
        mouthPanel.Children.Add(_dropBackdrop);
        mouthPanel.Children.Add(_empty);
        mouthPanel.Children.Add(_mouth);

        _mouthBorder = new Border
        {
            MinHeight = 26,
            Padding = new Thickness(6, 0, 0, 0),
            Margin = new Thickness(BlockGeometry.MouthLeft, 0, 0, 0),
            Child = mouthPanel,
        };

        _footBorder = new Border { Height = BlockGeometry.Foot };

        _grid = new Grid
        {
            RowDefinitions = new RowDefinitions("36,Auto,20"),
        };
        _grid.Children.Add(_headBorder);
        Grid.SetRow(_headBorder, 0);
        _grid.Children.Add(_mouthBorder);
        Grid.SetRow(_mouthBorder, 1);
        _grid.Children.Add(_footBorder);
        Grid.SetRow(_footBorder, 2);

        _outer = new Border { Child = _grid };
        ContentRoot.Children.Add(_outer);

        UpdateMouthMargin();
    }

    /// <summary>Дети в «рту» контейнера.</summary>
    public StackPanel Body => _mouth;

    public bool IsCollapsed => _collapsed;

    /// <summary>Подсветка «рта» как drop-inside (.mouth.drop-inside).</summary>
    public bool DropInside { get; private set; }

    public void SetDropInside(bool value)
    {
        DropInside = value;
        _dropBackdrop.IsVisible = value && !_collapsed;
    }

    public void ToggleCollapsed()
    {
        _collapsed = !_collapsed;
        _dropBackdrop.IsVisible = DropInside && !_collapsed;
        _mouthBorder.IsVisible = !_collapsed;
        _footBorder.IsVisible = !_collapsed;
        SetContainerState(!_collapsed);
        _grid.RowDefinitions[1].Height = _collapsed ? new GridLength(0) : GridLength.Auto;
        _grid.RowDefinitions[2].Height = _collapsed ? new GridLength(0) : new GridLength(BlockGeometry.Foot);
        _headBorder.Height = _collapsed ? double.NaN : BlockGeometry.Head;
        _headBorder.Padding = _collapsed
            ? new Thickness(12, 11, 12, 0)
            : new Thickness(10, 0, 12, 0);
        _outer.Padding = _collapsed
            ? new Thickness(0, 0, 0, Options.Metrics().Th + 8)
            : default;

        if (_chevron.Content is TextBlock glyph)
        {
            glyph.Text = Icons.Glyph(_collapsed ? Icons.Kind.ChevronRight : Icons.Kind.ChevronDown);
        }
    }

    protected override void UpdatePadding()
    {
        if (_mouthBorder is null)
        {
            return;
        }

        UpdateMouthMargin();
        if (_collapsed)
        {
            _outer.Padding = new Thickness(0, 0, 0, Options.Metrics().Th + 8);
        }
    }

    private void UpdateMouthMargin()
    {
        var right = Options.IsStep ? BlockGeometry.MouthLeft : 0;
        _mouthBorder.Margin = new Thickness(BlockGeometry.MouthLeft, 0, right, 0);
    }

    private void OnMouthChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _empty.IsVisible = _mouth.Children.Count == 0;
    }

    private static Color WithAlpha(Color color, double opacity) =>
        Color.FromArgb((byte)Math.Round(255 * opacity), color.R, color.G, color.B);
}
