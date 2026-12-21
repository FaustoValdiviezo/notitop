using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace NotiTop;

public partial class App : Application
{
    const string MutexName = @"Local\NotiTop";
    const string OpenSettingsEvent = @"Local\NotiTop.OpenSettings";

    Mutex? _single;
    EventWaitHandle? _openSignal;
    Forms.NotifyIcon? _tray;
    Forms.ToolStripMenuItem? _pauseItem;
    readonly ToastHost _host = new();
    readonly NotificationWatcher _watcher = new();
    SettingsWindow? _settingsWindow;
    System.Windows.Threading.DispatcherTimer? _bannerTimer;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool background = e.Args.Contains("--background");

        // One copy only. Opening it again just shows the settings of the running copy.
        _single = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting(OpenSettingsEvent).Set(); } catch { }
            Shutdown();
            return;
        }
        _openSignal = new EventWaitHandle(false, EventResetMode.AutoReset, OpenSettingsEvent);
        var listen = new Thread(() =>
        {
            while (_openSignal.WaitOne()) Dispatcher.Invoke(OpenSettings);
        }) { IsBackground = true };
        listen.Start();

        SetupTray();

        _watcher.AppSeen += app =>
        {
            var s = Settings.Current;
            if (s.KnownApps.Contains(app)) return;
            s.KnownApps.Add(app);
            s.Save();
            _settingsWindow?.RefreshApps();
        };
        _watcher.NewNotification += n => _host.Show(n);

        if (!await _watcher.StartAsync())
        {
            MessageBox.Show(
                "Windows no le dio permiso a NotiTop para leer las notificaciones.\n\n" +
                "Ábrelo en Configuración > Privacidad y seguridad > Notificaciones y dale acceso.",
                "NotiTop", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Keep Windows' own banners off for apps installed later (only if the user chose so)
        _bannerTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _bannerTimer.Tick += (_, _) => { if (Settings.Current.HideWindowsBanners) try { WindowsBanners.Hide(); } catch { } };
        _bannerTimer.Start();
        if (Settings.Current.HideWindowsBanners) try { WindowsBanners.Hide(); } catch { }

        if (!Settings.Current.FirstRunDone)
        {
            Settings.Current.FirstRunDone = true;
            Settings.Current.Save();
            if (!StartWithWindows.IsOn) StartWithWindows.Set(true);
            OpenSettings();
            _host.Show(new NotificationData("NotiTop", "Listo", "Desde ahora tus notificaciones salen aquí. Ajústalas en el icono junto al reloj.", null));
        }
        else if (!background)
        {
            OpenSettings();
        }
    }

    void SetupTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ajustes…", null, (_, _) => OpenSettings());
        menu.Items.Add("Probar", null, (_, _) =>
            _host.Show(new NotificationData("NotiTop", "Prueba", "Así se ven tus notificaciones.", null)));
        _pauseItem = new Forms.ToolStripMenuItem("Pausar notificaciones") { CheckOnClick = true, Checked = Settings.Current.Paused };
        _pauseItem.CheckedChanged += (_, _) => { Settings.Current.Paused = _pauseItem.Checked; Settings.Current.Save(); };
        menu.Items.Add(_pauseItem);
        menu.Items.Add("Cerrar todas", null, (_, _) => _host.CloseAll());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => Shutdown());

        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = "NotiTop",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) OpenSettings(); };
        Settings.Changed += () => { if (_pauseItem.Checked != Settings.Current.Paused) _pauseItem.Checked = Settings.Current.Paused; };
    }

    void OpenSettings()
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_host);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        base.OnExit(e);
    }
}
