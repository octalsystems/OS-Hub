# [OS] Hub

> [!NOTE]
> **AI-GENERATED.** The majority contents of this plugin/mod/etc were made by means of generative AI.

A small Windows app that starts Space Engineers 2 with the plugins you switch on. Made for the Octal Systems
plugins, and works with anyone else's.

## :stop_sign: STOP: READ FIRST

Plugins are code that runs inside Space Engineers 2 with the **same** access to your PC as **any program**. Unless you are absolutely certain that the underlying code of the plugin is safe and trusted, then do **not** install. Do not install any [OS] Octal Systems plugins, mods, etc that do not come from trusted sources like Steam, Github or Nexus, from the official Octal System's account. Refer to [trusted-sources](https://github.com/octalsystems/trusted-sources) for specific platform accounts.


OS-Hub is not signed, so Windows may warn about it the first time.

## Installation

1. Unzip the release zip
2. Open `OS-Hub.exe`. [OS] plugins are **disabled** by default
3. Enable any preferred [OS] plugins, or add some community plugins if preferred. A list of enabled plugins will appear in the right window.
4. When ready, press **Launch**. Steam will prompt you to approve launching Space Engineers 2 with the desired plugins added/enabled.

**Nothing happens after Launch** 
Check to see if Steam is waiting for that prompt to be accepted.

**Add a plugin:** drop its DLL, zip or folder on the window, or press **Add plugin**. Adding one you already
have replaces it and keeps your settings files unless the new copy brings its own.
**Remove one:** press **Open** under Plugins folder and delete its folder.

Also in the window:

- **Copy for Steam** so you can paste the launch options to Space Engineers 2 in Steam, to avoid being prompted each time.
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
