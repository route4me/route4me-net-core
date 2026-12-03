using NUnit.Framework;

using Route4MeSDK;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class DurationFormatTests
    {
        [TestCase("00:00:00", 0)]
        [TestCase("01:00:00", 86400)]
        [TestCase("00:01:00", 3600)]
        [TestCase("00:00:01", 60)]
        [TestCase("12:23:56", 1122960)]
        [TestCase("99:29:69", 8662140)]
        public void ParsesCompleteDurationWithinExistingRanges(string value, int expectedSeconds)
        {
            var seconds = R4MeUtils.DDHHMM2Seconds(value, out var error);

            Assert.That(seconds, Is.EqualTo(expectedSeconds));
            Assert.That(error, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("abc 12:23:56")]
        [TestCase("12:23:56abc")]
        [TestCase("12:23:56:00")]
        [TestCase("12:23:56\n")]
        [TestCase(" 12:23:56")]
        [TestCase("12:23:56 ")]
        [TestCase("012:23:56")]
        [TestCase("1:23:56")]
        [TestCase("12:34:56")]
        [TestCase("12:23:70")]
        [TestCase("\u0661\u0662:23:56")]
        public void InvalidDurationReturnsExistingDiagnosticWithoutThrowing(string value)
        {
            var seconds = R4MeUtils.DDHHMM2Seconds(value, out var error);

            Assert.That(seconds, Is.Null);
            Assert.That(error, Is.EqualTo("Wrong time.Specify the time in the format HH: mm: ss"));
        }
    }
}