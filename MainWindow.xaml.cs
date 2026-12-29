using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using OS_Hub.Core;

namespace OS_Hub;

public partial class MainWindow : Window
{
    readonly Settings _settings = new(AppDomain.CurrentDomain.BaseDirectory);
    List<PluginRow> _rows = [];
    Game? _game;
    string _contents = "";

    public MainWindow()
    {
        InitializeComponent();
        Launch.Click += (_, _) => Try(StartGame);
        Add.Click += (_, _) => Try(PickFile);
        OpenFolder.Click += (_, _) => Try(ShowFolder);
        More.Click += (_, _) => ShowMore();
        FindGame.Click += (_, _) => Try(PickGame);
        DragOver += OnDrag;
        Drop += OnDropped;
        // Plugins may have been added or removed in Explorer meanwhile. Rebuilding the rows only when that happened
        // keeps the click that brought the window forward from landing on a row that is being replaced.
        Activated += (_, _) => Try(() => { if (Contents() != _contents) Refresh(); });
        _game = Game.In(_settings.GameFolder) ?? Game.Find();
        Try(Refresh);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Dark title bar. Older Windows 10 builds don't know the attribute and ignore it.
        var on = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    /// <summary>Changes whenever a plugin DLL or manifest is added, removed or replaced.</summary>
    string Contents()
    {
        var folder = _settings.PluginsFolder;
        if (!Directory.Exists(folder)) return "";
        return string.Join("|", Directory.GetDirectories(folder)
            .SelectMany(d => new[] { d }.Concat(Directory.GetFiles(d, "*.dll")).Concat(Directory.GetFiles(d, Plugin.ManifestName)))
            .Select(f => f + File.GetLastWriteTimeUtc(f).Ticks));
    }

    void Refresh()
    {
        var folder = _settings.PluginsFolder;
        _contents = Contents();
        var plugins = Directory.Exists(folder) ? Directory.GetDirectories(folder).Select(Plugin.Read) : [];
        _rows = plugins.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new PluginRow(p, _settings.IsOn(p), OnToggled)).ToList();
        Ours.ItemsSource = _rows.Where(r => r.Plugin.IsOurs).ToList();
        Others.ItemsSource = _rows.Where(r => !r.Plugin.IsOurs).ToList();
        NoOurs.Visibility = Ours.HasItems ? Visibility.Collapsed : Visibility.Visible;
        NoOthers.Visibility = Others.HasItems ? Visibility.Collapsed : Visibility.Visible;

        GameLine.Text = _game == null ? "Space Engineers 2 not found" : $"Space Engineers 2  {_game.Version}";
        GameLine.Foreground = Brush(_game == null ? "Rust" : "Moss");
        FindGame.Visibility = _game == null ? Visibility.Visible : Visibility.Collapsed;
        Launch.IsEnabled = _game != null;
        ShowCount();
    }

    void OnToggled(PluginRow row) => Try(() =>
    {
        _settings.Set(row.Plugin, row.IsOn);
        ShowCount();
        _settings.Save();
    });

    void ShowCount()
    {
        var on = _rows.Count(r => r.IsOn);
        Launch.Content = on switch
        {
            0 => "Launch without plugins",
            1 => "Launch with 1 plugin",
            _ => $"Launch with {on} plugins",
        };
    }

    string Arguments() => Game.Arguments(_rows.Where(r => r.IsOn).Select(r => r.Plugin.Dll!));

    void StartGame()
    {
        if (_game == null) return;
        if (Game.IsRunning) { Say("Space Engineers 2 is already running. Close it first, then launch.", "Rust"); return; }
        Refresh();
        var arguments = Arguments();
        _game.Start(arguments);
        if (arguments.Contains(" "))
            Say("Starting. A plugin's path has a space in it, which may stop plugins loading. If they don't appear, move the Hub to a folder without spaces.", "Rust");
        else
            Say(arguments == "" ? "Starting without plugins." : "Starting. Steam will ask about the launch options; choose to continue.", "Moss");
    }

    void PickFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Add a plugin", Filter = "Plugins (*.dll, *.zip)|*.dll;*.zip", Multiselect = true,
        };
        if (dialog.ShowDialog(this) == true) AddAll(dialog.FileNames);
    }

    static void OnDrag(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void OnDropped(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        // Explorer waits until the drop returns, so ask afterwards.
        Dispatcher.BeginInvoke(new Action(() => Try(() => AddAll(paths))));
    }

    void AddAll(string[] paths)
    {
        using var importer = new Importer();
        var found = paths.SelectMany(importer.Look).ToList();
        if (found.Count == 0) { Say("No Space Engineers 2 plugin found in that.", "Rust"); return; }

        var folder = _settings.PluginsFolder;
        var lines = found.Select(f =>
        {
            var size = f.Files.Sum(x => new FileInfo(x.From).Length) / 1048576.0;
            var replaces = Directory.Exists(Path.Combine(folder, f.Id)) ? ", replaces the installed copy" : "";
            return $"  {f.Id}  ({f.Files.Count} {(f.Files.Count == 1 ? "file" : "files")}, {size:0.0} MB{replaces})";
        });
        var answer = MessageBox.Show(this,
            $"Add this to your plugins?\n\n{string.Join("\n", lines)}\n\n" +
            "A plugin runs with the same access to your PC as any program you start, and nobody has checked it. Only add it if you trust where it came from.",
            "Add plugin", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (answer != MessageBoxResult.OK) return;

        foreach (var plugin in found) Importer.CopyIn(plugin, folder);
        Refresh();
        var names = string.Join(", ", found.Select(f => f.Id));
        Say($"Added {names}. Tick it to load it.", "Moss");
    }

    void ShowFolder()
    {
        Directory.CreateDirectory(_settings.PluginsFolder);
        Process.Start(new ProcessStartInfo(_settings.PluginsFolder) { UseShellExecute = true })?.Dispose();
    }

    void ShowMore()
    {
        var menu = new ContextMenu { PlacementTarget = More, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        menu.Items.Add(Item("Copy Steam launch options", CopyArguments));
        menu.Items.Add(Item("Use another plugins folder...", PickPluginsFolder));
        menu.Items.Add(Item("Choose the game folder...", PickGame));
        menu.IsOpen = true;
    }

    MenuItem Item(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => Try(action);
        return item;
    }

    void CopyArguments()
    {
        var arguments = Arguments();
        if (arguments == "") { Say("Tick a plugin first.", "Rust"); return; }
        Clipboard.SetText(arguments);
        Say("Copied. Paste it into Steam: Space Engineers 2 > Properties > Launch Options. Copy it again after changing what's ticked.", "Moss");
    }

    void PickPluginsFolder()
    {
        if (PickFolder("Folder that holds your plugins, one folder each", _settings.PluginsFolder) is not { } folder) return;
        _settings.PluginsFolder = folder;
        _settings.Save();
        Refresh();
        Say($"Using {folder}", "Mid");
    }

    void PickGame()
    {
        if (PickFolder("Folder that holds SpaceEngineers2.exe", _game?.Folder ?? "") is not { } folder) return;
        if (Game.In(folder) is not { } game) { Say("Space Engineers 2 isn't in that folder.", "Rust"); return; }
        _game = game;
        _settings.GameFolder = game.Folder;
        _settings.Save();
        Refresh();
        Say("Game found.", "Moss");
    }

    static string? PickFolder(string title, string start)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = title, SelectedPath = start };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }

    void Say(string text, string colour)
    {
        Status.Text = text;
        Status.Foreground = Brush(colour);
    }

    Brush Brush(string name) => (Brush)FindResource(name);

    /// <summary>File and process trouble is shown in the window instead of closing it.</summary>
    void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception
                                      or ArgumentException or NotSupportedException or ExternalException)
        {
            Say(e.Message, "Rust");
        }
    }
}
