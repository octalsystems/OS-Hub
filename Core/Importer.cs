using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace OS_Hub.Core;

/// <summary>A plugin found in something the player added, not yet copied into the plugins folder.</summary>
public sealed class Incoming(string id, IReadOnlyList<(string From, string To)> files)
{
    public string Id { get; } = id;
    /// <summary>Full source path, and the path below the plugin's own folder.</summary>
    public IReadOnlyList<(string From, string To)> Files { get; } = files;
}

/// <summary>Finds plugins in DLLs, zips and folders, and copies them in.</summary>
public sealed class Importer : IDisposable
{
    const long MaxUnpacked = 1L << 30;
    readonly string _temp = Path.Combine(Path.GetTempPath(), "OS_Hub-" + Guid.NewGuid().ToString("N"));

    /// <summary>Every plugin in a DLL, zip or folder. Empty when there is none.</summary>
    public List<Incoming> Look(string path)
    {
        if (Directory.Exists(path)) return LookInFolder(Path.GetFullPath(path).TrimEnd('\\'));
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".dll": return Plugin.LooksLikePlugin(path) ? [FromDll(path)] : [];
            case ".zip": return LookInFolder(Unpack(path));
            default: return [];
        }
    }

    /// <summary>A loose DLL may sit in Downloads, so only the DLLs it needs come along, not everything beside it.</summary>
    static Incoming FromDll(string dll)
    {
        var dir = Path.GetDirectoryName(dll)!;
        var take = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var todo = new Queue<string>([dll]);
        while (todo.Count > 0)
        {
            var next = todo.Dequeue();
            if (!File.Exists(next) || !take.Add(next)) continue;
            foreach (var needed in References(next)) todo.Enqueue(Path.Combine(dir, needed + ".dll"));
        }
        return new Incoming(Path.GetFileNameWithoutExtension(dll), take.Select(f => (f, Path.GetFileName(f))).ToList());
    }

    static IEnumerable<string> References(string dll)
    {
        // Reflection-only reads the reference list without running any of the DLL's code.
        try { return Assembly.ReflectionOnlyLoad(File.ReadAllBytes(dll)).GetReferencedAssemblies().Select(a => a.Name).ToList(); }
        catch (Exception e) when (e is BadImageFormatException or IOException) { return []; }
    }

    static List<Incoming> LookInFolder(string root)
    {
        var found = new List<Incoming>();
        var dirs = new[] { root }.Concat(Directory.GetDirectories(root, "*", SearchOption.AllDirectories)).OrderBy(d => d.Length);
        var taken = new List<string>();
        foreach (var dir in dirs)
        {
            if (taken.Any(t => dir.StartsWith(t + "\\", StringComparison.OrdinalIgnoreCase))) continue;
            var dlls = Directory.GetFiles(dir, "*.dll").Where(Plugin.LooksLikePlugin).ToList();
            if (dlls.Count > 1)
            {
                // Several plugins side by side: each gets its own folder.
                found.AddRange(dlls.Select(FromDll));
                continue;
            }
            if (dlls.Count == 0) continue;
            // The rest of the folder comes too: plugins keep shaders, settings and subfolders next to their DLL.
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Select(f => (f, f.Substring(dir.TrimEnd('\\').Length + 1))).ToList();
            found.Add(new Incoming(Path.GetFileNameWithoutExtension(dlls[0]), files));
            taken.Add(dir.TrimEnd('\\'));
        }
        // A project folder holds the same plugin more than once (bin, obj); the one nearest the top wins.
        return found.GroupBy(f => f.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }

    string Unpack(string zip)
    {
        var to = Path.Combine(_temp, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(to);
        using var archive = ZipFile.OpenRead(zip);
        if (archive.Entries.Sum(e => e.Length) > MaxUnpacked) throw new InvalidDataException("The zip unpacks to more than 1 GB.");
        foreach (var entry in archive.Entries)
        {
            var path = Path.GetFullPath(Path.Combine(to, entry.FullName));
            // A zip can name files outside its own folder ("..\..\"); never write those.
            if (!path.StartsWith(to + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The zip tries to write outside its own folder.");
            if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")) { Directory.CreateDirectory(path); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, true);
        }
        return to;
    }

    /// <summary>Copies over an older copy. Files the new one doesn't bring, such as the player's settings, stay.</summary>
    public static void CopyIn(Incoming plugin, string pluginsFolder)
    {
        var target = Path.Combine(pluginsFolder, plugin.Id);
        foreach (var (from, to) in plugin.Files)
        {
            var path = Path.Combine(target, to);
            if (string.Equals(Path.GetFullPath(from), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(from, path, true);
        }
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_temp)) Directory.Delete(_temp, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
