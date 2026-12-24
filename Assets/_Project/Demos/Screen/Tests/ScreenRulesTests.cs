using NUnit.Framework;

namespace CardboardXR.Demos.Screen.Tests
{
    public class ScreenRulesTests
    {
        [TestCase("192.168.1.23", "192.168.1.23", 9090)]
        [TestCase(" 192.168.1.23 ", "192.168.1.23", 9090)]
        [TestCase("192.168.1.23:9000", "192.168.1.23", 9000)]
        [TestCase("my-pc", "my-pc", 9090)]
        [TestCase("my-pc.local:9091", "my-pc.local", 9091)]
        public void AcceptsAnAddressWithAnOptionalPort(string input, string host, int port)
        {
            Assert.IsTrue(ScreenRules.TryParseHostPort(input, out var parsedHost, out var parsedPort));
            Assert.AreEqual(host, parsedHost);
            Assert.AreEqual(port, parsedPort);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("http://192.168.1.23")]
        [TestCase("192.168.1.23/path")]
        [TestCase("192.168.1.23:notaport")]
        [TestCase("192.168.1.23:0")]
        [TestCase("192.168.1.23:65536")]
        [TestCase("192.168.1.23:9090:1")]
        [TestCase("192.168 1.23")]
        public void RejectsMalformedAddresses(string input)
        {
            Assert.IsFalse(ScreenRules.TryParseHostPort(input, out _, out _));
        }

        [Test]
        public void DefaultPortIsOmittedWhenSaved()
        {
            Assert.AreEqual("my-pc", ScreenRules.FormatHostPort("my-pc", 9090));
            Assert.AreEqual("my-pc:9000", ScreenRules.FormatHostPort("my-pc", 9000));
        }

        [Test]
        public void FrameLengthMustFitTheLimit()
        {
            Assert.IsTrue(ScreenRules.IsValidFrameLength(1));
            Assert.IsTrue(ScreenRules.IsValidFrameLength(ScreenRules.k_MaxFrameBytes));
            Assert.IsFalse(ScreenRules.IsValidFrameLength(0));
            Assert.IsFalse(ScreenRules.IsValidFrameLength(-1));
            Assert.IsFalse(ScreenRules.IsValidFrameLength(ScreenRules.k_MaxFrameBytes + 1));
        }
    }
}
