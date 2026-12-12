// Copyright (c) Mako.Tests.
// Licensed under the GPL-3.0 License.

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mako.Tests;

[TestClass]
[TestCategory("Integration")]
[MemberCondition(typeof(TestSettings), nameof(TestSettings.HasRefreshToken))]
public sealed class AppEndPointTest
{
    [TestMethod]
    [DataRow(144968140L)]
    public async Task TestGetIllustrationAsync(long id)
    {
        var result = await TestSettings.Client.GetIllustrationFromIdAsync(id);
        Assert.AreEqual(id, result.Id);
    }

    [TestMethod]
    [DataRow(21793115L)]
    public async Task TestGetNovelAndContentAsync(long id)
    {
        var novel = await TestSettings.Client.GetNovelFromIdAsync(id);
        var content = await TestSettings.Client.GetNovelContentAsync(id);

        Assert.AreEqual(id, novel.Id);
        Assert.AreEqual(novel.Id, content.Id);
    }

    [TestMethod]
    [DataRow(142475530L)]
    public async Task TestGetUgoiraMetadataAsync(long id)
    {
        var result = await TestSettings.Client.GetUgoiraMetadataAsync(id);
        Assert.IsNotEmpty(result.Frames);
    }

    [TestMethod]
    public async Task TestGetSearchOptionsAsync()
    {
        var result = await TestSettings.Client.GetSearchOptionsAsync();
        Assert.IsNotEmpty(result.IllustrationOptions.BookmarkRanges);
    }
}
