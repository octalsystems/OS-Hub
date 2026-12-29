using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using OSHub.Core;

namespace OSHub;

public partial class MainWindow : Window
{
    readonly Settings _settings = new(AppDomain.CurrentDomain.BaseDirectory);
    List<PluginRow> _rows = [];
    Game? _game;
    string _contents = "";
    string _version = "-";
    /// <summary>When Launch was pressed, until the game that Steam starts is up.</summary>
    DateTime? _launched;
    DateTime _lastGone;
    bool _saidStuck;
    readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(2) };

    public MainWindow()
    {
        InitializeComponent();
        Launch.Click += (_, _) => Try(StartGame);
        Add.Click += (_, _) => Try(PickFile);
        OpenFolder.Click += (_, _) => Try(ShowFolder);
        CopyOptions.Click += (_, _) => Try(CopyArguments);
        ChangeFolder.Click += (_, _) => Try(PickPluginsFolder);
        Minimize.Click += (_, _) => SystemCommands.MinimizeWindow(this);
        Maximize.Click += (_, _) => { if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); };
        Exit.Click += (_, _) => Close();
        // A maximised window hangs over the screen edges by the width of the frame.
        StateChanged += (_, _) => Frame.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        DragLeave += (_, _) => ShowDrop(false);
        FindGame.Click += (_, _) => Try(PickGame);
        Loaded += (_, _) => Centre();
        LinkBar.ItemsSource = Links.All;
        About.Text = $"Octal Systems  {typeof(MainWindow).Assembly.GetName().Version.ToString(3)}  /  Not affiliated with Keen Software House";
        DragOver += OnDrag;
        Drop += OnDropped;
        _watch.Tick += (_, _) => { FollowLaunch(); ShowGame(); };
        _watch.Start();
        // Plugins may have been added or removed in Explorer meanwhile. Rebuilding the rows only when that happened
        // keeps the click that brought the window forward from landing on a row that is being replaced.
        Activated += (_, _) => Try(() => { if (Contents() != _contents) Refresh(); });
        SetGame(Game.In(_settings.GameFolder) ?? Game.Find());
        Try(Refresh);
    }

    /// <summary>
    /// WPF centres with the main monitor's scale, so on a monitor with another scale the window opened partly off screen.
    /// Placed again here in real pixels, once the window has its size on the monitor it opened on.
    /// </summary>
    void Centre()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var area = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        GetWindowRect(handle, out var now);
        int width = Math.Min(now.Right - now.Left, area.Width), height = Math.Min(now.Bottom - now.Top, area.Height);
        const uint keepOrderAndFocus = 0x0004 | 0x0010;
        SetWindowPos(handle, IntPtr.Zero, area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height, keepOrderAndFocus);
    }

    struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    void SetGame(Game? game)
    {
        _game = game;
        _version = game?.Version ?? "-";
    }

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

        FolderPath.Text = folder;
        ShowGame();
        ShowCount();
    }

    void OnToggled(PluginRow row) => Try(() =>
    {
        _settings.Set(row.Plugin, row.IsOn);
        ShowCount();
        _settings.Save();
    });

    /// <summary>Also runs on a timer, so Launch comes back by itself when the game closes.</summary>
    void ShowGame()
    {
        var running = _game != null && Game.IsRunning;
        GameVersion.Text = _version;
        GameState.Text = _game == null ? "Not found. Press Change game folder." : running ? "Running" : _launched != null ? "Waiting for Steam" : "Ready";
        Launch.IsEnabled = _game != null && !running;
        Launch.Content = running ? "RUNNING" : "LAUNCH";
    }

    /// <summary>
    /// The game closes after a few seconds and has Steam start it again, once the user approves. Steam ignores every
    /// further start while an earlier approval is unanswered, even one whose window is gone, so say so instead of looking ready.
    /// </summary>
    void FollowLaunch()
    {
        if (_launched is not { } launched) return;
        var now = DateTime.UtcNow;
        if (Game.IsRunning)
        {
            // The first copy only lives a few seconds. One that stays is the real game.
            if (now - _lastGone < TimeSpan.FromSeconds(15)) return;
            _launched = null;
            if (_saidStuck) Say("Space Engineers 2 is running.", "Mint");
            return;
        }
        _lastGone = now;
        if (_saidStuck || now - launched < TimeSpan.FromSeconds(25)) return;
        _saidStuck = true;
        Say("Steam hasn't started the game yet. Look for its window asking about launch options and continue. " +
            "If there isn't one, Steam is stuck: choose Steam > Exit, open Steam again, then launch.", "Fault");
    }

    void ShowCount()
    {
        var on = _rows.Where(r => r.IsOn).Select(r => r.Plugin.Name).ToList();
        Count.Text = $"{on.Count} of {_rows.Count}";
        Loading.ItemsSource = on.Count == 0 ? ["No plugins. The game starts as normal."] : on;
    }

    string Arguments() => Game.Arguments(_rows.Where(r => r.IsOn).Select(r => r.Plugin.Dll!));

    void StartGame()
    {
        if (_game == null) return;
        if (Game.IsRunning) { Say("Space Engineers 2 is already running. Close it first, then launch.", "Fault"); return; }
        Refresh();
        var arguments = Arguments();
        _game.Start(arguments);
        _launched = _lastGone = DateTime.UtcNow;
        _saidStuck = false;
        if (arguments.Contains(" "))
            Say("Starting. A plugin's path has a space in it, which may stop plugins loading. If they don't appear, move the Hub to a folder without spaces.", "Fault");
        else
            Say(arguments == "" ? "Starting without plugins." : "Starting. Steam will ask about the launch options; choose to continue.", "Mint");
    }

    void PickFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Add a plugin", Filter = "Plugins (*.dll, *.zip)|*.dll;*.zip", Multiselect = true,
        };
        if (dialog.ShowDialog(this) == true) AddAll(dialog.FileNames);
    }

    void OnDrag(object sender, DragEventArgs e)
    {
        var files = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        ShowDrop(files);
    }

    void ShowDrop(bool over)
    {
        DropTag.Background = Brush(over ? "White" : "Screen");
        DropText.Foreground = Brush(over ? "Screen" : "White");
        Map.Stroke = Brush(over ? "Mint" : "Line");
    }

    void OnDropped(object sender, DragEventArgs e)
    {
        ShowDrop(false);
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        // Explorer waits until the drop returns, so ask afterwards.
        Dispatcher.BeginInvoke(new Action(() => Try(() => AddAll(paths))));
    }

    void AddAll(string[] paths)
    {
        using var importer = new Importer();
        var found = paths.SelectMany(importer.Look).ToList();
        if (found.Count == 0) { Say("No Space Engineers 2 plugin found in that.", "Fault"); return; }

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
        Say($"Added {names}. Switch it on to load it.", "Mint");
    }

    void OnLink(object sender, RoutedEventArgs e) => Try(() =>
        Process.Start(new ProcessStartInfo(((Link)((FrameworkElement)sender).DataContext).Url) { UseShellExecute = true })?.Dispose());

    void ShowFolder()
    {
        Directory.CreateDirectory(_settings.PluginsFolder);
        Process.Start(new ProcessStartInfo(_settings.PluginsFolder) { UseShellExecute = true })?.Dispose();
    }

    void CopyArguments()
    {
        var arguments = Arguments();
        if (arguments == "") { Say("Switch a plugin on first.", "Fault"); return; }
        Clipboard.SetText(arguments);
        Say("Copied. Paste it into Steam: Space Engineers 2 > Properties > Launch Options. Copy it again after changing which plugins are on.", "Mint");
    }

    void PickPluginsFolder()
    {
        if (PickFolder("Folder that holds your plugins, one folder each", _settings.PluginsFolder) is not { } folder) return;
        _settings.PluginsFolder = folder;
        _settings.Save();
        Refresh();
        Say($"Using {folder}", "White");
    }

    void PickGame()
    {
        if (PickFolder("Folder that holds SpaceEngineers2.exe", _game?.Folder ?? "") is not { } folder) return;
        if (Game.In(folder) is not { } game) { Say("Space Engineers 2 isn't in that folder.", "Fault"); return; }
        SetGame(game);
        _settings.GameFolder = game.Folder;
        _settings.Save();
        Refresh();
        Say("Game found.", "Mint");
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
        Notice.Visibility = Visibility.Visible;
    }

    Brush Brush(string name) => (Brush)FindResource(name);

    /// <summary>File and process trouble is shown in the window instead of closing it.</summary>
    void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception
                                      or ArgumentException or NotSupportedException or ExternalException)
        {
            Say(e.Message, "Fault");
        }
    }
}
