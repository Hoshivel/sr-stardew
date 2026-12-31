using System;
using System.Collections.Generic;
using SrStardew.Core;
using Xunit;

namespace SrStardew.Core.Tests;

public sealed class SrLinksTests
{
    [Fact]
    public void AllOfficialLinks_MatchExpectedUtmAndReturnCanonicalConstants()
    {
        Assert.Equal("https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=mod_about", SrLinks.DemoUrl);
        Assert.Equal("https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=mod_about", SrLinks.WebsiteUrl);
        Assert.Equal("https://hoshivel.com/?utm_source=sr_stardew&utm_medium=mod_about", SrLinks.HoshivelUrl);
        Assert.Equal("https://github.com/Hoshivel/sr-mc", SrLinks.SrMcUrl);
        Assert.Equal("https://github.com/Hoshivel/sr-mini", SrLinks.SrMiniUrl);
        Assert.Equal("https://github.com/Hoshivel/sr-wallpaper", SrLinks.SrWallpaperUrl);
        Assert.Equal("https://github.com/Hoshivel/sr-stardew", SrLinks.RepoUrl);
        Assert.Equal("https://github.com/Hoshivel/sr-stardew/issues", SrLinks.IssuesUrl);

        IReadOnlyList<SrLinkEntry> links = SrLinks.GetAllLinks();
        Assert.Equal(8, links.Count);
        foreach (SrLinkEntry entry in links)
        {
            Assert.True(SrLinks.IsAllowedUrl(entry.Url), $"Official link rejected: {entry.Url}");
            Assert.True(SrLinks.TryGetCanonicalUrl(entry.Url, out string canonical));
            Assert.Equal(entry.Url, canonical);
            Assert.False(string.IsNullOrWhiteSpace(entry.Key));
            Assert.False(string.IsNullOrWhiteSpace(entry.LabelKey));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" " + SrLinks.RepoUrl)]
    [InlineData(SrLinks.RepoUrl + " ")]
    [InlineData(SrLinks.RepoUrl + "\n")]
    [InlineData("http://github.com/Hoshivel/sr-stardew")]
    [InlineData("https://github.com/Hoshivel/sr-stardew#readme")]
    [InlineData("https://github.com/Hoshivel/sr-stardew?ref=evil")]
    [InlineData("https://user:pass@github.com/Hoshivel/sr-stardew")]
    [InlineData("https://github.com:443/Hoshivel/sr-stardew")]
    [InlineData("https://github.com.evil.example/Hoshivel/sr-stardew")]
    [InlineData("https://sr.hoshivel.com/?utm_source=other&utm_medium=mod_about")]
    [InlineData("https://demo.sr.hoshivel.com/")]
    [InlineData("https://hoshivel.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://github.com\\Hoshivel\\sr-stardew")]
    public void UntrustedOrMutatedUrls_AreRejected(string? candidate)
    {
        Assert.False(SrLinks.IsAllowedUrl(candidate));
        Assert.False(SrLinks.TryGetCanonicalUrl(candidate, out string canonical));
        Assert.Equal(string.Empty, canonical);
    }

    [Fact]
    public void GetAllLinks_ReturnsReadOnlyWrapperThatCannotBeCastToMutableArray()
    {
        IReadOnlyList<SrLinkEntry> links = SrLinks.GetAllLinks();
        Assert.False(links is SrLinkEntry[]);
        Assert.True(links is IList<SrLinkEntry> { IsReadOnly: true });
        Assert.Throws<NotSupportedException>(() =>
        {
            var list = (IList<SrLinkEntry>)links;
            list[0] = new SrLinkEntry("bad", "bad", "https://example.invalid");
        });
    }
}
