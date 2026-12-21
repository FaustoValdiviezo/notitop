using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NotiTop;

public partial class SettingsWindow : Window
{
    static readonly string[] AccentPresets = { "#FF5A1F", "#FFC23D", "#37D67A", "#2FD4FF", "#8AB4F8", "#C792EA", "#FF4F8B" };
    static readonly string[] DataPresets = { "#2FD4FF", "#7FDBCA", "#37D67A", "#FFC23D", "#8AB4F8", "#E8EEF2" };

    readonly ToastHost _host;
    readonly DispatcherTimer _saveSoon = new() { Interval = TimeSpan.FromMilliseconds(300) };
    bool _loading;

    Settings S => Settings.Current;

    public SettingsWindow(ToastHost host)
    {
        InitializeComponent();
        _host = host;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/notitop.ico"));
        _saveSoon.Tick += (_, _) => { _saveSoon.Stop(); S.Save(); };

        foreach (var t in Themes.All)
        {
            var rb = new RadioButton { Style = (Style)FindResource("Chip"), GroupName = "theme", Tag = t.Id, Content = t.Name };
            rb.Checked += (_, _) => { if (_loading) return; S.ApplyTheme(t.Id); LoadValues(); Changed(); };
            ThemesPanel.Children.Add(rb);
        }
        BuildSwatches(AccentSwatches, AccentPresets, c => { S.Accent = c; AccentHex.Text = c; });
        BuildSwatches(DataSwatches, DataPresets, c => { S.Data = c; DataHex.Text = c; });

        foreach (RadioButton rb in Positions.Children)
            rb.Checked += (_, _) => { if (!_loading) { S.Position = (string)rb.Tag; Changed(); } };

        Wire(Paused, v => S.Paused = v);
        Wire(Halo, v => S.Halo = v);
        Wire(PulseDot, v => S.PulseDot = v);
        Wire(TimeBar, v => S.TimeBar = v);
        Wire(Uppercase, v => S.Uppercase = v);
        Wire(AppIcon, v => S.ShowAppIcon = v);
        Startup.Checked += (_, _) => { if (!_loading) StartWithWindows.Set(true); };
        Startup.Unchecked += (_, _) => { if (!_loading) StartWithWindows.Set(false); };
        HideBanners.Checked += (_, _) => { if (_loading) return; S.HideWindowsBanners = true; WindowsBanners.Hide(); Changed(); };
        HideBanners.Unchecked += (_, _) => { if (_loading) return; S.HideWindowsBanners = false; WindowsBanners.Restore(); Changed(); };

        Seconds.ValueChanged += (_, _) => { SecondsValue.Text = $"{Seconds.Value:0} s"; if (!_loading) { S.Seconds = (int)Seconds.Value; Changed(); } };
        CardWidth.ValueChanged += (_, _) => { WidthValue.Text = $"{CardWidth.Value:0} px"; if (!_loading) { S.Width = (int)CardWidth.Value; Changed(); } };
        MaxVisible.ValueChanged += (_, _) => { MaxValue.Text = $"{MaxVisible.Value:0}"; if (!_loading) { S.MaxVisible = (int)MaxVisible.Value; Changed(); } };
        BgOpacity.ValueChanged += (_, _) => { OpacityValue.Text = $"{BgOpacity.Value:0} %"; if (!_loading) { S.BackgroundOpacity = (int)BgOpacity.Value; Changed(); } };

        HexBox(AccentHex, c => S.Accent = c);
        HexBox(DataHex, c => S.Data = c);
        HexBox(BackgroundHex, c => S.Background = c);

        TestBtn.Click += (_, _) => _host.Show(Sample());
        ResetBtn.Click += (_, _) =>
        {
            var keep = (S.HideWindowsBanners, S.KnownApps.ToList(), S.FirstRunDone);
            var fresh = new Settings { HideWindowsBanners = keep.Item1, KnownApps = keep.Item2, FirstRunDone = keep.Item3 };
            CopyInto(fresh, S);
            LoadValues(); Changed();
        };
        QuitBtn.Click += (_, _) => System.Windows.Application.Current.Shutdown();

        LoadValues();
        UpdatePreview();
    }

    // ---------------------------------------------------------------

    static NotificationData Sample() =>
        new("WhatsApp", "Mamá", "¿Ya comiste? Te guardé chilaquiles.", null);

    void LoadValues()
    {
        _loading = true;
        Paused.IsChecked = S.Paused;
        Startup.IsChecked = StartWithWindows.IsOn;
        HideBanners.IsChecked = S.HideWindowsBanners;
        Seconds.Value = S.Seconds;
        CardWidth.Value = S.Width;
        MaxVisible.Value = S.MaxVisible;
        BgOpacity.Value = S.BackgroundOpacity;
        SecondsValue.Text = $"{S.Seconds} s"; WidthValue.Text = $"{S.Width} px";
        MaxValue.Text = $"{S.MaxVisible}"; OpacityValue.Text = $"{S.BackgroundOpacity} %";
        foreach (RadioButton rb in Positions.Children) rb.IsChecked = (string)rb.Tag == S.Position;
        foreach (RadioButton rb in ThemesPanel.Children) rb.IsChecked = (string)rb.Tag == S.Theme;
        AccentHex.Text = S.Accent; DataHex.Text = S.Data; BackgroundHex.Text = S.Background;
        Halo.IsChecked = S.Halo; PulseDot.IsChecked = S.PulseDot; TimeBar.IsChecked = S.TimeBar;
        Uppercase.IsChecked = S.Uppercase; AppIcon.IsChecked = S.ShowAppIcon;
        BuildApps();
        _loading = false;
    }

    void BuildApps()
    {
        AppsList.Children.Clear();
        var apps = S.KnownApps.Union(S.MutedApps).Distinct().OrderBy(a => a).ToList();
        if (apps.Count == 0)
        {
            AppsList.Children.Add(new TextBlock { Style = (Style)FindResource("Hint"), Text = "Todavía ninguna app te ha avisado nada." });
            return;
        }
        foreach (var app in apps)
        {
            var cb = new CheckBox { Content = app, IsChecked = !S.MutedApps.Contains(app) };
            cb.Checked += (_, _) => { S.MutedApps.Remove(app); Changed(); };
            cb.Unchecked += (_, _) => { if (!S.MutedApps.Contains(app)) S.MutedApps.Add(app); Changed(); };
            AppsList.Children.Add(cb);
        }
    }

    public void RefreshApps() { _loading = true; BuildApps(); _loading = false; }

    void Wire(CheckBox cb, Action<bool> set)
    {
        cb.Checked += (_, _) => { if (!_loading) { set(true); Changed(); } };
        cb.Unchecked += (_, _) => { if (!_loading) { set(false); Changed(); } };
    }

    void HexBox(TextBox box, Action<string> set)
    {
        box.TextChanged += (_, _) =>
        {
            if (_loading) return;
            var t = box.Text.Trim();
            if (!t.StartsWith("#")) t = "#" + t;
            if (System.Text.RegularExpressions.Regex.IsMatch(t, "^#[0-9a-fA-F]{6}$")) { set(t.ToUpperInvariant()); Changed(); }
        };
    }

    void BuildSwatches(Panel panel, string[] colors, Action<string> pick)
    {
        foreach (var c in colors)
        {
            var dot = new Ellipse
            {
                Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0), Cursor = System.Windows.Input.Cursors.Hand,
                Fill = new SolidColorBrush(Card.C(c)), Stroke = new SolidColorBrush(Card.C("#1E2B33")), StrokeThickness = 2, ToolTip = c
            };
            dot.MouseLeftButtonUp += (_, _) => { _loading = true; pick(c); _loading = false; Changed(); };
            panel.Children.Add(dot);
        }
    }

    void Changed()
    {
        UpdatePreview();
        _saveSoon.Stop();
        _saveSoon.Start();
    }

    void UpdatePreview()
    {
        var card = new Card(S, Sample()) { IsHitTestVisible = false };
        Preview.Content = card;
        card.StartAnimations(S.Seconds);
    }

    static void CopyInto(Settings from, Settings to)
    {
        foreach (var p in typeof(Settings).GetProperties().Where(p => p.CanWrite))
            p.SetValue(to, p.GetValue(from));
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_saveSoon.IsEnabled) { _saveSoon.Stop(); S.Save(); }
        base.OnClosed(e);
    }
}
