using System.Collections.Generic;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using LegacyContact = Route4MeSDK.DataTypes.AddressBookContact;
using MultipleContact = Route4MeSDK.DataTypes.V5.AddressBookContactMultiple;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class CustomDataClearingTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ClrArraysClearExistingData(bool multiple)
        {
            var contact = CreateContact(multiple);
            foreach (var array in new object[] { new object[0], new string[0], new[] { 1 }, new object[1, 1] })
            {
                Assign(contact, new Dictionary<string, string> { { "old", "value" } });
                Assign(contact, array);

                Assert.That(Read(contact), Is.Null, array.GetType().Name);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void JsonArraysClearExistingData(bool multiple)
        {
            var contact = CreateContact(multiple);
            foreach (var array in new[] { new JArray(), new JArray("old") })
            {
                Assign(contact, new Dictionary<string, string> { { "old", "value" } });
                Assign(contact, array);

                Assert.That(Read(contact), Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReplacingJsonWithEmptyArrayClearsExistingData(bool multiple)
        {
            var contact = CreateContact(multiple);
            Assign(contact, new Dictionary<string, string> { { "old", "value" } });

            JsonConvert.PopulateObject("{\"address_custom_data\":[]}", contact,
                new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });

            Assert.That(Read(contact), Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NullStillClearsExistingData(bool multiple)
        {
            var contact = CreateContact(multiple);
            Assign(contact, new Dictionary<string, string> { { "old", "value" } });
            Assign(contact, null);

            Assert.That(Read(contact), Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ObjectInputsRetainExistingBehavior(bool multiple)
        {
            var contact = CreateContact(multiple);
            var dictionary = new Dictionary<string, string> { { "key", "value" } };
            Assign(contact, dictionary);
            Assert.That(Read(contact), Is.SameAs(dictionary));

            Assign(contact, JObject.Parse("{\"replacement\":\"data\"}"));
            var replacement = Read(contact);
            Assert.That(replacement, Is.EqualTo(new Dictionary<string, string> { { "replacement", "data" } }));

            Assign(contact, "unsupported scalar");
            Assert.That(Read(contact), Is.SameAs(replacement));
        }

        private static object CreateContact(bool multiple)
        {
            return multiple ? (object)new MultipleContact() : new LegacyContact();
        }

        private static void Assign(object contact, object value)
        {
            contact.GetType().GetProperty("AddressCustomData").SetValue(contact, value);
        }

        private static object Read(object contact)
        {
            return contact.GetType().GetProperty("AddressCustomData").GetValue(contact);
        }
    }
}