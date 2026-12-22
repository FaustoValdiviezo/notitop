using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace NotiTop;

/// <summary>The notification card. Used on screen and in the settings preview.</summary>
public class Card : Border
{
    static readonly FontFamily Display = new(new Uri("pack://application:,,,/"), "./Fonts/#NT Display");
    static readonly FontFamily Mono = new(new Uri("pack://application:,,,/"), "./Fonts/#NT Mono");
    static readonly FontFamily Text = new(new Uri("pack://application:,,,/"), "./Fonts/#NT Text");

    readonly Settings _s;
    readonly Rectangle _bar;
    readonly Ellipse _dot;
    Storyboard? _barStory;

    public event Action? CloseClicked;
    public event Action? BodyClicked;

    public static Color C(string hex, byte? alpha = null)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            if (alpha.HasValue) c.A = alpha.Value;
            return c;
        }
        catch { return Colors.Gray; }
    }
    static SolidColorBrush B(string hex, byte? alpha = null) => new(C(hex, alpha));

    public Card(Settings s, NotificationData n)
    {
        _s = s;
        Width = s.Width;
        Margin = new Thickness(10);
        CornerRadius = new CornerRadius(6);
        BorderThickness = new Thickness(1);
        BorderBrush = B(s.Border);
        Background = B(s.Background, (byte)Math.Round(Math.Clamp(s.BackgroundOpacity, 40, 100) * 2.55));
        Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black };
        Cursor = Cursors.Hand;

        var grid = new Grid { ClipToBounds = true };
        Child = grid;

        if (s.Halo)
        {
            var halo = new RadialGradientBrush { Center = new Point(0.12, 0), GradientOrigin = new Point(0.12, 0), RadiusX = 0.7, RadiusY = 1.1 };
            halo.GradientStops.Add(new GradientStop(C(s.Accent, 0x2E), 0));
            halo.GradientStops.Add(new GradientStop(C(s.Accent, 0x00), 1));
            grid.Children.Add(new Rectangle { Fill = halo, IsHitTestVisible = false });
        }

        var stack = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        grid.Children.Add(stack);

        // Header: dot · icon · APP NAME ............ 16:42  ×
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
        _dot = new Ellipse { Width = 8, Height = 8, Fill = B(s.Accent), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        head.Children.Add(_dot);
        head.Children.Add(new TextBlock
        {
            Text = n.App.ToUpperInvariant(), FontFamily = Mono, FontSize = 11.5, Foreground = B(s.Data),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = s.Width - 150
        });

        var close = new TextBlock
        {
            Text = "✕", FontSize = 12, Foreground = B(s.Muted), Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(4, 0, 2, 0), Background = Brushes.Transparent,
            ToolTip = "Cerrar"
        };
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; CloseClicked?.Invoke(); };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);

        var time = new TextBlock { Text = DateTime.Now.ToString("HH:mm"), FontFamily = Mono, FontSize = 11.5, Foreground = B(s.Muted), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(time, Dock.Right);
        head.Children.Add(time);
        stack.Children.Add(head);

        // Content: big app logo on the left, title and text on the right
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        if (s.ShowAppIcon && n.Icon != null)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var logo = new Image
            {
                Source = n.Icon, Width = 46, Height = 46, Margin = new Thickness(0, 2, 14, 0),
                VerticalAlignment = VerticalAlignment.Top, Clip = new RectangleGeometry(new Rect(0, 0, 46, 46), 11, 11)
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            row.Children.Add(logo);
            Grid.SetColumn(content, 1);
            row.Children.Add(content);
            stack.Children.Add(row);
        }
        else stack.Children.Add(content);

        if (!string.IsNullOrWhiteSpace(n.Title))
            content.Children.Add(new TextBlock
            {
                Text = s.Uppercase ? n.Title.ToUpperInvariant() : n.Title,
                FontFamily = s.Uppercase ? Display : Text, FontWeight = s.Uppercase ? FontWeights.Normal : FontWeights.Bold,
                FontSize = s.Uppercase ? 22 : 16, Foreground = B(s.Title), TextWrapping = TextWrapping.Wrap,
                MaxHeight = 52, TextTrimming = TextTrimming.CharacterEllipsis
            });
        if (!string.IsNullOrWhiteSpace(n.Body))
            content.Children.Add(new TextBlock
            {
                Text = n.Body, FontFamily = Text, FontSize = 14, Foreground = B(s.Body), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 0), MaxHeight = 78, TextTrimming = TextTrimming.CharacterEllipsis
            });

        _bar = new Rectangle
        {
            Height = 2, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left,
            Fill = B(s.Data), Width = s.Width - 2, Visibility = s.TimeBar ? Visibility.Visible : Visibility.Collapsed
        };
        grid.Children.Add(_bar);

        MouseLeftButtonUp += (_, _) => BodyClicked?.Invoke();
    }

    /// <summary>Starts the live dot and the time bar.</summary>
    public void StartAnimations(double seconds)
    {
        if (_s.PulseDot)
        {
            var pulse = new DoubleAnimation(1, 0.3, TimeSpan.FromMilliseconds(700)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
            _dot.BeginAnimation(OpacityProperty, pulse);
        }
        if (_s.TimeBar && seconds > 0)
        {
            var shrink = new DoubleAnimation(_s.Width - 2, 0, TimeSpan.FromSeconds(seconds));
            Storyboard.SetTarget(shrink, _bar);
            Storyboard.SetTargetProperty(shrink, new PropertyPath(WidthProperty));
            _barStory = new Storyboard();
            _barStory.Children.Add(shrink);
            _barStory.Begin(this, true);
        }
    }

    public void PauseBar() => _barStory?.Pause(this);
    public void ResumeBar() => _barStory?.Resume(this);
}
