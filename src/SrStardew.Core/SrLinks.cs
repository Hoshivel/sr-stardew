using System;
using System.Collections.Generic;

namespace SrStardew.Core;

/// <summary>
/// Metadata entry describing an official outbound link shown in the mod's About tab.
/// </summary>
public sealed record SrLinkEntry(string Key, string LabelKey, string Url);

/// <summary>
/// Immutable allowlist of official HTTPS destinations for Hoshivel/sr-stardew.
/// Every external browser launch must pass <see cref="IsAllowedUrl"/> before invoking OS handlers.
/// </summary>
public static class SrLinks
{
    public const string DemoUrl = "https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=mod_about";
    public const string WebsiteUrl = "https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=mod_about";
    public const string SrMcUrl = "https://github.com/Hoshivel/sr-mc";
    public const string SrMiniUrl = "https://github.com/Hoshivel/sr-mini";
    public const string SrWallpaperUrl = "https://github.com/Hoshivel/sr-wallpaper";
    public const string RepoUrl = "https://github.com/Hoshivel/sr-stardew";
    public const string IssuesUrl = "https://github.com/Hoshivel/sr-stardew/issues";

    private static readonly SrLinkEntry[] OrderedLinks =
    {
        new("website", "about.link.website", WebsiteUrl),
        new("demo", "about.link.demo", DemoUrl),
        new("sr_mc", "about.link.sr_mc", SrMcUrl),
        new("sr_mini", "about.link.sr_mini", SrMiniUrl),
        new("sr_wallpaper", "about.link.sr_wallpaper", SrWallpaperUrl),
        new("repo", "about.link.repo", RepoUrl),
        new("issues", "about.link.issues", IssuesUrl),
    };

    private static readonly HashSet<string> Allowlist = new(StringComparer.Ordinal)
    {
        DemoUrl,
        WebsiteUrl,
        SrMcUrl,
        SrMiniUrl,
        SrWallpaperUrl,
        RepoUrl,
        IssuesUrl,
    };

    private static readonly IReadOnlyList<SrLinkEntry> ReadOnlyLinks = Array.AsReadOnly(OrderedLinks);

    /// <summary>
    /// Returns the ordered read-only collection of official links for UI rendering.
    /// </summary>
    public static IReadOnlyList<SrLinkEntry> GetAllLinks() => ReadOnlyLinks;

    /// <summary>
    /// Strictly validates whether <paramref name="url"/> is an exact match against the official HTTPS allowlist.
    /// Rejects whitespace, control characters, fragments, userinfo, non-HTTPS schemes, non-default ports, and lookalikes.
    /// </summary>
    public static bool IsAllowedUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return false;
        }

        for (int i = 0; i < url.Length; i++)
        {
            char c = url[i];
            if (char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\' || c == '#')
            {
                return false;
            }
        }

        if (!Allowlist.Contains(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        if (!uri.IsDefaultPort)
        {
            return false;
        }

        return true;
    }
}
