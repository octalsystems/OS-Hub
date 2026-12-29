using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace OS_Hub.Core;

/// <summary>Reads JSON objects as dictionaries. A missing or damaged file reads as empty.</summary>
public static class Json
{
    public static Dictionary<string, object> Read(string path)
    {
        try
        {
            if (File.Exists(path) && new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) is Dictionary<string, object> map)
                return new Dictionary<string, object>(map, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException) { }
        return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public static string Write(object value) => new JavaScriptSerializer().Serialize(value);

    public static string Text(this IDictionary<string, object> map, string key) =>
        map.TryGetValue(key, out var v) && v is string s ? s.Trim() : "";

    public static IEnumerable<IDictionary<string, object>> Items(this IDictionary<string, object> map, string key) =>
        map.TryGetValue(key, out var v) && v is object[] list ? list.OfType<IDictionary<string, object>>() : [];
}
