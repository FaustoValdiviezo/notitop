using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NotiTop;

/// <summary>Shows cards on screen, stacks them and closes them on time.</summary>
public class ToastHost
{
    readonly List<ToastWindow> _open = new();
    const double Edge = 4, Gap = 0;   // the card already has a 10 px margin around it

    public void Show(NotificationData n)
    {
        var s = Settings.Current;
        if (s.Paused || s.MutedApps.Contains(n.App)) return;

        var w = new ToastWindow(s, n, this);
        _open.Add(w);
        while (_open.Count > Math.Max(1, s.MaxVisible)) Close(_open[0], animate: false);
        w.Show();
        Arrange();
        w.Enter(s.Position == "BottomCenter");
    }

    public void Close(ToastWindow w, bool animate = true)
    {
        if (!_open.Remove(w)) return;
        if (!animate) { w.Close(); Arrange(); return; }
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) => { w.Close(); Arrange(); };
        w.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    public void CloseAll()
    {
        foreach (var w in _open.ToList()) Close(w);
    }

    void Arrange()
    {
        var s = Settings.Current;
        var area = SystemParameters.WorkArea;
        bool bottom = s.Position == "BottomCenter";
        double y = bottom ? area.Bottom - Edge : area.Top + Edge;

        // Newest card closest to the edge it comes from
        IEnumerable<ToastWindow> order = bottom ? Enumerable.Reverse(_open) : _open;
        foreach (var w in order)
        {
            w.UpdateLayout();
            double h = w.ActualHeight;
            w.Left = s.Position switch
            {
                "TopLeft" => area.Left + Edge,
                "TopRight" => area.Right - w.ActualWidth - Edge,
                _ => area.Left + (area.Width - w.ActualWidth) / 2,
            };
            if (bottom) { y -= h; w.Top = y; y -= Gap; }
            else { w.Top = y; y += h + Gap; }
        }
    }
}

public class ToastWindow : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;

    readonly Card _card;
    readonly DispatcherTimer _timer = new();
    readonly Stopwatch _clock = new();
    TimeSpan _left;

    public ToastWindow(Settings s, NotificationData n, ToastHost host)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        Opacity = 0;

        _card = new Card(s, n);
        Content = _card;
        _card.CloseClicked += () => host.Close(this);
        _card.BodyClicked += () => { host.Close(this); Shell.OpenNotificationCenter(); };

        // Hover pauses the countdown, like a person would expect
        _left = TimeSpan.FromSeconds(Math.Clamp(s.Seconds, 2, 60));
        _timer.Interval = _left;
        _timer.Tick += (_, _) => { _timer.Stop(); host.Close(this); };
        MouseEnter += (_, _) => { _timer.Stop(); _left -= _clock.Elapsed; _clock.Reset(); _card.PauseBar(); };
        MouseLeave += (_, _) =>
        {
            if (_left < TimeSpan.FromMilliseconds(800)) _left = TimeSpan.FromMilliseconds(800);
            _timer.Interval = _left; _timer.Start(); _clock.Restart(); _card.ResumeBar();
        };

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        };
    }

    public void Enter(bool fromBottom)
    {
        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        double end = Top;
        BeginAnimation(TopProperty, new DoubleAnimation(end + (fromBottom ? 14 : -14), end, TimeSpan.FromMilliseconds(220))
        { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        _card.StartAnimations(_left.TotalSeconds);
        _timer.Start();
        _clock.Start();
    }
}
