using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ZeroCoordinateSerializationTests
    {
        private static readonly string[] NewtonsoftSerializers =
        {
            "Default", "IgnoreDefaults", "SdkIgnoreNulls", "SdkIncludeNulls", "SdkMandatoryFields"
        };

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void UnsetCoordinatesAreOmitted(string serializer)
        {
            var address = new Address { AddressString = "Unlocated stop" };

            AssertOmitted(Serialize(address, serializer));
            Assert.That(address.ShouldSerializeLatitude(), Is.False);
            Assert.That(address.ShouldSerializeLongitude(), Is.False);
        }

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void ExplicitOriginIsIncluded(string serializer)
        {
            foreach (var address in new[]
            {
                new Address { Latitude = 0, Longitude = 0 },
                new Address { Latitude = 0 },
                new Address { Longitude = 0 }
            })
            {
                AssertCoordinates(Serialize(address, serializer), 0, 0);
                Assert.That(address.ShouldSerializeLatitude(), Is.True);
                Assert.That(address.ShouldSerializeLongitude(), Is.True);
            }
        }

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void MixedCoordinatePairsAreIncluded(string serializer)
        {
            AssertCoordinates(Serialize(new Address { Latitude = 0, Longitude = 12.5 }, serializer), 0, 12.5);
            AssertCoordinates(Serialize(new Address { Latitude = -7.25, Longitude = 0 }, serializer), -7.25, 0);
            AssertCoordinates(Serialize(new Address { Latitude = -7.25, Longitude = 12.5 }, serializer), -7.25, 12.5);
        }

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void CoordinatesResetToOriginRemainIncluded(string serializer)
        {
            var address = new Address { Latitude = 1, Longitude = 2 };
            address.Latitude = 0;
            address.Longitude = 0;

            AssertCoordinates(Serialize(address, serializer), 0, 0);
        }

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void NewtonsoftOriginRoundTripRetainsCoordinates(string serializer)
        {
            var address = JsonConvert.DeserializeObject<Address>("{\"lat\":0,\"lng\":0}");
            var roundTrip = JsonConvert.DeserializeObject<Address>(Serialize(address, serializer).ToString());

            AssertCoordinates(Serialize(roundTrip, serializer), 0, 0);
        }

        [TestCaseSource(nameof(NewtonsoftSerializers))]
        public void NewtonsoftMissingCoordinateRoundTripRetainsOmission(string serializer)
        {
            var address = JsonConvert.DeserializeObject<Address>("{\"address\":\"Unlocated stop\"}");
            var roundTrip = JsonConvert.DeserializeObject<Address>(Serialize(address, serializer).ToString());

            AssertOmitted(Serialize(roundTrip, serializer));
            Assert.That(roundTrip.AddressString, Is.EqualTo("Unlocated stop"));
        }

        // DataContractJsonSerializer does not honor ShouldSerialize or JsonProperty.
        // These cases document the unresolved DataMember omission in issue #167.
        [TestCase(false, 0, 0)]
        [TestCase(true, 0, 0)]
        [TestCase(true, 0, 12.5)]
        [TestCase(true, -7.25, 0)]
        [TestCase(true, -7.25, 12.5)]
        public void DataContractPathStillOmitsEachZeroCoordinate(bool assign, double latitude, double longitude)
        {
            var address = new Address();
            if (assign)
            {
                address.Latitude = latitude;
                address.Longitude = longitude;
            }

            AssertDataContractCoordinates(JObject.Parse(R4MeUtils.SerializeObjectToJson(address)), latitude, longitude);
        }

        [Test]
        public void DataContractRoundTripStillLosesExplicitOrigin()
        {
            var original = new Address { Latitude = 0, Longitude = 0 };
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(R4MeUtils.SerializeObjectToJson(original))))
            {
                var roundTrip = (Address)new DataContractJsonSerializer(typeof(Address)).ReadObject(stream);
                Assert.That(roundTrip.ShouldSerializeLatitude(), Is.False);
                Assert.That(roundTrip.ShouldSerializeLongitude(), Is.False);
                AssertOmitted(Serialize(roundTrip, "Default"));
            }
        }

        public enum CollectionLocation { Stops, Depots, NestedDepots, MixedNestedDepots, AllCollections, OtherDepotData, CustomDepot }

        [Test]
        public async Task LegacyOptimizationPreservesSuppliedCoordinatesAndUnrelatedFields(
            [Values] bool useAsync, [Values] bool includeOrigin, [Values] CollectionLocation location)
        {
            await WithCapturedRequest(async handler =>
            {
                var manager = new Route4MeManager("unused-offline-key");
                const decimal precise = 1234567890123456789.123456789m;
                var points = new[]
                {
                    new Address { AddressString = "Unlocated stop", Alias = "2026-12-03T09:00:00+00:00" },
                    includeOrigin ? new Address { Latitude = 0, Longitude = 0 } : new Address(),
                    new Address { Latitude = includeOrigin ? 0 : 1, Longitude = 12.5 },
                    new Address { Latitude = -7.25, Longitude = includeOrigin ? 0 : 2 },
                    JsonConvert.DeserializeObject<Address>(includeOrigin ? "{\"lat\":0,\"lng\":0}" : "{}"),
                    null
                };
                var parameters = new OptimizationParameters { Parameters = new RouteParameters { RouteName = "Offline route" } };
                if (location == CollectionLocation.Stops || location == CollectionLocation.AllCollections)
                    parameters.Addresses = points;
                if (location == CollectionLocation.Depots || location == CollectionLocation.AllCollections || location == CollectionLocation.OtherDepotData)
                    parameters.Depots = points;
                if (location == CollectionLocation.NestedDepots) parameters.Parameters.Depots = points;
                if (location == CollectionLocation.MixedNestedDepots || location == CollectionLocation.AllCollections)
                {
                    var mixed = new object[points.Length + 2];
                    Array.Copy(points, mixed, points.Length);
                    mixed[points.Length] = "2026-12-03T09:00:00+00:00";
                    mixed[points.Length + 1] = precise;
                    parameters.Parameters.Depots = mixed;
                }

                if (location == CollectionLocation.OtherDepotData)
                    parameters.Parameters.Depots = new object[] { "label\r\n{\"lat\":2}", precise };

                if (location == CollectionLocation.CustomDepot)
                {
                    var custom = new MultilineDepot();
                    if (includeOrigin) custom.Latitude = 0;
                    points[1] = custom;
                    parameters.Depots = points;
                }

                DataObject response;
                if (useAsync)
                {
                    var result = await manager.RunOptimizationAsync(parameters);
                    Assert.That(result.Item2, Is.Empty);
                    response = result.Item1;
                }
                else
                {
                    response = manager.RunOptimization(parameters, out var error);
                    Assert.That(error, Is.Empty);
                }

                Assert.That(response.OptimizationProblemId, Is.EqualTo("offline-optimization"));
                AssertCoordinates(Serialize(response.Addresses[0], "Default"), 0, 0);
                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.ApiHost));
                Assert.That(handler.MediaType, Is.EqualTo("application/json"));
                JObject body;
                using (var reader = new JsonTextReader(new StringReader(handler.Body)))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.FloatParseHandling = FloatParseHandling.Decimal;
                    body = JObject.Load(reader);
                }
                Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Offline route"));
                if (parameters.Addresses != null) AssertPointArray((JArray)body["addresses"], includeOrigin, 6);
                else Assert.That(body.Property("addresses"), Is.Null);
                if (parameters.Depots != null) AssertPointArray((JArray)body["depots"], includeOrigin, 6);
                else Assert.That(body.Property("depots"), Is.Null);
                if (location == CollectionLocation.CustomDepot)
                {
                    var custom = (JObject)body["depots"][1];
                    Assert.That(custom.First.Path, Does.EndWith(".__type"));
                    Assert.That((decimal)custom["cost"], Is.EqualTo(precise));
                    Assert.That(handler.Body, Does.Contain(MultilineDepotConverter.Fields));
                }
                if (location == CollectionLocation.OtherDepotData)
                {
                    var metadata = (JArray)body["parameters"]["depots"];
                    Assert.That(metadata.Count, Is.EqualTo(2));
                    Assert.That((string)metadata[0], Is.EqualTo("label\r\n{\"lat\":2}"));
                    Assert.That((decimal)metadata[1], Is.EqualTo(precise));
                }
                else if (parameters.Parameters.Depots != null)
                {
                    var nested = (JArray)body["parameters"]["depots"];
                    AssertPointArray(nested, includeOrigin, parameters.Parameters.Depots.Length);
                    if (nested.Count > 6)
                    {
                        Assert.That((string)nested[6], Is.EqualTo("2026-12-03T09:00:00+00:00"));
                        Assert.That((decimal)nested[7], Is.EqualTo(precise));
                    }
                }
                else Assert.That(((JObject)body["parameters"]).Property("depots"), Is.Null);
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OptimizationSerializationFailureMatchesTheExistingRequestHelper(bool useAsync)
        {
            await WithCapturedRequest(async handler =>
            {
                var manager = new Route4MeManager("unused-offline-key");
                var parameters = new OptimizationParameters
                {
                    Addresses = new Address[] { new UnserializableAddress { Latitude = 0, Longitude = 0 } }
                };
                var baseline = manager.GetJsonObjectFromAPI<DataObject>(parameters,
                    R4MEInfrastructureSettings.ApiHost, HttpMethodType.Post, out var baselineError);
                Assert.That(baseline, Is.Null);
                Assert.That(baselineError, Is.Not.Null.And.Not.Empty);

                DataObject response;
                string error;
                if (useAsync)
                {
                    var result = await manager.RunOptimizationAsync(parameters);
                    response = result.Item1;
                    error = result.Item2;
                }
                else
                {
                    response = manager.RunOptimization(parameters, out error);
                }

                Assert.That(response, Is.Null);
                Assert.That(error, Is.EqualTo(baselineError));
                Assert.That(handler.RequestCount, Is.Zero);
            });
        }

        public enum LegacyWrite { RouteUpdate, RouteDestinations, OptimizationDestinations, RouteOrders, OptimizationOrders, HybridDepots, Territories }

        [Test]
        public async Task LegacyWritesPreserveSuppliedCoordinates([Values] LegacyWrite operation, [Values] bool useAsync)
        {
            await WithCapturedRequest(async handler =>
            {
                var manager = new Route4MeManager("unused-offline-key");
                var points = new[]
                {
                    new Address { AddressString = "Origin", Latitude = 0, Longitude = 0 },
                    new Address { AddressString = "Unlocated" },
                    new Address { Latitude = 0, Longitude = 12.5 },
                    new Address { Latitude = -7.25, Longitude = 0 }
                };
                var route = new RouteParametersQuery { RouteId = "offline-route" };
                var optimization = new OptimizationParameters { OptimizationProblemID = "offline-optimization" };
                var options = new RouteParameters { RouteName = "Offline route" };
                var endpoint = R4MEInfrastructureSettings.RouteHost;
                var method = HttpMethod.Put;
                var field = "addresses";
                object response;
                string error;
                switch (operation)
                {
                    case LegacyWrite.RouteUpdate:
                        route.Addresses = points;
                        route.Depots = points;
                        response = useAsync ? (await manager.UpdateRouteAsync(route)).Item1 : manager.UpdateRoute(route, out error);
                        break;
                    case LegacyWrite.RouteDestinations:
                        response = useAsync ? (await manager.AddRouteDestinationsAsync(route.RouteId, points)).Item1 :
                            manager.AddRouteDestinations(route.RouteId, points, out error);
                        Assert.That(response, Is.EqualTo(new[] { 7 }));
                        break;
                    case LegacyWrite.OptimizationDestinations:
                        endpoint = R4MEInfrastructureSettings.ApiHost;
                        response = useAsync ? (await manager.AddOptimizationDestinationsAsync(optimization.OptimizationProblemID, points)).Item1 :
                            manager.AddOptimizationDestinations(optimization.OptimizationProblemID, points, out error);
                        Assert.That(response, Is.EqualTo(new long?[] { 7 }));
                        break;
                    case LegacyWrite.RouteOrders:
                        response = useAsync ? (await manager.AddOrdersToRouteAsync(route, points, options)).Item1 :
                            manager.AddOrdersToRoute(route, points, options, out error);
                        break;
                    case LegacyWrite.OptimizationOrders:
                        endpoint = R4MEInfrastructureSettings.ApiHost;
                        response = useAsync ? (await manager.AddOrdersToOptimizationAsync(optimization, points, options)).Item1 :
                            manager.AddOrdersToOptimization(optimization, points, options, out error);
                        break;
                    case LegacyWrite.HybridDepots:
                        endpoint = R4MEInfrastructureSettings.HybridDepots;
                        method = HttpMethod.Post;
                        field = "new_depots";
                        var hybrid = new HybridDepotParameters { OptimizationProblemId = optimization.OptimizationProblemID, NewDepots = points };
                        response = useAsync ? (await manager.AddDepotsToHybridOptimizationAsync(hybrid)).Item1 :
                            manager.AddDepotsToHybridOptimization(hybrid, out error);
                        Assert.That(response, Is.EqualTo(true));
                        break;
                    case LegacyWrite.Territories:
                        endpoint = R4MEInfrastructureSettings.ApiHost;
                        method = HttpMethod.Post;
                        optimization.Addresses = points;
                        handler.ResponseBody = "[" + handler.ResponseBody + "]";
                        response = useAsync ? (await manager.RunOptimizationByOrderTerritoriesAsync(optimization)).Item1 :
                            manager.RunOptimizationByOrderTerritories(optimization, out error);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(operation));
                }

                Assert.That(response, Is.Not.Null);
                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(method));
                Assert.That(handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
                Assert.That(handler.MediaType, Is.EqualTo("application/json"));
                var body = JObject.Parse(handler.Body);
                var locations = (JArray)body[field];
                Assert.That(locations.Count, Is.EqualTo(points.Length));
                AssertCoordinates((JObject)locations[0], 0, 0);
                Assert.That((string)locations[0]["address"], Is.EqualTo("Origin"));
                AssertOmitted((JObject)locations[1]);
                AssertCoordinates((JObject)locations[2], 0, 12.5);
                AssertCoordinates((JObject)locations[3], -7.25, 0);
                if (operation == LegacyWrite.RouteUpdate)
                    Assert.That(JToken.DeepEquals(locations, body["depots"]), Is.True);
                if (operation == LegacyWrite.RouteOrders || operation == LegacyWrite.OptimizationOrders)
                    Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Offline route"));
            });
        }

        [Test]
        public async Task RouteUpdateRetainsNestedAddressMetadata([Values] bool useAsync, [Values] bool includeOrigin)
        {
            await WithCapturedRequest(async handler =>
            {
                object metadata = "offline-value";
                const int levels = 72;
                for (var i = 0; i < levels; i++) metadata = new[] { metadata };
                var point = new Address();
                if (includeOrigin) point.Latitude = 0;
                var request = new RouteParametersQuery
                {
                    RouteId = "offline-route",
                    Addresses = new Address[] { point, new AddressWithMetadata { Metadata = metadata } }
                };

                var manager = new Route4MeManager("unused-offline-key");
                string error;
                DataObjectRoute response;
                if (useAsync)
                {
                    var result = await manager.UpdateRouteAsync(request);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.UpdateRoute(request, out error);
                Assert.That(error, Is.Empty);
                Assert.That(response, Is.Not.Null);
                Assert.That(handler.RequestCount, Is.EqualTo(1));

                using (var reader = new JsonTextReader(new StringReader(handler.Body)) { MaxDepth = levels + 10 })
                {
                    var addresses = (JArray)JObject.Load(reader)["addresses"];
                    if (includeOrigin) AssertCoordinates((JObject)addresses[0], 0, 0);
                    else AssertOmitted((JObject)addresses[0]);
                    var nested = addresses[1]["metadata"];
                    for (var i = 0; i < levels; i++)
                    {
                        Assert.That(nested, Is.TypeOf<JArray>());
                        Assert.That(((JArray)nested).Count, Is.EqualTo(1));
                        nested = nested[0];
                    }
                    Assert.That((string)nested, Is.EqualTo("offline-value"));
                }
            });
        }

        [DataContract]
        private sealed class AddressWithMetadata : Address
        {
            [DataMember(Name = "metadata")]
            public object Metadata { get; set; }
        }

        private static async Task WithCapturedRequest(Func<CaptureHandler, Task> action)
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            var cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var origin = new Uri(R4MEInfrastructureSettings.ApiHost).GetLeftPart(UriPartial.Authority);
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            object previousClient;
            using (var handler = new CaptureHandler())
            {
                lock (cacheLock)
                {
                    previousClient = cache[origin];
                    cache.Remove(origin);
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                }

                try
                {
                    await action(handler);
                }
                finally
                {
                    lock (cacheLock)
                    {
                        var testClient = cache[origin];
                        cache.Remove(origin);
                        if (previousClient != null) cache.Add(origin, previousClient);
                        Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                        if (testClient != null)
                            ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                    }
                }
            }
        }

        [DataContract]
        [JsonConverter(typeof(MultilineDepotConverter))]
        private sealed class MultilineDepot : Address
        {
        }

        public sealed class MultilineDepotConverter : JsonConverter
        {
            public const string Fields = "\r\n\"__type\":\"fixture\",\n\"label\":\"😀 }\",\r\"cost\":1234567890123456789.123456789";

            public override bool CanConvert(Type objectType) => objectType == typeof(MultilineDepot);
            public override bool CanRead => false;
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
                writer.WriteRawValue("{" + Fields + "}");
            public override object ReadJson(JsonReader reader, Type type, object value, JsonSerializer serializer) =>
                throw new NotSupportedException();
        }

        [DataContract]
        private sealed class UnserializableAddress : Address
        {
            [DataMember(Name = "unserializable")]
            public string Unserializable => throw new InvalidOperationException("Cannot serialize the fixture address.");
        }

        private static void AssertPointArray(JArray addresses, bool includeOrigin, int count)
        {
            Assert.That(addresses.Count, Is.EqualTo(count));
            AssertOmitted((JObject)addresses[0]);
            Assert.That((string)addresses[0]["address"], Is.EqualTo("Unlocated stop"));
            Assert.That((string)addresses[0]["alias"], Is.EqualTo("2026-12-03T09:00:00+00:00"));
            if (includeOrigin)
            {
                AssertCoordinates((JObject)addresses[1], 0, 0);
                AssertCoordinates((JObject)addresses[4], 0, 0);
            }
            else
            {
                AssertOmitted((JObject)addresses[1]);
                AssertOmitted((JObject)addresses[4]);
            }

            AssertCoordinates((JObject)addresses[2], includeOrigin ? 0 : 1, 12.5);
            AssertCoordinates((JObject)addresses[3], -7.25, includeOrigin ? 0 : 2);
            Assert.That(addresses[5].Type, Is.EqualTo(JTokenType.Null));
        }

        private static JObject Serialize(Address address, string serializer)
        {
            switch (serializer)
            {
                case "Default":
                    return JObject.Parse(JsonConvert.SerializeObject(address));
                case "IgnoreDefaults":
                    return JObject.Parse(JsonConvert.SerializeObject(address, new JsonSerializerSettings
                    {
                        DefaultValueHandling = DefaultValueHandling.Ignore
                    }));
                case "SdkIgnoreNulls":
                    return JObject.Parse(R4MeUtils.SerializeObjectToJson(address, true));
                case "SdkIncludeNulls":
                    return JObject.Parse(R4MeUtils.SerializeObjectToJson(address, false));
                case "SdkMandatoryFields":
                    return JObject.Parse(R4MeUtils.SerializeObjectToJson(address, new string[0]));
                default:
                    throw new ArgumentOutOfRangeException(nameof(serializer));
            }
        }

        private static void AssertOmitted(JObject json)
        {
            Assert.That(json.Property("lat"), Is.Null);
            Assert.That(json.Property("lng"), Is.Null);
        }

        private static void AssertCoordinates(JObject json, double latitude, double longitude)
        {
            Assert.That(json.Property("lat"), Is.Not.Null);
            Assert.That(json.Property("lng"), Is.Not.Null);
            Assert.That((double)json["lat"], Is.EqualTo(latitude));
            Assert.That((double)json["lng"], Is.EqualTo(longitude));
        }

        private static void AssertDataContractCoordinates(JObject json, double latitude, double longitude)
        {
            if (latitude == 0) Assert.That(json.Property("lat"), Is.Null);
            else Assert.That((double)json["lat"], Is.EqualTo(latitude));
            if (longitude == 0) Assert.That(json.Property("lng"), Is.Null);
            else Assert.That((double)json["lng"], Is.EqualTo(longitude));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; } = "{\"status\":true,\"optimization_problem_id\":\"offline-optimization\",\"addresses\":[{\"address\":\"Origin\",\"route_destination_id\":7,\"lat\":0,\"lng\":0}]}";
            public int RequestCount { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Body { get; private set; }
            public string MediaType { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Uri = request.RequestUri;
                Method = request.Method;
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                MediaType = request.Content.Headers.ContentType?.MediaType;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
            }
        }
    }
}