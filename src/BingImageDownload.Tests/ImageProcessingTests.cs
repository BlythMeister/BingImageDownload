using System.Reflection;
using NetVips;
using Newtonsoft.Json;

namespace BingImageDownload.Tests;

public class ImageProcessingTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "BingImageDownload.Tests", Guid.NewGuid().ToString());
    private readonly Paths paths;
    private readonly ConsoleWriter writer;

    public ImageProcessingTests()
    {
        paths = new Paths(root);
        writer = new ConsoleWriter(paths);
    }

    [Theory]
    [InlineData(32, 24)]
    [InlineData(320, 180)]
    public void RebuildsLegacyCacheAndRecognizesMatchingImages(int width, int height)
    {
        var imagePath = Path.Combine(paths.SavePath, "existing.jpg");
        using (var black = Image.Black(width, height))
        using (var color = black.NewFromImage(new double[] { 70, 120, 200 }))
        {
            color.Jpegsave(imagePath);
        }

        var oldCache = Path.Combine(paths.AppData, "imageFingerprints.bin");
        File.WriteAllText(oldCache, "[]");

        var fingerprints = new ImageFingerprinting(writer, paths, new Serializer(writer));

        Assert.True(fingerprints.HaveIdenticalImageInFingerprints(imagePath));
        Assert.True(fingerprints.HaveFileNameInFingerprints(imagePath));
        Assert.Equal("[]", File.ReadAllText(oldCache));
        var newCache = Path.Combine(paths.AppData, "imageFingerprints.vips.bin");
        var cached = JsonConvert.DeserializeObject<List<ImageFingerprint>>(File.ReadAllText(newCache));
        Assert.Single(cached!);
        Assert.Equal("existing.jpg", cached![0].FileName);
        File.Delete(imagePath);
        Assert.False(File.Exists(imagePath));
    }

    [Fact]
    public void TaggedImageMatchesOriginalButNotDifferentImage()
    {
        var source = Path.Combine(root, "source.jpg");
        var other = Path.Combine(root, "other.jpg");
        var saved = Path.Combine(paths.SavePath, "saved.jpg");
        using (var black = Image.Black(160, 90))
        using (var first = black.NewFromImage(new double[] { 70, 120, 200 }))
        using (var second = black.NewFromImage(new double[] { 220, 220, 220 }))
        {
            first.Jpegsave(source);
            second.Jpegsave(other);
        }

        using (var stream = File.OpenRead(source))
        using (var image = Image.JpegloadStream(stream))
        using (var tagged = new ImagePropertyHandling().SetImageExifTags("Title", "Headline", image))
        {
            tagged.Jpegsave(saved);
        }

        var fingerprints = new ImageFingerprinting(writer, paths, new Serializer(writer));
        Assert.True(fingerprints.HaveIdenticalImageInFingerprints(source));
        Assert.False(fingerprints.HaveIdenticalImageInFingerprints(other));
        File.Delete(source);
        Assert.False(File.Exists(source));
    }

    [Fact]
    public void WritesWindowsExifFields()
    {
        var file = Path.Combine(root, "tagged.jpg");
        using (var black = Image.Black(120, 90))
        using (var color = black.NewFromImage(new double[] { 70, 120, 200 }))
        using (var image = new ImagePropertyHandling().SetImageExifTags("A title (© A creator)", "A headline", color))
        {
            image.Jpegsave(file);
        }

        using (var stream = File.OpenRead(file))
        using (var saved = Image.JpegloadStream(stream))
        {
            Assert.StartsWith("A title", (string)saved.Get("exif-ifd0-XPTitle"));
            Assert.StartsWith("A creator", (string)saved.Get("exif-ifd0-XPAuthor"));
            Assert.StartsWith("A headline", (string)saved.Get("exif-ifd0-XPComment"));
            Assert.StartsWith(DateTime.Now.ToShortDateString(), (string)saved.Get("exif-ifd0-XPKeywords"));
        }
    }

    [Fact]
    public void RejectsNonJpegInput()
    {
        var file = Path.Combine(root, "not-a-jpeg.jpg");
        File.WriteAllBytes(file, new byte[] { 0x49, 0x49, 0x2b, 0, 8, 0, 0, 0 });
        var fingerprints = new ImageFingerprinting(writer, paths, new Serializer(writer));

        Assert.Throws<VipsException>(() => fingerprints.HaveIdenticalImageInFingerprints(file));
    }

    public void Dispose()
    {
        var field = typeof(ConsoleWriter).GetField("logWriter", BindingFlags.Instance | BindingFlags.NonPublic);
        ((IDisposable)field!.GetValue(writer)!).Dispose();
        Directory.Delete(root, true);
    }
}
