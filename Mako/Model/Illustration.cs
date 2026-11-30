// Copyright (c) Mako.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Mako.Utilities;
using Misaki;

namespace Mako.Model;

// ReSharper disable UnusedAutoPropertyAccessor.Global
[Factory]
public partial record Illustration : WorkBase, IWorkEntry, IPagedArtwork
{
    [JsonPropertyName("type")]
    public required IllustrationType Type { get; set; }

    [JsonPropertyName("tools")]
    public required IReadOnlyList<string> Tools { get; set; } = [];

    [JsonPropertyName("page_count")]
    public required int PageCount { get; set; }

    [JsonPropertyName("width")]
    public required int Width { get; set; }

    [JsonPropertyName("height")]
    public required int Height { get; set; }

    [JsonPropertyName("sanity_level")]
    public required int SanityLevel { get; set; }

    [JsonPropertyName("meta_single_page")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public required MetaSinglePage MetaSinglePage { get; set; }

    [JsonPropertyName("meta_pages")]
    public required IReadOnlyList<MetaPage> MetaPages { get; set; } = [];

    [JsonPropertyName("illust_ai_type")]
    public required AiType AiType { get; set; }

    [JsonPropertyName("illust_book_style")]
    public required int IllustrationBookStyle { get; set; }

    /// <remarks>
    /// ["restricted_mode"]
    /// </remarks>
    [JsonPropertyName("restriction_attributes")]
    public IReadOnlyList<string>? RestrictionAttributes { get; set; }

    // ReSharper disable once NonReadonlyMemberInGetHashCode
    public override int GetHashCode() => Id.GetHashCode();

    public virtual bool Equals(Illustration? other) => other?.Id == Id;

    #region 额外属性

    [JsonInclude]
    public UgoiraMetadata? UgoiraMetadata { get; internal set; }

    [JsonInclude]
    public int SetIndex { get; internal set; } = -1;

    #endregion

    #region 帮助类成员

    [JsonIgnore]
    public string? OriginalSingleUrl => MetaSinglePage.OriginalImageUrl;

    [MemberNotNullWhen(true, nameof(OriginalSingleUrl))]
    [JsonIgnore]
    public bool IsPicGif => Type is IllustrationType.Ugoira;

    [MemberNotNullWhen(false, nameof(OriginalSingleUrl))]
    [JsonIgnore]
    public bool IsPicSet => PageCount > 1 || SetIndex > -1;

    #endregion

    #region Misaki成员及其相关帮助类成员

    [field: AllowNull, MaybeNull]
    [JsonIgnore]
    public Uri WebsiteUri => field ??= new($"https://www.pixiv.net/artworks/{Id}");

    [field: AllowNull, MaybeNull]
    [JsonIgnore]
    public Uri AppUri => field ??= new($"pixeval://illust/{Id}");

    [JsonIgnore]
    IReadOnlyList<IUser> IArtworkInfo.Authors => [User];

    [JsonIgnore]
    IReadOnlyList<IUser> IArtworkInfo.Uploaders => [];

    [JsonIgnore]
    SafeRating IArtworkInfo.SafeRating => XRestrict switch
    {
        XRestrict.R18 => SafeRating.Explicit,
        XRestrict.R18G => SafeRating.Guro,
        XRestrict.Ordinary => SanityLevel switch
        {
            6 => SafeRating.Questionable,
            4 or 2 when RestrictionAttributes is not null => SafeRating.Sensitive,
            2 => SafeRating.General,
            _ => SafeRating.NotSpecified
        },
        _ => SafeRating.NotSpecified
    };

    [JsonIgnore]
    ILookup<ITagCategory, ITag> IArtworkInfo.Tags => Tags.ToLookup(_ => ITagCategory.Empty, ITag (t) => t);

    [JsonIgnore]
    IReadOnlyCollection<FileSource> IArtworkInfo.Thumbnails =>
    [
        new FileSource(GetImageSize(ThumbnailSize.C540X540Q70), new Uri(ThumbnailUrls.Medium)),
        new FileSource(GetImageSize(ThumbnailSize.C600X1200Q90), new Uri(ThumbnailUrls.Large)),
        new FileSource(GetImageSize(ThumbnailSize.C), new Uri(ThumbnailUrls.NotCropped)),
    ];

    private IImageSize GetImageSize(ThumbnailSize value)
    {
        var fieldInfo = typeof(ThumbnailSize).GetField(value.ToString());
        if (fieldInfo?.GetCustomAttribute<SizeAttribute>() is not
            { Width: var width, Height: var height })
            throw new NotSupportedException(value.ToString());
        return IImageSize.Uniform(this, width, height);
    }

    [JsonIgnore]
    IReadOnlyDictionary<string, object> IArtworkInfo.AdditionalInfo => new Dictionary<string, object>();

    /// <summary>
    /// TODO: 也许可以给图集里的一页单独一个枚举？
    /// </summary>
    [JsonIgnore]
    public ImageType ImageType => IsPicGif
        ? ImageType.SingleAnimatedImage
        : IsPicSet ? ImageType.ImageSet : ImageType.SingleImage;

    int IPagedArtwork.PageCount => IsPicGif ? 1 : PageCount;

    [JsonIgnore]
    public bool IsAiGenerated => AiType is AiType.AiGenerated;

    /// <summary>
    /// Gets the zero-based page from the metadata already returned by Pixiv.
    /// </summary>
    public Illustration GetPage(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        var pageCount = ((IPagedArtwork) this).PageCount;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, pageCount);
        if (pageCount is 1 || pageIndex == SetIndex)
            return this;
        var urls = MetaPages[pageIndex].ImageUrls;
        return this with
        {
            MetaSinglePage = new MetaSinglePage
            {
                OriginalImageUrl = urls.Original
            },
            ThumbnailUrls = urls,
            SetIndex = pageIndex
        };
    }

    internal ArtworkPage CreateAnimationPage(UgoiraMetadata metadata)
    {
        var display = new ZipFrameSource(
            IImageSize.Uniform(this, 1920, 1080),
            new Uri(metadata.LargeUrl),
            metadata.Delays);
        var original = OriginalSingleUrl is { } url
            ? new FrameSequenceSource(this, metadata.GetUgoiraOriginalUrlsAndMsDelays(url))
            : null;
        return new ArtworkPage(display, original)
        {
            Previews = metadata.MediumUrl == metadata.LargeUrl
                ? []
                :
                [
                    new ZipFrameSource(
                        IImageSize.Uniform(this, 600),
                        new Uri(metadata.MediumUrl),
                        metadata.Delays)
                ]
        };
    }

    public async Task<UgoiraMetadata> LoadUgoiraMetadataAsync(MakoClient client, CancellationToken token = default)
    {
        if (!IsPicGif)
            throw new InvalidOperationException("Not Ugoira");
        return UgoiraMetadata ??= await client.GetUgoiraMetadataAsync(Id, token).ConfigureAwait(false);
    }

    public string Serialize() => JsonSerializer.Serialize(this, MakoJsonSerializerContext.Default.Illustration);

    public static Illustration Deserialize(string data) => JsonSerializer.Deserialize(data, MakoJsonSerializerContext.Default.Illustration)!;

    [JsonIgnore]
    public string SerializeKey => typeof(Illustration).FullName!;

    #endregion

    [AttributeUsage(AttributeTargets.Field)]
    private sealed class SizeAttribute(int width, int height) : Attribute
    {
        public int Width { get; } = width;

        public int Height { get; } = height;
    }

    public enum ThumbnailSize
    {
        /// <summary>
        /// (official square_medium) standard square
        /// </summary>
        [JsonStringEnumMemberName("c/360x360_70/")]
        [Size(360, 360)]
        C360X360Q70,

        /// <summary>
        /// (official medium) standard square
        /// </summary>
        [JsonStringEnumMemberName("c/540x540_70/")]
        [Size(540, 540)]
        C540X540Q70,

        /// <summary>
        /// (official large) standard
        /// </summary>
        [JsonStringEnumMemberName("c/600x1200_90/")]
        [Size(600, 1200)]
        C600X1200Q90,

        /// <summary>
        /// standard square
        /// </summary>
        [JsonStringEnumMemberName("c/100x100/")]
        [Size(100, 100)]
        C100X100,

        /// <summary>
        /// standard square
        /// </summary>
        [JsonStringEnumMemberName("c/128x128/")]
        [Size(128, 128)]
        C128X128,

        /// <summary>
        /// standard square
        /// </summary>
        [JsonStringEnumMemberName("c/150x150/")]
        [Size(150, 150)]
        C150X150,

        /// <summary>
        /// standard square
        /// </summary>
        [JsonStringEnumMemberName("c/240x240/")]
        [Size(240, 240)]
        C240X240,

        /// <summary>
        /// standard
        /// </summary>
        [JsonStringEnumMemberName("c/240x480/")]
        [Size(240, 480)]
        C240X480,

        /// <summary>
        /// square
        /// </summary>
        [JsonStringEnumMemberName("c/250x250_80_a2/")]
        [Size(250, 250)]
        C250X250Q80A2,

        /// <summary>
        /// standard square
        /// </summary>
        [JsonStringEnumMemberName("c/260x260_80/")]
        [Size(260, 260)]
        C260X260Q80,

        /// <summary>
        /// square
        /// </summary>
        [JsonStringEnumMemberName("c/288x288_80_a2/")]
        [Size(288, 288)]
        C288X288Q80A2,

        /// <summary>
        /// standard
        /// </summary>
        [JsonStringEnumMemberName("c/400x250_80/")]
        [Size(400, 250)]
        C400X250Q80,

        /// <summary>
        /// standard
        /// </summary>
        [JsonStringEnumMemberName("c/600x600/")]
        [Size(600, 600)]
        C600X600,

        /// <summary>
        /// standard
        /// </summary>
        [JsonStringEnumMemberName("c/768x1200_80/")]
        [Size(768, 1200)]
        C768X1200Q80,

        /// <summary>
        /// standard square (1200x1200)
        /// </summary>
        [JsonStringEnumMemberName("")]
        [Size(1200, 1200)]
        C

        /*
        /// <summary>
        /// crop
        /// </summary>
        [JsonStringEnumMemberName("c/300x200_a2/")]
        [Size(300, 200)]
        C300X200A2,

        /// <summary>
        /// standard square webp
        /// </summary>
        [JsonStringEnumMemberName("c/360x360_10_webp/")]
        [Size(360, 360)]
        C360X360Q10Webp,

        /// <summary>
        /// standard square webp
        /// </summary>
        [JsonStringEnumMemberName("c/540x540_10_webp/")]
        [Size(540, 540)]
        C540X540Q10Webp,

        /// <summary>
        /// standard webp (square gives 600x600)
        /// </summary>
        [JsonStringEnumMemberName("c/600x1200_90_webp/")]
        [Size(600, 600)]
        C600X1200Q90Webp,

        /// <summary>
        /// crop webp
        /// </summary>
        [JsonStringEnumMemberName("c/1080x600_10_a2_u1_webp/")]
        [Size(1080, 600)]
        C1080X600Q10A2U1Webp
        */
    }
}

[Factory]
public partial record MetaSinglePage
{
    /// <summary>
    /// 单图或多图时的原图链接
    /// </summary>
    [JsonPropertyName("original_image_url")]
    public string? OriginalImageUrl { get; set; } = DefaultImageUrls.ImageNotAvailable;
}

[Factory]
public partial record MangaImageUrls : ImageUrls
{
    /// <summary>
    /// 多图时的原图链接
    /// </summary>
    [JsonPropertyName("original")]
    public required string Original { get; set; } = DefaultImageUrls.ImageNotAvailable;
}

[Factory]
public partial record MetaPage
{
    [JsonPropertyName("image_urls")]
    public required MangaImageUrls ImageUrls { get; set; }

    [JsonIgnore]
    public string SquareMediumUrl => ImageUrls.SquareMedium;

    [JsonIgnore]
    public string MediumUrl => ImageUrls.Medium;

    [JsonIgnore]
    public string LargeUrl => ImageUrls.Large;

    /// <inheritdoc cref="MangaImageUrls.Original"/>
    [JsonIgnore]
    public string OriginalUrl => ImageUrls.Original;
}
