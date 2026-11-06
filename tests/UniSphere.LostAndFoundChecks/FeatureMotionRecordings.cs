using System.Text.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Gif;

internal static class FeatureMotionRecordings
{
    public static async Task ExportAsync(string source)
    {
        var root = Path.GetFullPath(source);
        var output = Path.Combine(Directory.GetParent(root)!.FullName, "recordings");
        Directory.CreateDirectory(output);
        foreach (var folder in Directory.GetDirectories(root))
        {
            var paths = Directory.GetFiles(folder, "*.png").Order(StringComparer.Ordinal).ToArray();
            if (paths.Length == 0) continue;
            var timesPath = Path.Combine(folder, "timings.json");
            var times = File.Exists(timesPath) ? JsonSerializer.Deserialize<long[]>(await File.ReadAllTextAsync(timesPath))! : [];
            using var recording = await Image.LoadAsync<Rgba32>(paths[0]);
            recording.Mutate(c => c.Resize(1000, 0));
            recording.Metadata.GetGifMetadata().RepeatCount = 0;
            for (var i = 0; i < paths.Length; i++)
            {
                using var frame = await Image.LoadAsync<Rgba32>(paths[i]);
                frame.Mutate(c => c.Resize(recording.Width, recording.Height));
                var metadata = frame.Frames.RootFrame.Metadata.GetGifMetadata();
                metadata.FrameDelay = times.Length > i + 1 ? Math.Clamp((int)((times[i+1]-times[i])/10), 1, 100) : 20;
                if (i == 0) recording.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = metadata.FrameDelay;
                else recording.Frames.AddFrame(frame.Frames.RootFrame);
            }
            var destination = Path.Combine(output, Path.GetFileName(folder) + ".gif");
            await recording.SaveAsGifAsync(destination);
            Console.WriteLine("Saved captured animation: " + destination);
        }
    }
}
