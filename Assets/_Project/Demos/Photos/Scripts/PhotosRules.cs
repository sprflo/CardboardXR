using System;

namespace CardboardXR.Demos.Photos
{
    // The parts of the Photos wall that can be checked without a phone: how a list is cut into pages,
    // which indexes are on a page, and which files in the app's folder are pictures. Logs nothing;
    // PhotosDemo does that.
    public static class PhotosRules
    {
        public const int k_PageSize = 12;
        // The Albums tab uses a vertical list; the same paging rules apply with a smaller page.
        public const int k_AlbumPageSize = 5;
        public const int k_ThumbnailPixels = 512;
        public const int k_FullImagePixels = 2048;
        // Under Application.persistentDataPath; the native importer writes pictures here too.
        public const string k_FilesFolderName = "Photos";

        // At least one page, even for an empty list, so the page label always reads "1 of 1".
        public static int PageCount(int itemCount, int pageSize = k_PageSize)
        {
            if (pageSize <= 0)
                return 1;
            return Math.Max(1, (Math.Max(0, itemCount) + pageSize - 1) / pageSize);
        }

        public static int ClampPage(int page, int itemCount, int pageSize = k_PageSize) =>
            Math.Max(0, Math.Min(page, PageCount(itemCount, pageSize) - 1));

        public static int PageStart(int page, int pageSize = k_PageSize) =>
            Math.Max(0, page) * Math.Max(1, pageSize);

        // The first index not on the page, so a page is [PageStart, PageEnd).
        public static int PageEnd(int page, int itemCount, int pageSize = k_PageSize) =>
            Math.Min(Math.Max(0, itemCount), PageStart(page, pageSize) + Math.Max(1, pageSize));

        public static bool IsOnPage(int index, int page, int itemCount, int pageSize = k_PageSize) =>
            index >= PageStart(page, pageSize) && index < PageEnd(page, itemCount, pageSize);

        public static int ClampIndex(int index, int itemCount) =>
            itemCount <= 0 ? -1 : Math.Max(0, Math.Min(index, itemCount - 1));

        // What the app's Files tab can show. HEIC is left out because Unity can't decode it; the
        // Import button converts HEIC and other image formats to JPEG with ImageIO first.
        public static bool IsSupportedImageFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return false;
            var dot = fileName.LastIndexOf('.');
            if (dot < 0 || dot == fileName.Length - 1)
                return false;
            var extension = fileName.Substring(dot).ToLowerInvariant();
            return extension == ".jpg" || extension == ".jpeg" || extension == ".png";
        }

        // A picture imported from Files keeps its file name; its smaller copy is in .thumbs under the
        // same name. Native import writes both as JPEG.
        public static string ThumbName(string fileName) => fileName;
    }
}
