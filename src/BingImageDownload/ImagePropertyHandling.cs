using NetVips;
using System;

namespace BingImageDownload
{
    internal class ImagePropertyHandling
    {
        internal Image SetImageExifTags(string copyright, string headline, Image image)
        {
            var title = copyright;
            var author = string.Empty;

            if (copyright != null && copyright.Contains("©"))
            {
                var copySymbolPosition = copyright.LastIndexOf("©", StringComparison.Ordinal);
                title = copyright.Substring(0, copySymbolPosition - 1).Trim();
                var endOfCopyright = copyright.LastIndexOf(")", StringComparison.Ordinal) - copySymbolPosition - 1;
                author = endOfCopyright == -1 ? copyright.Substring(copySymbolPosition + 1).Trim() : copyright.Substring(copySymbolPosition + 1, endOfCopyright).Trim();
            }

            return image.Mutate(mutable =>
            {
                if (title != null)
                {
                    mutable.Set(GValue.GStrType, "exif-ifd0-XPTitle", title);
                }

                mutable.Set(GValue.GStrType, "exif-ifd0-XPAuthor", author);
                if (headline != null)
                {
                    mutable.Set(GValue.GStrType, "exif-ifd0-XPComment", headline);
                }

                mutable.Set(GValue.GStrType, "exif-ifd0-XPKeywords", DateTime.Now.ToShortDateString());
            });
        }
    }
}
