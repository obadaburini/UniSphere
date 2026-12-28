using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;

namespace UniSphere.Services;

internal static class UploadImageSafety
{
    // Retain the existing phone-photo limits used by Lost & Found and card review.
    internal const int MaxDimension = 12000;
    internal const long MaxPixels = 60_000_000;
    internal const string TooLarge = "This photo is too large to process. Choose an image up to 60 megapixels.";
    internal const string InvalidImage = "This photo could not be decoded. Export a new JPEG or PNG and try again.";
    internal const string Unsupported = "Choose a JPG, PNG, or WebP image up to 5 MB.";

    // Do not register TIFF (including BigTIFF) or other unused decoders.
    private static readonly Configuration Configuration = new(
        new JpegConfigurationModule(), new PngConfigurationModule(), new WebpConfigurationModule());

    internal static DecoderOptions Options(bool skipMetadata, Size? targetSize = null) => new()
    {
        Configuration = Configuration, MaxFrames = 1, SkipMetadata = skipMetadata, TargetSize = targetSize
    };

    internal static async Task<ImageInfo> IdentifyAsync(byte[] bytes, CancellationToken token)
    {
        // Reject classic TIFF and BigTIFF, either byte order, before any ImageSharp call.
        if (bytes.Length >= 4 &&
            ((bytes[0] == 0x49 && bytes[1] == 0x49 && bytes[3] == 0 && bytes[2] is 42 or 43) ||
             (bytes[0] == 0x4d && bytes[1] == 0x4d && bytes[2] == 0 && bytes[3] is 42 or 43)))
            throw new InvalidDataException(Unsupported);
        if (!CampusImageStorage.MatchesSignature(bytes, ".jpg") &&
            !CampusImageStorage.MatchesSignature(bytes, ".png") &&
            !CampusImageStorage.MatchesSignature(bytes, ".webp"))
            throw new InvalidDataException(Unsupported);
        ImageInfo info;
        try
        {
            using var source = new MemoryStream(bytes, writable: false);
            // Identification needs dimensions only, not EXIF/ICC/profile interpretation.
            info = await Image.IdentifyAsync(Options(skipMetadata: true), source, token);

        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException or ArgumentException or InvalidDataException)
        {
            throw new InvalidDataException(InvalidImage);
        }
        if (info.Width <= 0 || info.Height <= 0 ||
            info.Width > MaxDimension || info.Height > MaxDimension ||
            (long)info.Width * info.Height > MaxPixels)
            throw new InvalidDataException(TooLarge);
        return info;
    }
}
