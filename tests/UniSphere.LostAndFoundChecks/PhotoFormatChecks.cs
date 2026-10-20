using Microsoft.AspNetCore.Http;
using UniSphere.Services;
using System.Buffers.Binary;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using UniSphere.Services.LostAndFound;

internal static class PhotoFormatChecks
{
    public static async Task Run(ILostAndFoundImageStorage storage, ICampusImageStorage campus, Action<bool,string> check)
    {
        using var image = new Image<Rgba32>(160, 100, Color.LightBlue);
        byte[]? jpeg = null, png = null;
        foreach (var entry in new (string Extension, string Mime, IImageEncoder Encoder)[] {
            ("jpg", "image/jpeg", new JpegEncoder()), ("jpeg", "image/jpeg", new JpegEncoder()),
            ("png", "image/png", new PngEncoder()), ("webp", "image/webp", new WebpEncoder()) })
        {
            using var encoded = new MemoryStream(); await image.SaveAsync(encoded, entry.Encoder);
            if (entry.Extension == "jpg") jpeg = encoded.ToArray();
            if (entry.Extension == "png") png = encoded.ToArray();
            encoded.Position = 0;
            var normalized = await storage.ValidateAsync(new FormFile(encoded, 0, encoded.Length, "Image", "phone." + entry.Extension) { Headers = new HeaderDictionary(), ContentType = entry.Mime }, default);
            encoded.Position = 0;
            var campusPath = await campus.SaveAsync(new FormFile(encoded, 0, encoded.Length, "Image", "campus." + entry.Extension));
            check(campusPath.EndsWith("." + entry.Extension), entry.Extension + " normal Campus image upload succeeds");
            campus.DeleteNewUpload(campusPath);
            using var decoded = Image.Load(normalized.Bytes);
            check(normalized.Extension == ".jpg" && normalized.ContentType == "image/jpeg" && decoded.Width == 160 && decoded.Height == 100, entry.Extension + " fully decodes and normalizes to consistent JPEG");
            check(decoded.Metadata.ExifProfile == null, "Normalized photo does not retain EXIF location metadata");
            if (entry.Extension == "jpg")
            {
                var path = await storage.SaveAsync(normalized, isPrivate: false, default);
                var saved = await storage.ReadAsync(path, default);
                check(path.StartsWith("blob/items/", StringComparison.Ordinal) && saved?.SequenceEqual(normalized.Bytes) == true,
                    "Normal Lost & Found JPEG upload saves and reads back the normalized image");
                await storage.DeleteAsync(path);
            }
        }
        async Task Reject(byte[] data, string extension, string mime, string label, bool dimensions = false)
        {
            using var input = new MemoryStream(data);
            var file = new FormFile(input, 0, input.Length, "Image", "bad." + extension) { Headers = new HeaderDictionary(), ContentType = mime };
            try { await storage.ValidateAsync(file, default); check(false, label); }
            catch (InvalidDataException ex)
            {
                check(dimensions ? ex.Message == "This photo is too large to process. Choose an image up to 60 megapixels."
                    : !ex.Message.Contains("Exception") && !ex.Message.Contains("SixLabors"), label + " returns normal validation error");
            }
            input.Position = 0;
            try { await campus.SaveAsync(file); check(false, "Campus " + label); }
            catch (CampusImageException ex)
            {
                check(dimensions ? ex.Message.Contains("60 megapixels") : !ex.Message.Contains("Exception"),
                    "Campus " + label + " returns normal validation error");
            }
        }
        // Tiny malicious headers: never allocate the advertised pixel buffers in the test.
        foreach (var (width, height) in new[] { (12001, 1), (1, 12001), (8000, 8000) })
        {
            var large = png!.ToArray();
            BinaryPrimitives.WriteUInt32BigEndian(large.AsSpan(16), (uint)width);
            BinaryPrimitives.WriteUInt32BigEndian(large.AsSpan(20), (uint)height);
            uint crc = uint.MaxValue;
            foreach (var value in large.AsSpan(12, 17).ToArray())
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
            }
            BinaryPrimitives.WriteUInt32BigEndian(large.AsSpan(29), ~crc);
            await Reject(large, "png", "image/png", $"Oversized {width}x{height} header", dimensions: true);
        }
        foreach (var header in new byte[][] {
            [0x49,0x49,42,0,8,0,0,0,0,0,0,0], [0x4d,0x4d,0,42,0,0,0,8,0,0,0,0],
            [0x49,0x49,43,0,8,0,0,0,16,0,0,0,0,0,0,0], [0x4d,0x4d,0,43,0,8,0,0,0,0,0,0,0,0,0,16] })
        {
            await Reject(header, "jpg", "image/jpeg", "Disguised TIFF/BigTIFF");
            await Reject(header, "tif", "image/tiff", "TIFF extension");
            await Reject(header, "tiff", "image/tiff", "TIFF extension");
        }
        // Keep EXIF orientation while avoiding optional profile work during identification.
        image.Metadata.ExifProfile = new ExifProfile();
        image.Metadata.ExifProfile.SetValue(ExifTag.Orientation, (ushort)6);
        using (var oriented = new MemoryStream())
        {
            await image.SaveAsJpegAsync(oriented);
            oriented.Position = 0;
            var result = await storage.ValidateAsync(new FormFile(oriented, 0, oriented.Length, "Image", "rotated.jpg")
                { Headers = new HeaderDictionary(), ContentType = "image/jpeg" }, default);
            using var decoded = Image.Load(result.Bytes);
            check(decoded.Width == 100 && decoded.Height == 160 && decoded.Metadata.ExifProfile == null &&
                decoded.Metadata.IccProfile == null, "Auto-orientation and normalized JPEG metadata stripping are preserved");
        }
        // A mobile picker may append data after JPEG EOI or keep an HEIC filename after conversion.
        using var trailing = new MemoryStream(jpeg!.Concat(new byte[] { 0, 0, 0 }).ToArray());
        check((await storage.ValidateAsync(new FormFile(trailing, 0, trailing.Length, "Image", "phone.heic") { Headers = new HeaderDictionary(), ContentType = "image/jpeg" }, default)).Extension == ".jpg", "Actual JPEG with mobile filename/trailing bytes is decoded correctly");
        foreach (var bad in new[] { (System.Text.Encoding.ASCII.GetBytes("<svg></svg>"), "jpg", "image/jpeg"), (new byte[] { 255,216,255,0,0,255,217 }, "jpg", "image/jpeg") })
        {
            using var bytes = new MemoryStream(bad.Item1); var rejected = false;
            try { await storage.ValidateAsync(new FormFile(bytes,0,bytes.Length,"Image","bad."+bad.Item2) { Headers=new HeaderDictionary(),ContentType=bad.Item3 },default); }
            catch(InvalidDataException) {rejected=true;}
            check(rejected,"Forged signature or undecodable content is rejected");
        }
        using var heic = new MemoryStream(new byte[] {0,0,0,24,102,116,121,112,104,101,105,99,0,0,0,0,109,105,102,49});
        try { await storage.ValidateAsync(new FormFile(heic,0,heic.Length,"Image","phone.heic") { Headers = new HeaderDictionary(), ContentType = "image/heic" },default);check(false,"HEIC requires decoder"); }
        catch(InvalidDataException ex) {check(ex.Message.Contains("Export it as JPEG"),"Unsupported HEIC has actionable conversion guidance");}
    }
}
