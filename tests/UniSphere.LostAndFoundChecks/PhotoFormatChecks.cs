using Microsoft.AspNetCore.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using UniSphere.Services.LostAndFound;

internal static class PhotoFormatChecks
{
    public static async Task Run(ILostAndFoundImageStorage storage, Action<bool,string> check)
    {
        using var image = new Image<Rgba32>(160, 100, Color.LightBlue);
        byte[]? jpeg = null;
        foreach (var entry in new (string Extension, string Mime, IImageEncoder Encoder)[] {
            ("jpg", "image/jpeg", new JpegEncoder()), ("png", "image/png", new PngEncoder()), ("webp", "image/webp", new WebpEncoder()) })
        {
            using var encoded = new MemoryStream(); await image.SaveAsync(encoded, entry.Encoder);
            if (entry.Extension == "jpg") jpeg = encoded.ToArray();
            encoded.Position = 0;
            var normalized = await storage.ValidateAsync(new FormFile(encoded, 0, encoded.Length, "Image", "phone." + entry.Extension) { Headers = new HeaderDictionary(), ContentType = entry.Mime }, default);
            using var decoded = Image.Load(normalized.Bytes);
            check(normalized.Extension == ".jpg" && normalized.ContentType == "image/jpeg" && decoded.Width == 160 && decoded.Height == 100, entry.Extension + " fully decodes and normalizes to consistent JPEG");
            check(decoded.Metadata.ExifProfile == null, "Normalized photo does not retain EXIF location metadata");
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
