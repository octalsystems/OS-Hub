using System.Collections.Generic;
using System.Linq;

namespace OS_Hub.Core;

public sealed class Link(string text, string url)
{
    public string Text { get; } = text;
    public string Url { get; } = url;
}

/// <summary>The links along the bottom of the window. One without an address isn't shown.</summary>
public static class Links
{
    /// <summary>OS_Hub's own repo. Fill this in once it is public.</summary>
    const string Repo = "";

    public static IReadOnlyList<Link> All { get; } = new Link[]
    {
        new("OS_Hub on GitHub", Repo),
        new("Space Engineers 2", "https://2.spaceengineersgame.com/"),
        new("Steam page", "https://store.steampowered.com/app/1133870"),
        new("Keen's Prototype Hub", "https://github.com/KeenSoftwareHouse/Se2PrototypeHubandSkill"),
    }.Where(l => l.Url != "").ToList();
}
