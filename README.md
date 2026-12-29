# [OS] Hub

A small Windows app that starts Space Engineers 2 with the plugins you switch on. Made for the Octal Systems
plugins, and works with anyone else's.

## Before you run it

Plugins are code that runs inside Space Engineers 2 with the same access to your PC as any program you
start, and nobody has checked them. Only add ones you trust, and back up any save you care about.
The Hub isn't signed, so Windows may warn about it the first time.

## Use it

1. Unzip anywhere you own, such as Documents.
2. Open `OS-Hub.exe` and click the plugins you want, so they say **ON**.
3. Press **Launch**. Steam asks you to approve the launch options each time; choose to continue.

**Nothing happens after Launch?** Steam is still waiting for an answer, maybe to an earlier launch. Its window may be
behind others; continue there. If you can't find it, choose Steam > Exit, open Steam again and launch.

**Add a plugin:** drop its DLL, zip or folder on the window, or press **Add plugin**. Adding one you already
have replaces it and keeps your settings files unless the new copy brings its own.
**Remove one:** press **Open** under Plugins folder and delete its folder.

Octal Systems plugins start on. Others stay off until you switch them on.

Also in the window:

- **Copy for Steam** copies the launch options, to start from Steam's own Play button without being asked each time.
  Copy it again whenever you change which plugins are on.
- **Change**, under Plugins folder, uses another folder (normally `Plugins` next to the app).
- **Change game folder** sets where the game is, if the Hub can't find it through Steam.

Your choices are in `settings.json` next to the app. Needs Windows 10 or 11; nothing else to install.

## For plugin makers

Each plugin is a folder holding a DLL of the same name. An optional `plugin.json` beside it fills in the list:

```json
{
  "name": "My plugin",
  "description": "What it does, in a sentence.",
  "author": "You",
  "version": "0.1.0",
  "dll": "MyPlugin.dll",
  "keys": [ { "input": "Keyboard::N", "use": "Toggle it" } ]
}
```

Everything is optional; `dll` is only needed when the DLL isn't named after the folder. Without the file, the
name, author and version come from the DLL.

## Build

`dotnet build -c Release` (.NET SDK 9 or newer) makes `bin\Release\OS-Hub.exe`.
`package.ps1` builds it and zips it with the plugins you have deployed.

## Known limits

- It doesn't check for plugin updates or warn when two plugins use the same key.
