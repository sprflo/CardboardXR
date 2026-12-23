using NUnit.Framework;

namespace CardboardXR.Demos.Photos.Tests
{
    public class PhotosRulesTests
    {
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(12, 1)]
        [TestCase(13, 2)]
        [TestCase(24, 2)]
        [TestCase(25, 3)]
        public void ListsAreCutIntoPagesOfTwelve(int count, int pages)
        {
            Assert.AreEqual(pages, PhotosRules.PageCount(count));
        }

        [TestCase(0, 1)]
        [TestCase(5, 1)]
        [TestCase(6, 2)]
        public void AlbumsAreCutIntoPagesOfFive(int count, int pages)
        {
            Assert.AreEqual(pages, PhotosRules.PageCount(count, PhotosRules.k_AlbumPageSize));
        }

        [TestCase(-5, 0, 0)]
        [TestCase(0, 0, 0)]
        [TestCase(4, 25, 2)]
        [TestCase(99, 25, 2)]
        public void PageIsKeptInsideTheList(int page, int count, int expected)
        {
            Assert.AreEqual(expected, PhotosRules.ClampPage(page, count));
        }

        [TestCase(0, 25, 0, 12)]
        [TestCase(1, 25, 12, 24)]
        [TestCase(2, 25, 24, 25)]
        [TestCase(2, 0, 0, 0)]
        public void EachPageIsAHalfOpenRange(int page, int count, int start, int end)
        {
            Assert.AreEqual(start, PhotosRules.PageStart(page));
            Assert.AreEqual(end, PhotosRules.PageEnd(page, count));
        }

        [Test]
        public void PageIndexTestAgreesWithTheRange()
        {
            Assert.IsTrue(PhotosRules.IsOnPage(12, 1, 25));
            Assert.IsTrue(PhotosRules.IsOnPage(23, 1, 25));
            Assert.IsFalse(PhotosRules.IsOnPage(24, 1, 25));
            Assert.IsFalse(PhotosRules.IsOnPage(11, 1, 25));
            Assert.IsFalse(PhotosRules.IsOnPage(0, 0, 0));
        }

        [Test]
        public void OpenedIndexIsClampedOrMissing()
        {
            Assert.AreEqual(0, PhotosRules.ClampIndex(-1, 25));
            Assert.AreEqual(24, PhotosRules.ClampIndex(99, 25));
            Assert.AreEqual(5, PhotosRules.ClampIndex(5, 25));
            Assert.AreEqual(-1, PhotosRules.ClampIndex(0, 0));
        }

        [TestCase("holiday.jpg", true)]
        [TestCase("holiday.JPEG", true)]
        [TestCase("screenshot.PNG", true)]
        [TestCase("holiday.heic", false)]
        [TestCase("readme.txt", false)]
        [TestCase("noextension", false)]
        [TestCase("trailing.", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void OnlyPicturesUnityCanDecodeShowInFiles(string name, bool supported)
        {
            Assert.AreEqual(supported, PhotosRules.IsSupportedImageFile(name));
        }

        [Test]
        public void ImportedFileKeepsItsNameForTheThumbnail()
        {
            Assert.AreEqual("photo.jpg", PhotosRules.ThumbName("photo.jpg"));
        }
    }
}
