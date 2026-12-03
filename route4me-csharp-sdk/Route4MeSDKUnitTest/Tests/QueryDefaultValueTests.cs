using System.Collections.Specialized;
using System.Web;

using NUnit.Framework;

using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class QueryDefaultValueTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void MatchingBoxedDefaultsAreOmitted(bool numericBooleans)
        {
            var query = Serialize(new DeclaredDefaults(numericBooleans));

            Assert.That(query.AllKeys, Does.Not.Contain("count"));
            Assert.That(query.AllKeys, Does.Not.Contain("enabled"));
            Assert.That(query.AllKeys, Does.Not.Contain("optional_count"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NonDefaultValuesAreEmitted(bool numericBooleans)
        {
            var parameters = new DeclaredDefaults(numericBooleans)
            {
                Count = 8,
                Enabled = true,
                OptionalCount = 10
            };

            var query = Serialize(parameters);

            Assert.That(query["count"], Is.EqualTo("8"));
            Assert.That(query["enabled"], Is.EqualTo(numericBooleans ? "1" : "True"));
            Assert.That(query["optional_count"], Is.EqualTo("10"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmitDefaultValueKeepsMatchingDefaults(bool numericBooleans)
        {
            var query = Serialize(new EmittedDefaults(numericBooleans));

            Assert.That(query["count"], Is.EqualTo("7"));
            Assert.That(query["enabled"], Is.EqualTo(numericBooleans ? "0" : "False"));
        }

        [Test]
        public void StringDefaultsCompareByValue()
        {
            var parameters = new StringDefault
            {
                Mode = new string(new[] { 's', 't', 'a', 'n', 'd', 'a', 'r', 'd' })
            };

            Assert.That(Serialize(parameters).AllKeys, Does.Not.Contain("mode"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("example")]
        public void NullableStringKeepsExistingEmissionRules(string value)
        {
            var query = Serialize(new NullableString { Value = value });

            if (value == null)
                Assert.That(query.AllKeys, Does.Not.Contain("value"));
            else
                Assert.That(query["value"], Is.EqualTo(value));
        }

        [Test]
        public void UnspecifiedDefaultsStillEmitZeroAndFalse()
        {
            var query = Serialize(new UnspecifiedDefaults());

            Assert.That(query["count"], Is.EqualTo("0"));
            Assert.That(query["enabled"], Is.EqualTo("0"));
        }

        [Test]
        public void ExplicitEmissionRetainsNull()
        {
            var query = Serialize(new ExplicitNull());

            Assert.That(query["value"], Is.EqualTo("null"));
        }

        private static NameValueCollection Serialize(GenericParameters parameters)
        {
            return HttpUtility.ParseQueryString(parameters.Serialize("unused"));
        }

        private sealed class DeclaredDefaults : GenericParameters
        {
            public DeclaredDefaults(bool numericBooleans)
            {
                ConvertBooleansToInteger = numericBooleans;
            }

            [HttpQueryMember(Name = "count", DefaultValue = 7, EmitDefaultValue = false)]
            public int Count { get; set; } = 7;

            [HttpQueryMember(Name = "enabled", DefaultValue = false, EmitDefaultValue = false)]
            public bool Enabled { get; set; }

            [HttpQueryMember(Name = "optional_count", DefaultValue = 9, EmitDefaultValue = false)]
            public int? OptionalCount { get; set; } = 9;
        }

        private sealed class EmittedDefaults : GenericParameters
        {
            public EmittedDefaults(bool numericBooleans)
            {
                ConvertBooleansToInteger = numericBooleans;
            }

            [HttpQueryMember(Name = "count", DefaultValue = 7, EmitDefaultValue = true)]
            public int Count { get; set; } = 7;

            [HttpQueryMember(Name = "enabled", DefaultValue = false, EmitDefaultValue = true)]
            public bool Enabled { get; set; }
        }

        private sealed class StringDefault : GenericParameters
        {
            [HttpQueryMember(Name = "mode", DefaultValue = "standard", EmitDefaultValue = false)]
            public string Mode { get; set; }
        }

        private sealed class NullableString : GenericParameters
        {
            [HttpQueryMember(Name = "value", EmitDefaultValue = false)]
            public string Value { get; set; }
        }

        private sealed class UnspecifiedDefaults : GenericParameters
        {
            [HttpQueryMember(Name = "count", EmitDefaultValue = false)]
            public int Count { get; set; }

            [HttpQueryMember(Name = "enabled", EmitDefaultValue = false)]
            public bool Enabled { get; set; }
        }

        private sealed class ExplicitNull : GenericParameters
        {
            [HttpQueryMember(Name = "value", EmitDefaultValue = true)]
            public string Value { get; set; }
        }
    }
}