using System.Collections.Generic;
using System.Runtime.Serialization;

using NUnit.Framework;

using Route4MeSDK.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class DynamicPropertyCopyTests
    {
        [Test]
        public void UnannotatedPropertiesAreSkipped()
        {
            var destination = new Route4MeDynamicClass();
            var source = new TestProperties { Plain = "unused", Ignored = "unused" };

            destination.CopyPropertiesFromClass(source,
                new List<string> { nameof(TestProperties.Plain), nameof(TestProperties.Ignored) }, out var error);

            Assert.That(error, Is.Empty);
            Assert.That(destination.DynamicProperties, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("value")]
        public void ContinuesToCopyMappedValuesAfterUnannotatedProperty(string value)
        {
            var destination = new Route4MeDynamicClass();
            var source = new TestProperties { Plain = "unused", Mapped = value };

            destination.CopyPropertiesFromClass(source,
                new List<string> { nameof(TestProperties.Plain), nameof(TestProperties.Mapped) }, out var error);

            Assert.That(error, Is.Empty);
            Assert.That(destination.DynamicProperties, Is.EqualTo(new Dictionary<string, object> { { "wire_name", value } }));
        }

        [Test]
        public void ExistingModelAttributesStillUseTheirWireNames()
        {
            var destination = new Route4MeDynamicClass();
            var order = new Order { OrderId = 42, Address1 = "Example address", RootMemberId = 123 };

            destination.CopyPropertiesFromClass(order,
                new List<string> { nameof(Order.OrderId), nameof(Order.Address1), nameof(Order.RootMemberId) }, out var error);

            Assert.That(error, Is.Empty);
            Assert.That(destination.DynamicProperties, Is.EqualTo(new Dictionary<string, object>
            {
                { "order_id", 42L },
                { "address_1", "Example address" },
                { "root_member_id", 123L }
            }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingSourceOrPropertyIsStillSkipped(bool missingSource)
        {
            var destination = new Route4MeDynamicClass();

            destination.CopyPropertiesFromClass(missingSource ? null : new TestProperties(),
                new List<string> { "MissingProperty" }, out var error);

            Assert.That(error, Is.Empty);
            Assert.That(destination.DynamicProperties, Is.Empty);
        }

        [Test]
        public void ExistingDynamicValueIsNotOverwritten()
        {
            var destination = new Route4MeDynamicClass();
            destination.DynamicProperties.Add("wire_name", "original");

            destination.CopyPropertiesFromClass(new TestProperties { Mapped = "replacement" },
                new List<string> { nameof(TestProperties.Mapped) }, out var error);

            Assert.That(error, Is.Empty);
            Assert.That(destination.DynamicProperties["wire_name"], Is.EqualTo("original"));
        }

        private sealed class TestProperties
        {
            public string Plain { get; set; }

            [DataMember(Name = "wire_name")]
            public string Mapped { get; set; }

            [IgnoreDataMember]
            public string Ignored { get; set; }
        }
    }
}