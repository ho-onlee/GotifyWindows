# GotifyWindows

A small Windows tray app that connects to your [Gotify](https://gotify.net) server and shows each incoming notification as a Steam-style popup in the bottom-right corner of the screen.

## Quick start

1. Run `dist\GotifyWindows.exe` (requires the .NET 10 Desktop Runtime).
2. The settings window opens on first run. Enter:
   - **Server URL**, e.g. `https://gotify.example.com`
   - **Client token**: create one in the Gotify web UI under *Clients*. An app token will not work because it can only send messages.
3. Click **Test connection** to verify the server and token.
4. Click **Save**. The window closes and the app keeps running in the tray, which may be under the hidden-icons arrow.

Tray menu (right-click the icon): connection status, Settings..., Send test popup, Exit. Clicking the icon shows recent notifications; double-clicking opens Settings. The tray icon gets a badge while there are unread notifications.

## Build

Close the running GotifyWindows app before publishing to `dist`, because Windows locks the executable while it is running.

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

## Project layout

| Path | Purpose |
|---|---|
| `GotifyWindows.csproj` | Project file: .NET 10 Windows Forms, `WinExe` (no console window), assembly name `GotifyWindows`. |
| `Program.cs` | Entry point and the tray logic (`TrayContext`). |
| `GotifyClient.cs` | Talks to the Gotify server: WebSocket listener and connection test. |
| `ToastForm.cs` | The popup window. |
| `SettingsForm.cs` | The settings window. |
| `Settings.cs` | `AppSettings`: loads and saves the settings and manages launch-on-boot. |
| `dist/` | Published output (`GotifyWindows.exe`). Generated. |
| `bin/`, `obj/` | Build intermediates. Generated; safe to delete. |

Files created at runtime outside the project:

- `%APPDATA%\GotifyWindows\settings.json` holds your settings. The client token is stored in plain text.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` has a `GotifyWindows` value pointing at the exe when launch-on-boot is enabled.

## How it works

### Startup (`Program.cs`)
1. `Main` takes a named mutex (`GotifyWindows.SingleInstance`). If another copy already holds it, the new one exits, so only one instance runs.
2. `Application.Run(new TrayContext())` starts the app with no main window, so it lives only in the tray.
3. `TrayContext` creates the `NotifyIcon` (the icon is drawn in code: a blue circle with a "G") and the right-click menu.
4. It calls `AppSettings.ApplyAutostart()` to sync the startup registry entry with the setting, then `Connect()`.
5. If no server URL is configured yet, the settings window opens automatically.

### Receiving notifications (`GotifyClient.cs`)
1. On `Start()`, a background task runs a loop. If the URL or token is empty it reports "Not configured" and stops.
2. It fetches `GET /application` to map application IDs to names, such as "Backup script". The popup header uses these names.
3. It opens a WebSocket to `/stream`. `http` becomes `ws` and `https` becomes `wss`. The client token is sent in the `X-Gotify-Key` header.
4. Each incoming JSON message is parsed for `title`, `message`, `priority` and `appid`. Messages below the **Minimum priority** setting are dropped. Others raise the `MessageReceived` event.
5. If the connection fails or drops, it reports "Disconnected: ..." and retries every 5 seconds. `StatusChanged` events update the tray menu and tooltip.
6. Events arrive on a background thread, so `TrayContext` uses `BeginInvoke` to hand them to the UI thread.

### Popups (`ToastForm.cs`)
- A borderless, always-on-top tool window with the no-activate style, so it never steals keyboard focus or appears in the taskbar or Alt-Tab.
- It slides up from the bottom edge of the primary screen's working area, above the taskbar.
- It shows the application name (small, blue), the title (bold) and the message body. The accent bar on the left is blue, or orange-red for priority 8 and above.
- Several popups stack upward. When one closes, the rest move down to fill the gap.
- It disappears after the configured number of seconds, or immediately when you click or swipe it horizontally. Clicking or swiping marks it as seen; timing out does not.
- A system sound plays if enabled.

### Settings (`SettingsForm.cs`, `Settings.cs`)
- Fields: server URL, client token (with a Show toggle), popup duration (1-60 seconds), number of recent entries to show when clicking the tray icon (1-20), minimum priority (0-10), play sound, launch on startup.
- **Test connection** calls `GotifyClient.TestAsync` with the values currently typed in, without saving:
  1. `GET /version` checks that the server is reachable and is Gotify.
  2. `GET /current/user` with the token checks the token. A 401 or 403 means it was rejected.
  3. The result is shown in the window, in green on success or red on failure.
- **Save** writes `settings.json`, updates the startup registry entry (adds it if enabled, removes it if not), reconnects with the new settings, closes the window, and shows a popup saying "Connected" or what went wrong.

### Launch on boot
`AppSettings.ApplyAutostart()` writes the full path of the running exe to the per-user `Run` registry key (no admin rights needed). If you move the exe, open the app once from its new location to update the path.

## Troubleshooting
- **"token was rejected"**: you probably used an application token. Create a *client* token.
- **Connects but no popups**: check *Minimum priority*, and use *Send test popup* in the tray menu to confirm that popups themselves work.
- **Behind a reverse proxy**: it must pass WebSocket upgrades for `/stream`.
- **Icon not visible**: click the `^` hidden-icons arrow in the taskbar. To pin it, drag it onto the taskbar.
