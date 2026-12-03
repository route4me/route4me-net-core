using NUnit.Framework;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class QuerySeparatorTests
    {
        [TestCase(null, "?first=1&second=2")]
        [TestCase("", "?first=1&second=2")]
        [TestCase("example", "?api_key=example&first=1&second=2")]
        public void JoinsParametersAfterTheOptionalApiKey(string key, string expected)
        {
            var query = new GenericParameters();
            query.ParametersCollection.Add("first", "1");
            query.ParametersCollection.Add("second", "2");

            Assert.That(query.Serialize(key), Is.EqualTo(expected));
        }

        [TestCase(null, "?")]
        [TestCase("", "?")]
        [TestCase("example", "?api_key=example")]
        public void PreservesExistingEmptyQueryRepresentation(string key, string expected)
        {
            Assert.That(new GenericParameters().Serialize(key), Is.EqualTo(expected));
        }
    }
}