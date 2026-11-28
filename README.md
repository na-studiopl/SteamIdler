# SteamIdler

**English** · [Polski](README.pl.md)

A small Windows app that adds playtime to the Steam games on your account while you are away, without launching them. It works with the Steam client already running on your PC, so it never asks for your password.

![SteamIdler idling a few games](docs/screenshot.png)

*The screenshots use made-up games and artwork.*

## Features

- Idle up to 32 games at once.
- Goals: stop a game automatically after a set time, or when it reaches a total number of hours.
- Keeps the PC awake while idling. The screen can still turn off.
- Closing the window while something is idling keeps the app next to the clock.
- Resume the games you ran last with one click.
- Your library with the artwork Steam has already saved. Add any other game by its AppID or SteamDB link.
- English, Deutsch, Español, Français, Polski and Українська. The first start follows your Windows language, and you can switch at any time in the settings.

## Requirements

- Windows 10 or 11, 64-bit
- Steam, running and signed in
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64)

## Download

Get `SteamIdler-win-x64.zip` from the [latest release](../../releases/latest), unpack it anywhere and run `SteamIdler.exe`.

The program is not code-signed, so Windows may show "Windows protected your PC". Choose **More info → Run anyway**, or build it yourself.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). In the project folder, run:

```powershell
dotnet publish -c Release -o publish
```

The app is then `publish\SteamIdler.exe`.

## How it works

For every game you start, SteamIdler runs a second copy of itself that tells your running Steam client it is that game, using the client's own `steamclient64.dll`. Steam counts that as playing it, so your friends see you in the game and the time is added to your playtime. Stopping the game ends that copy.

Steam only accepts games that are on your account. Any other game is refused.

This relies on the layout of the client interfaces `SteamClient018` and `STEAMAPPS_INTERFACE_VERSION008`, so a future Steam update could break it.

## Privacy

- No password, no Steam Web API key, and no network connections of its own.
- It reads from your Steam installation and its registry entries: the signed-in profile, installed games, playtime, game names and artwork. The hours shown are the ones Steam last saved on your PC.
- It stores only the games you added by hand, the set you ran last and your settings, in `%APPDATA%\SteamIdler`.

## Translating

1. Copy `lang/en.json` to `lang/<code>.json`, where `<code>` is the two-letter language code, for example `it`.
2. Set `_name` (the language's own name) and `_culture` (such as `it-IT`), then translate the values. Keep the keys and the `{0}` placeholders.
3. Check the file and build:

```powershell
powershell -ExecutionPolicy Bypass -File tools/check-languages.ps1
dotnet publish -c Release -o publish
```

The new language appears in the settings on its own. Pull requests with translations or fixes are welcome.

## Project layout

| File | What it does |
| --- | --- |
| `Program.cs` | Entry point; keeps a single window |
| `MainWindow.xaml`, `MainWindow.xaml.cs` | The window |
| `IdleWorker.cs`, `IdleSessions.cs` | One process per idling game |
| `SteamConnection.cs` | Talks to `steamclient64.dll` |
| `SteamData.cs`, `Vdf.cs` | Read Steam's local files |
| `GameArt.cs`, `GameItem.cs` | Game artwork and list entries |
| `Goal.cs`, `SleepBlocker.cs`, `TrayIcon.cs`, `Settings.cs` | Goals, sleep, tray icon, settings |
| `Loc.cs`, `lang/` | Translations |

## Disclaimer

SteamIdler is not affiliated with or endorsed by Valve. Steam is a trademark of Valve Corporation. Use it at your own risk: the authors take no responsibility for anything that happens to your account.

## License

[MIT](LICENSE)
