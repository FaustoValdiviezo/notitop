# NotiTop

**Your Windows notifications, where you can actually see them.**
*Tus notificaciones de Windows, donde sí las ves.*

Windows 11 always shows notifications in the bottom-right corner and doesn't let you move them, so they end up covering whatever you're typing. NotiTop shows them at the top of the screen (or wherever you choose) with a clean design you can tweak.

> Screenshot / GIF goes here.

## What it does

- Shows every notification at the **top center**, **top left**, **top right** or **bottom center**.
- **Live settings panel** with a preview: duration, width, how many at once, colors, themes.
- **4 themes**: Control Center (default), Graphite, Light, Midnight.
- **Pick which apps** show up. Muted apps still reach the notification center (Win + N).
- **Hover to pause** the countdown. Click a card to open the notification center.
- **Optionally** hides Windows' own bottom-right pop-ups so you don't see everything twice. Turning it off puts every app back exactly as it was.
- Tray icon: settings, test, pause, close all.

## Privacy

NotiTop reads your notifications to show them, and that's it. **Everything happens on your computer. It never connects to the internet**, has no analytics and stores nothing but its own settings in `%APPDATA%\NotiTop`. The code is all here, so you can check it yourself.

## Install

1. Download `NotiTop.exe` from [Releases](../../releases) and run it. Nothing else to install.
2. NotiTop isn't code-signed yet, so Windows SmartScreen may warn you. Click **More info → Run anyway**.
3. Windows will ask for permission to read notifications. Say yes.

On first run, NotiTop starts with Windows. You can turn that off in its settings.

## Uninstall

1. In settings, turn off **"Ocultar los avisos de Windows de abajo a la derecha"** (this restores Windows' pop-ups) and **"Arrancar con Windows"**.
2. Close NotiTop from the tray icon and delete `NotiTop.exe` and `%APPDATA%\NotiTop`.

## Build

```powershell
dotnet build src/NotiTop/NotiTop.csproj -c Release
dotnet publish src/NotiTop/NotiTop.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Requires Windows 10 1809 or later and the .NET 8 SDK.

## How it works

NotiTop uses the Windows `UserNotificationListener` API to read the notifications Windows already keeps in the notification center, and draws its own cards with WPF. Hiding Windows' pop-ups sets `ShowBanner = 0` per app under `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings`, after saving each app's original value so it can be restored.

## Credits

Made by [Fausto Valdiviezo](https://faustovaldiviezo.com).
Fonts: Big Shoulders Display, Manrope and JetBrains Mono, under the SIL Open Font License (see `licenses/`).

## License

MIT
