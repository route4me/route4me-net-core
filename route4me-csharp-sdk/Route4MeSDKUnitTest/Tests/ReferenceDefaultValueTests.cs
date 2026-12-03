using System;
using System.Reflection;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

using NUnit.Framework;

using Route4MeSDK;

using LegacyAddress = Route4MeSDK.DataTypes.Address;
using LegacyRouteParameters = Route4MeSDK.DataTypes.RouteParameters;
using V5Address = Route4MeSDK.DataTypes.V5.Address;
using V5RouteParameters = Route4MeSDK.DataTypes.V5.RouteParameters;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class ReferenceDefaultValueTests
    {
        [TestCase(typeof(LegacyRouteParameters), false)]
        [TestCase(typeof(LegacyRouteParameters), true)]
        [TestCase(typeof(V5RouteParameters), false)]
        [TestCase(typeof(V5RouteParameters), true)]
        [TestCase(typeof(LegacyAddress), false)]
        [TestCase(typeof(LegacyAddress), true)]
        [TestCase(typeof(V5Address), false)]
        [TestCase(typeof(V5Address), true)]
        public void MissingReferencesUseNullDefaults(Type modelType, bool populateProperties)
        {
            var settings = new JsonSerializerSettings
            {
                DefaultValueHandling = DefaultValueHandling.Populate,
                ContractResolver = populateProperties ? new PopulateReferencesResolver() : new DefaultContractResolver()
            };

            var model = JsonConvert.DeserializeObject("{}", modelType, settings);

            Assert.That(model, Is.Not.Null);
            foreach (var name in PropertyNames(modelType))
                Assert.That(modelType.GetProperty(name).GetValue(model), Is.Null, name);
        }

        [TestCase(typeof(LegacyRouteParameters))]
        [TestCase(typeof(V5RouteParameters))]
        [TestCase(typeof(LegacyAddress))]
        [TestCase(typeof(V5Address))]
        public void NullReferencesFollowTheirOmitDefaultContract(Type modelType)
        {
            var json = JObject.Parse(JsonConvert.SerializeObject(Activator.CreateInstance(modelType)));

            foreach (var name in JsonNames(modelType))
                Assert.That(json.Property(name), Is.Null, name);
        }

        [TestCase(typeof(LegacyRouteParameters))]
        [TestCase(typeof(V5RouteParameters))]
        [TestCase(typeof(LegacyAddress))]
        [TestCase(typeof(V5Address))]
        public void SdkResolverRetainsExplicitNullSerialization(Type modelType)
        {
            var json = JObject.Parse(JsonConvert.SerializeObject(Activator.CreateInstance(modelType),
                new JsonSerializerSettings { ContractResolver = new DataContractResolver() }));

            foreach (var name in JsonNames(modelType))
            {
                Assert.That(json.Property(name), Is.Not.Null, name);
                Assert.That(json[name].Type, Is.EqualTo(JTokenType.Null), name);
            }
        }

        [TestCase(typeof(LegacyRouteParameters))]
        [TestCase(typeof(V5RouteParameters))]
        [TestCase(typeof(LegacyAddress))]
        [TestCase(typeof(V5Address))]
        public void PopulatedReferenceValuesKeepTheirJsonShape(Type modelType)
        {
            var isAddress = modelType == typeof(LegacyAddress) || modelType == typeof(V5Address);
            var payload = isAddress
                ? "{\"tags\":[\"Class A CDL\",\"Forklift\"]}"
                : "{\"bundling\":{\"mode\":1,\"merge_mode\":1,\"mode_params\":[\"zone\"]},\"advanced_constraints\":[],\"depots\":[{\"address_1\":\"Depot\"}]}";
            var model = JsonConvert.DeserializeObject(payload, modelType);
            var json = JObject.Parse(JsonConvert.SerializeObject(model));

            if (isAddress)
            {
                Assert.That(JToken.DeepEquals(json["tags"], JArray.Parse("[\"Class A CDL\",\"Forklift\"]")), Is.True);
            }
            else
            {
                Assert.That((int)json["bundling"]["mode"], Is.EqualTo(1));
                Assert.That((int)json["bundling"]["merge_mode"], Is.EqualTo(1));
                Assert.That((string)json["bundling"]["mode_params"][0], Is.EqualTo("zone"));
                Assert.That(json["advanced_constraints"], Is.TypeOf<JArray>());
                Assert.That((JArray)json["advanced_constraints"], Is.Empty);
                if (modelType == typeof(LegacyRouteParameters))
                    Assert.That((string)json["depots"][0]["address_1"], Is.EqualTo("Depot"));
            }
        }

        private static string[] PropertyNames(Type modelType)
        {
            if (modelType == typeof(LegacyRouteParameters)) return new[] { "Bundling", "AdvancedConstraints", "Depots" };
            if (modelType == typeof(V5RouteParameters)) return new[] { "Bundling", "AdvancedConstraints" };
            return new[] { "Tags" };
        }

        private static string[] JsonNames(Type modelType)
        {
            if (modelType == typeof(LegacyRouteParameters)) return new[] { "bundling", "advanced_constraints", "depots" };
            if (modelType == typeof(V5RouteParameters)) return new[] { "bundling", "advanced_constraints" };
            return new[] { "tags" };
        }

        private sealed class PopulateReferencesResolver : DefaultContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);
                // EmitDefaultValue=false normally overrides a global Populate setting with Ignore.
                // Exercise consumers that explicitly enable Populate for these properties.
                if (member.Name == "Bundling" || member.Name == "AdvancedConstraints" || member.Name == "Depots" || member.Name == "Tags")
                    property.DefaultValueHandling = DefaultValueHandling.Populate;
                return property;
            }
        }
    }
}