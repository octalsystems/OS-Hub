using System;
using System.Collections.Generic;
using System.IO;

namespace OS_Hub.Core;

/// <summary>settings.json next to the exe, so the whole Hub can be moved or deleted as one folder.</summary>
public sealed class Settings
{
    readonly string _home;
    readonly string _file;
    readonly Dictionary<string, bool> _on = new(StringComparer.OrdinalIgnoreCase);
    string _folder;

    public Settings(string home)
    {
        _home = home;
        _file = Path.Combine(home, "settings.json");
        var map = Json.Read(_file);
        _folder = map.Text("pluginsFolder");
        GameFolder = map.Text("gameFolder");
        if (map.TryGetValue("plugins", out var v) && v is IDictionary<string, object> plugins)
            foreach (var p in plugins)
                if (p.Value is bool on) _on[p.Key] = on;
    }

    /// <summary>Where the plugins are: "Plugins" next to the exe unless another folder was chosen.</summary>
    public string PluginsFolder
    {
        get => _folder == "" ? Path.Combine(_home, "Plugins") : _folder;
        set => _folder = string.Equals(value, Path.Combine(_home, "Plugins"), StringComparison.OrdinalIgnoreCase) ? "" : value;
    }

    /// <summary>Set by hand when Steam's own records don't lead to the game; otherwise empty.</summary>
    public string GameFolder { get; set; }

    /// <summary>Ours start switched on. Anything else stays off until the player switches it on.</summary>
    public bool IsOn(Plugin p) => p.Dll != null && (_on.TryGetValue(p.Id, out var on) ? on : p.IsOurs);

    public void Set(Plugin p, bool on) => _on[p.Id] = on;

    public void Save() => File.WriteAllText(_file, Json.Write(new Dictionary<string, object>
    {
        ["pluginsFolder"] = _folder,
        ["gameFolder"] = GameFolder,
        ["plugins"] = _on,
    }));
}
