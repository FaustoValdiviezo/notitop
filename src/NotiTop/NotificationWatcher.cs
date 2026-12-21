using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace NotiTop;

public record NotificationData(string App, string Title, string Body, ImageSource? Icon);

/// <summary>
/// Reads the notifications Windows keeps in the notification center and reports the new ones.
/// Everything stays on this computer: nothing is sent anywhere.
/// </summary>
public class NotificationWatcher
{
    readonly UserNotificationListener _listener = UserNotificationListener.Current;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly Dictionary<string, ImageSource?> _icons = new();
    HashSet<uint> _known = new();
    bool _busy;

    public event Action<NotificationData>? NewNotification;
    public event Action<string>? AppSeen;

    public async Task<bool> StartAsync()
    {
        var access = await _listener.RequestAccessAsync();
        if (access != UserNotificationListenerAccessStatus.Allowed) return false;

        // What is already there is old news: don't show it again.
        foreach (var n in await _listener.GetNotificationsAsync(NotificationKinds.Toast))
        {
            _known.Add(n.Id);
            AppSeen?.Invoke(AppName(n));
        }
        _timer.Tick += async (_, _) => await PollAsync();
        _timer.Start();
        return true;
    }

    async Task PollAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var list = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            var now = new HashSet<uint>();
            foreach (var n in list)
            {
                now.Add(n.Id);
                if (_known.Contains(n.Id)) continue;

                var app = AppName(n);
                AppSeen?.Invoke(app);
                var texts = n.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric)?
                    .GetTextElements().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList()
                    ?? new List<string>();
                var title = texts.Count > 0 ? texts[0] : "";
                var body = texts.Count > 1 ? string.Join("\n", texts.Skip(1)) : "";
                NewNotification?.Invoke(new NotificationData(app, title, body, await IconAsync(n, app)));
            }
            _known = now;
        }
        catch { /* the listener sometimes fails while Windows is busy; try again next tick */ }
        finally { _busy = false; }
    }

    static string AppName(UserNotification n)
    {
        try { return n.AppInfo?.DisplayInfo?.DisplayName ?? "Windows"; }
        catch { return "Windows"; }
    }

    async Task<ImageSource?> IconAsync(UserNotification n, string app)
    {
        if (_icons.TryGetValue(app, out var cached)) return cached;
        ImageSource? img = null;
        try
        {
            var logo = n.AppInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(64, 64));
            using var ras = await logo.OpenReadAsync();
            using var s = ras.AsStreamForRead();
            var mem = new MemoryStream();
            await s.CopyToAsync(mem);
            mem.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = mem;
            bmp.EndInit();
            bmp.Freeze();
            img = bmp;
        }
        catch { }
        _icons[app] = img;
        return img;
    }
}
