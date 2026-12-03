using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml.Linq;
using System.Xml.Serialization;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class AccountMemberAliasTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SerializersPreserveExistingMemberIdWireContract(int serializer)
        {
            foreach (var value in new long?[] { null, 0, 123 })
            {
                var legacy = new AccountProfile { Email = "fixture@example.invalid", MemberIId = value };
                var corrected = new AccountProfile { Email = "fixture@example.invalid", MemberId = value };
                var originalJson = Serialize(legacy, serializer);
                var aliasJson = Serialize(corrected, serializer);
                Assert.That(JToken.DeepEquals(JToken.Parse(aliasJson), JToken.Parse(originalJson)), Is.True);
                var body = JObject.Parse(aliasJson);
                Assert.That((string)body["email"], Is.EqualTo("fixture@example.invalid"));
                Assert.That(body.Property("MemberId"), Is.Null);
                Assert.That(body.Property("MemberIId"), Is.Null);
                var includesMember = value.HasValue || serializer == 2;
                Assert.That(CountMemberFields(aliasJson), Is.EqualTo(includesMember ? 1 : 0));
                if (value.HasValue) Assert.That((long)body["member_id"], Is.EqualTo(value.Value));
                else if (includesMember) Assert.That(body["member_id"].Type, Is.EqualTo(JTokenType.Null));
            }
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public void ExistingReadersPopulateBothPropertyNames(bool useNewtonsoft, int state)
        {
            var jsonValue = state == 0 ? "null" : state == 1 ? "0" : "123";
            var json = "{\"member_id\":" + jsonValue + ",\"email\":\"fixture@example.invalid\"}";
            AccountProfile profile;
            if (useNewtonsoft) profile = JsonConvert.DeserializeObject<AccountProfile>(json);
            else
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    profile = (AccountProfile)new DataContractJsonSerializer(typeof(AccountProfile)).ReadObject(stream);
            }
            var expected = state == 0 ? (long?)null : state == 1 ? 0 : 123;
            Assert.That(profile.MemberIId, Is.EqualTo(expected));
            Assert.That(profile.MemberId, Is.EqualTo(expected));
            Assert.That(profile.Email, Is.EqualTo("fixture@example.invalid"));
        }

        [Test]
        public void BothNamesShareTheSameNullableValue()
        {
            var profile = new AccountProfile { MemberIId = 123 };
            Assert.That(profile.MemberId, Is.EqualTo(123));
            profile.MemberId = 456;
            Assert.That(profile.MemberIId, Is.EqualTo(456));
            profile.MemberIId = 0;
            Assert.That(profile.MemberId, Is.Zero);
            profile.MemberId = null;
            Assert.That(profile.MemberIId, Is.Null);
        }

        [Test]
        public void LegacyReaderMetadataIsPreserved()
        {
            var original = typeof(AccountProfile).GetProperty("MemberIId");
            Assert.That(original.PropertyType, Is.EqualTo(typeof(long?)));
            var member = original.GetCustomAttribute<DataMemberAttribute>();
            Assert.That(member.Name, Is.EqualTo("member_id"));
            Assert.That(member.EmitDefaultValue, Is.False);
            Assert.That(original.GetCustomAttribute<IgnoreDataMemberAttribute>(), Is.Null);
            Assert.That(original.GetCustomAttribute<JsonIgnoreAttribute>(), Is.Null);
            var alias = typeof(AccountProfile).GetProperty("MemberId");
            Assert.That(alias.PropertyType, Is.EqualTo(typeof(long?)));
            Assert.That(alias.GetCustomAttribute<DataMemberAttribute>(), Is.Null);
            Assert.That(alias.GetCustomAttribute<IgnoreDataMemberAttribute>(), Is.Not.Null);
            Assert.That(alias.GetCustomAttribute<JsonIgnoreAttribute>(), Is.Not.Null);
        }

        [Test]
        public void SystemTextJsonPreservesOriginalPropertyName()
        {
            var profile = new AccountProfile { MemberId = 123 };
            var json = System.Text.Json.JsonSerializer.Serialize(profile);
            var fields = JObject.Parse(json);
            Assert.That((long)fields["MemberIId"], Is.EqualTo(123));
            Assert.That(fields.Property("MemberId"), Is.Null);
            Assert.That(System.Text.Json.JsonSerializer.Deserialize<AccountProfile>(json).MemberId, Is.EqualTo(123));
        }

        [Test]
        public void XmlSerializerPreservesOriginalPropertyName()
        {
            var serializer = new XmlSerializer(typeof(AccountProfile));
            using (var writer = new StringWriter())
            {
                serializer.Serialize(writer, new AccountProfile { MemberId = 123 });
                var xml = writer.ToString();
                var fields = XDocument.Parse(xml).Root;
                Assert.That(fields.Element("MemberIId").Value, Is.EqualTo("123"));
                Assert.That(fields.Element("MemberId"), Is.Null);
                using (var reader = new StringReader(xml))
                    Assert.That(((AccountProfile)serializer.Deserialize(reader)).MemberId, Is.EqualTo(123));
            }
        }

        private static string Serialize(AccountProfile profile, int serializer)
        {
            switch (serializer)
            {
                case 0: return R4MeUtils.SerializeObjectToJson(profile);
                case 1: return R4MeUtils.SerializeObjectToJson(profile, true);
                case 2: return R4MeUtils.SerializeObjectToJson(profile, false);
                case 3: return R4MeUtils.SerializeObjectToJson(profile, new[] { "member_id" });
                default: return JsonConvert.SerializeObject(profile);
            }
        }

        private static int CountMemberFields(string json)
        {
            var count = 0;
            using (var text = new StringReader(json))
            using (var reader = new JsonTextReader(text))
                while (reader.Read())
                    if (reader.TokenType == JsonToken.PropertyName && (string)reader.Value == "member_id") count++;
            return count;
        }
    }
}