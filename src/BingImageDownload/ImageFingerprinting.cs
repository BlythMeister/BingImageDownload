using NetVips;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BingImageDownload
{
    internal class ImageFingerprinting
    {
        private readonly ConsoleWriter consoleWriter;
        private readonly Serializer serializer;
        private readonly Paths paths;
        private readonly List<ImageFingerprint> imageFingerprints;
        private readonly string fingerprintBinFile;

        internal ImageFingerprinting(ConsoleWriter consoleWriter, Paths paths, Serializer serializer)
        {
            this.consoleWriter = consoleWriter;
            this.serializer = serializer;
            this.paths = paths;
            fingerprintBinFile = Path.Combine(paths.AppData, "imageFingerprints.vips.bin");
            imageFingerprints = serializer.Deserialize<List<ImageFingerprint>>(fingerprintBinFile);

            consoleWriter.WriteLine($"Have loaded {imageFingerprints.Count} previous fingerprints");

            RemoveInvalidFingerprintsEntries();

            consoleWriter.WriteLine($"Have {imageFingerprints.Count} previous fingerprints after removing invalid");

            FingerprintExistingImages();

            consoleWriter.WriteLine($"Have {imageFingerprints.Count} previous fingerprints after adding missing");

            RemoveInvalidFingerprintsEntries();

            consoleWriter.WriteLine($"Have {imageFingerprints.Count} previous fingerprints after removing invalid (again)");

            SaveFingerprintBin();
        }

        internal bool HaveIdenticalImageInFingerprints(string tempFilename)
        {
            var tempFileFingerprint = GetImageFingerprint(tempFilename);
            return imageFingerprints.Any(fingerprint => fingerprint.Equal(tempFileFingerprint));
        }

        internal bool HaveFileNameInFingerprints(string filePath)
        {
            var fileName = Path.GetFileName(filePath);
            return imageFingerprints.Any(x => x.FileName.Equals(fileName, StringComparison.InvariantCultureIgnoreCase));
        }

        internal void AddFingerprint(string filePath, bool saveFingerprints = true)
        {
            if (HaveFileNameInFingerprints(filePath))
            {
                return;
            }

            imageFingerprints.Add(GetImageFingerprint(filePath));

            if (saveFingerprints)
            {
                SaveFingerprintBin();
            }
        }

        private void SaveFingerprintBin()
        {
            serializer.Serialize(imageFingerprints, fingerprintBinFile);
        }

        private void RemoveInvalidFingerprintsEntries()
        {
            imageFingerprints.RemoveAll(x => x.IsInvalid(paths));
        }

        private void FingerprintExistingImages(int retryCount = 0)
        {
            consoleWriter.WriteLine(retryCount > 0 ? $"Fingerprinting missing images (attempt: {retryCount + 1})" : "Fingerprinting missing images");

            try
            {
                var files = Directory.GetFiles(paths.SavePath, "*.jpg").Concat(Directory.GetFiles(paths.ArchivePath, "*.jpg")).Where(x => !HaveFileNameInFingerprints(x)).ToList();
                for (var i = 0; i < files.Count; i++)
                {
                    var file = files[i];
                    consoleWriter.WriteLine($"Fingerprinting file: {file} ({i + 1}/{files.Count})");
                    AddFingerprint(file, false);
                }
            }
            catch (Exception) when (retryCount < 3)
            {
                consoleWriter.WriteLine("Error...Starting over");
                FingerprintExistingImages(retryCount + 1);
            }
        }

        private ImageFingerprint GetImageFingerprint(string filePath)
        {
            var rgb = new List<ImageFingerprint.RgbPixelData>();
            var fileName = Path.GetFileName(filePath);

            using (var stream = File.OpenRead(filePath))
            using (var image = Image.JpegloadStream(stream))
            {
                var scaleWidth = 100;
                var scale = (double)scaleWidth / image.Width;
                using var resized = image.Resize(scale);
                using var grayscale = resized.Colourspace(Enums.Interpretation.Bw);
                var pixels = grayscale.WriteToMemory<byte>();

                for (var x = 0; x < grayscale.Width; x++)
                {
                    for (var y = 0; y < grayscale.Height; y++)
                    {
                        rgb.Add(new ImageFingerprint.RgbPixelData(x, y, pixels[y * grayscale.Width + x] * 3));
                    }
                }
            }

            return new ImageFingerprint(fileName, rgb);
        }
    }
}
