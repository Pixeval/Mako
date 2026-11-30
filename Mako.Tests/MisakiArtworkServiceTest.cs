using System;
using System.Threading;
using System.Threading.Tasks;
using Mako.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Misaki;

namespace Mako.Tests;

[TestClass]
public sealed class MisakiArtworkServiceTest
{
    [TestMethod]
    public async Task MangaResolvesOnlyTheRequestedPageAndPreservesItsSerializedIndex()
    {
        IGetArtworkService service = TestSettings.Client;
        var manga = Illustration.CreateDefault() with
        {
            PageCount = 2,
            Width = 2400,
            Height = 2000,
            MetaPages =
            [
                MetaPage.CreateDefault() with
                {
                    ImageUrls = MangaImageUrls.CreateDefault() with
                    {
                        Original = "https://example.org/0.png"
                    }
                },
                MetaPage.CreateDefault() with
                {
                    ImageUrls = MangaImageUrls.CreateDefault() with
                    {
                        Large = "https://example.org/c/600x1200_90/1.jpg",
                        Original = "https://example.org/1.png"
                    }
                }
            ]
        };
        var page = await service.GetPageAsync(manga, 1);
        var display = (FileSource) page.Display;
        Assert.AreEqual("https://example.org/1.jpg", display.Uri.AbsoluteUri);
        Assert.AreEqual("https://example.org/1.png", ((FileSource) page.Original!).Uri.AbsoluteUri);
        var savedPage = Illustration.Deserialize(manga.GetPage(1).Serialize());
        Assert.AreEqual(1, savedPage.SetIndex);
        Assert.AreEqual(2, savedPage.MetaPages.Count);
        var restoredPage = await service.GetPageAsync(savedPage, 1);
        Assert.AreEqual(display.Uri, ((FileSource) restoredPage.Display).Uri);
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => service.GetPageAsync(manga, 2).AsTask());
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => service.GetPageAsync(manga, 0, new CancellationToken(true)).AsTask());
    }

    [TestMethod]
    public async Task StillPageWithNoOriginalCanDisplayItsPreview()
    {
        var illustration = Illustration.CreateDefault() with
        {
            PageCount = 1,
            Width = 2400,
            Height = 1600,
            ThumbnailUrls = ImageUrls.CreateDefault() with
            {
                Medium = "https://example.org/preview.jpg",
                Large = "https://example.org/preview.jpg"
            },
            MetaSinglePage = new()
            {
                OriginalImageUrl = null
            }
        };
        IGetArtworkService service = TestSettings.Client;
        var page = await service.GetPageAsync(illustration, 0);
        Assert.AreEqual(new Uri("https://example.org/preview.jpg"), ((FileSource) page.Display).Uri);
        Assert.IsNull(page.Original);
        Assert.IsEmpty(page.Previews);
    }

    [TestMethod]
    public async Task CachedUgoiraMetadataRestoresPlaybackFramesAndZipThumbnails()
    {
        var ugoira = Illustration.CreateDefault() with
        {
            Type = IllustrationType.Ugoira,
            PageCount = 1,
            Width = 2400,
            Height = 1200,
            MetaSinglePage = new()
            {
                OriginalImageUrl = "https://example.org/ugoira0.jpg"
            },
            UgoiraMetadata = new()
            {
                ZipUrls = new()
                {
                    Medium = "https://example.org/600x600.zip"
                },
                Frames =
                [
                    new()
                    {
                        File = "0.jpg",
                        Delay = 100
                    },
                    new()
                    {
                        File = "1.jpg",
                        Delay = 200
                    }
                ]
            }
        };
        var restored = Illustration.Deserialize(ugoira.Serialize());
        IGetArtworkService service = TestSettings.Client;
        Assert.AreEqual(1, ((IPagedArtwork) restored).PageCount);
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => service.GetPageAsync(restored, 0, new CancellationToken(true)).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => service.GetPageAsync(restored, 1).AsTask());
        var result = service.GetPageAsync(restored, 0);
        Assert.IsTrue(result.IsCompletedSuccessfully);
        var animation = await result;
        var frames = (FrameSequenceSource) animation.Original!;
        Assert.AreEqual((new Uri("https://example.org/ugoira1.jpg"), 200), frames.Frames[1]);
        var display = (ZipFrameSource) animation.Display;
        Assert.AreEqual(new Uri("https://example.org/1920x1080.zip"), display.Uri);
        Assert.AreEqual(100, display.Delays[0]);
        Assert.AreEqual((1920, 960), (display.Width, display.Height));
        Assert.HasCount(1, animation.Previews);
        var preview = (ZipFrameSource) animation.Previews[0];
        Assert.AreEqual(new Uri("https://example.org/600x600.zip"), preview.Uri);
        Assert.AreEqual((600, 300), (preview.Width, preview.Height));
    }
}
