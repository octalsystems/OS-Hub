using System;
using System.ComponentModel;
using System.Windows;
using OS_Hub.Core;

namespace OS_Hub;

/// <summary>One plugin as the list shows it.</summary>
public sealed class PluginRow(Plugin plugin, bool on, Action<PluginRow> changed) : INotifyPropertyChanged
{
    bool _on = on;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Plugin Plugin { get; } = plugin;
    public bool CanLoad => Plugin.Dll != null;
    public string By => Plugin.IsOurs || Plugin.Author == "" ? "" : "  by " + Plugin.Author;
    public Visibility HasDescription => Show(Plugin.Description);
    public Visibility HasKeys => Show(Plugin.Keys);
    public Visibility HasProblem => Show(Plugin.Problem);

    public bool IsOn
    {
        get => _on;
        set
        {
            if (_on == value) return;
            _on = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOn)));
            changed(this);
        }
    }

    static Visibility Show(string text) => text == "" ? Visibility.Collapsed : Visibility.Visible;
}
