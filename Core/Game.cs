using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OS_Hub.Core;

/// <summary>The Steam install of Space Engineers 2.</summary>
public sealed class Game
{
    const string AppId = "1133870";
    const string ExeName = "SpaceEngineers2.exe";

    public string Folder { get; }
    public string Exe => Path.Combine(Folder, ExeName);
    public string Version => FileVersionInfo.GetVersionInfo(Path.Combine(Folder, "Game2.Simulation.dll")).FileVersion;

    Game(string folder) => Folder = folder;

    public static bool IsRunning
    {
        get
        {
            var all = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName));
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }
    }

    /// <summary>The game in this folder, or in its Game2 subfolder.</summary>
    public static Game? In(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        return new[] { Path.Combine(folder, "Game2"), folder }
            .Where(d => File.Exists(Path.Combine(d, ExeName)) && File.Exists(Path.Combine(d, "Game2.Simulation.dll")))
            .Select(d => new Game(d)).FirstOrDefault();
    }

    /// <summary>Follows Steam's own records: its folder, its libraries, then the game's manifest in one of them.</summary>
    public static Game? Find()
    {
        foreach (var steam in SteamFolders())
            foreach (var library in Libraries(steam))
            {
                var manifest = ReadOrEmpty(Path.Combine(library, "steamapps", $"appmanifest_{AppId}.acf"));
                if (manifest == "") continue;
                var dir = Regex.Match(manifest, "\"installdir\"\\s+\"([^\"]+)\"");
                var game = In(Path.Combine(library, "steamapps", "common", dir.Success ? dir.Groups[1].Value : "SpaceEngineers2"));
                if (game != null) return game;
            }
        return null;
    }

    static IEnumerable<string> SteamFolders()
    {
        var found = new[]
        {
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null),
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null),
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"),
        };
        return found.OfType<string>().Where(s => s != "").Select(s => s.Replace('/', '\\')).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    static IEnumerable<string> Libraries(string steam)
    {
        var listed = Regex.Matches(ReadOrEmpty(Path.Combine(steam, "steamapps", "libraryfolders.vdf")), "\"path\"\\s+\"([^\"]+)\"");
        return new[] { steam }.Concat(listed.Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    static string ReadOrEmpty(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    /// <summary>
    /// The one argument that loads plugins. The game reads only the first "-plugins:" it is given, so every DLL goes into it.
    /// Empty with no plugins, which starts the plain game.
    /// </summary>
    public static string Arguments(IEnumerable<string> dlls)
    {
        var list = string.Join(";", dlls.Select(WithoutSpaces));
        return list == "" ? "" : $"\"-plugins:{list}\"";
    }

    /// <summary>
    /// The game hands its arguments to Steam and is started again by it; quotes are lost on the way, so a space could cut the list short.
    /// Windows' short form of the folder (C:\MYPLUG~1) has none. The file name stays: the game only accepts a lower-case ".dll".
    /// Where a drive has no short names, the path comes back as it was.
    /// </summary>
    public static string WithoutSpaces(string dll)
    {
        if (!dll.Contains(" ")) return dll;
        var buffer = new StringBuilder(1024);
        var length = GetShortPathName(Path.GetDirectoryName(dll)!, buffer, buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? Path.Combine(buffer.ToString(), Path.GetFileName(dll)) : dll;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int GetShortPathName(string path, StringBuilder shortPath, int size);

    /// <summary>Starting the exe is enough: the game has Steam start it again with the same argument.</summary>
    public void Start(string arguments) =>
        Process.Start(new ProcessStartInfo(Exe, arguments) { WorkingDirectory = Folder, UseShellExecute = false })?.Dispose();
}
