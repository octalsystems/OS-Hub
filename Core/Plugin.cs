using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace OS_Hub.Core;

/// <summary>One folder inside the plugins folder.</summary>
public sealed class Plugin
{
    public const string ManifestName = "plugin.json";
    const string Maker = "Octal Systems";

    /// <summary>The folder's name; what the on/off choice is remembered under.</summary>
    public string Id { get; private set; } = "";
    public string Folder { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string Author { get; private set; } = "";
    public string Version { get; private set; } = "";
    public string Keys { get; private set; } = "";
    /// <summary>The DLL to give the game; null when it can't be told, and then <see cref="Problem"/> says why.</summary>
    public string? Dll { get; private set; }
    public string Problem { get; private set; } = "";
    public bool IsOurs { get; private set; }

    public static Plugin Read(string folder)
    {
        var manifest = Json.Read(Path.Combine(folder, ManifestName));
        var p = new Plugin { Folder = folder, Id = Path.GetFileName(folder) };
        (p.Dll, p.Problem) = FindDll(folder, manifest.Text("dll"));

        FileVersionInfo? info = p.Dll == null ? null : FileVersionInfo.GetVersionInfo(p.Dll);
        p.Name = First(manifest.Text("name"), info?.ProductName, p.Id);
        p.Author = First(manifest.Text("author"), info?.CompanyName);
        // An author left at the build default is just the DLL's own name again.
        if (p.Dll != null && p.Author == Path.GetFileNameWithoutExtension(p.Dll)) p.Author = "";
        p.Version = First(manifest.Text("version"), info?.FileVersion);
        p.Description = manifest.Text("description");
        // The game splits its plugin list on semicolons.
        if (p.Dll?.Contains(";") == true) (p.Dll, p.Problem) = (null, "The folder path has a semicolon in it, which the game can't read. Rename the folder.");
        p.Keys = string.Join("\n", manifest.Items("keys").Select(KeyLine).Where(k => k != ""));
        p.IsOurs = p.Author == Maker;
        return p;
    }

    static string KeyLine(IDictionary<string, object> key)
    {
        var input = key.Text("input");
        var at = input.LastIndexOf("::", StringComparison.Ordinal);
        if (at >= 0) input = input.Substring(at + 2);
        return input == "" ? "" : $"[{input}] {key.Text("use")}".TrimEnd();
    }

    static (string?, string) FindDll(string folder, string named)
    {
        if (named != "")
        {
            // Only a plain file name: a manifest must not point outside its own folder.
            var path = named == Path.GetFileName(named) ? Path.Combine(folder, named) : "";
            return File.Exists(path) ? (path, "") : (null, $"plugin.json names \"{named}\", which isn't in this folder.");
        }
        var same = Path.Combine(folder, Path.GetFileName(folder) + ".dll");
        if (File.Exists(same)) return (same, "");
        var found = Directory.GetFiles(folder, "*.dll").Where(LooksLikePlugin).ToList();
        return found.Count switch
        {
            1 => (found[0], ""),
            0 => (null, "No Space Engineers 2 plugin DLL in this folder."),
            _ => (null, "Several plugin DLLs in this folder. Give each its own folder."),
        };
    }

    /// <summary>
    /// Every plugin implements the game's Keen.VRage.Core.Plugins.IPlugin, so both names are in the DLL's metadata.
    /// Read as bytes: the DLL is never loaded, so nothing in it runs here.
    /// </summary>
    public static bool LooksLikePlugin(string dll)
    {
        try
        {
            var text = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(dll));
            return text.Contains("Keen.VRage.Core.Plugins\0") && text.Contains("IPlugin\0");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    static string First(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";
}
