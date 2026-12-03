using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class UpdateInputPreservationTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private UpdateResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new UpdateResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null) _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false, false, TestName = "SyncSchedulePreservesInputOnSuccess")]
        [TestCase(false, true, TestName = "SyncSchedulePreservesInputOnFailure")]
        [TestCase(true, false, TestName = "AsyncScheduleKeepsExistingPayload")]
        public async Task ScheduleInputIsPreserved(bool asynchronous, bool fail)
        {
            var schedule = new Schedule
            {
                ScheduleUid = "caller-schedule",
                Name = "Café schedule",
                ScheduleBlacklist = new[] { "2027-01-01T10:00:00-05:00" },
                ScheduleData = JArray.Parse("[{\"day\":1,\"enabled\":true}]")
            };
            var before = R4MeUtils.SerializeObjectToJson(schedule, true);
            _handler.ReadCallerId = () => schedule.ScheduleUid;
            _handler.Fail = fail;
            _handler.ResponseBody = "{\"data\":[{\"schedule_uid\":\"path-schedule\",\"name\":\"updated schedule\"}]}";
            var manager = new SchedulesManagerV5("unused");
            ScheduleList result;
            ResultResponse error;
            if (asynchronous)
            {
                var response = await manager.UpdateScheduleAsync("path-schedule", schedule);
                result = response.Item1;
                error = response.Item2;
            }
            else
            {
                result = manager.UpdateSchedule("path-schedule", schedule, out error);
            }

            Assert.That(_handler.CallerIdDuringRequest, Is.EqualTo("caller-schedule"));
            Assert.That(R4MeUtils.SerializeObjectToJson(schedule, true), Is.EqualTo(before));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.Schedules + "/path-schedule"));
            var expectedBody = ParseWithoutDates(before);
            if (!asynchronous) expectedBody.Remove("schedule_uid");
            Assert.That(JToken.DeepEquals(ParseWithoutDates(_handler.RequestBody), expectedBody), Is.True);
            if (fail)
            {
                Assert.That(result, Is.Null);
                Assert.That(error.Status, Is.False);
            }
            else
            {
                Assert.That(error, Is.Null);
                Assert.That(result.Data[0].ScheduleUid, Is.EqualTo("path-schedule"));
            }
        }

        [TestCase(false, false, TestName = "SyncCapacityProfilePreservesInputOnSuccess")]
        [TestCase(false, true, TestName = "SyncCapacityProfilePreservesInputOnFailure")]
        [TestCase(true, false, TestName = "AsyncCapacityProfilePreservesInputOnSuccess")]
        [TestCase(true, true, TestName = "AsyncCapacityProfilePreservesInputOnFailure")]
        public async Task CapacityProfileInputIsPreserved(bool asynchronous, bool fail)
        {
            var profile = new VehicleCapacityProfile
            {
                VehicleCapacityProfileId = 42,
                Name = "Café capacity",
                MaxVolume = 12.5,
                MaxWeight = 0,
                MaxItemsNumber = 3,
                CreatedAt = "2027-01-01T10:00:00-05:00"
            };
            var before = R4MeUtils.SerializeObjectToJson(profile, true);
            _handler.ReadCallerId = () => profile.VehicleCapacityProfileId.ToString();
            _handler.Fail = fail;
            _handler.ResponseBody = "{\"data\":{\"vehicle_capacity_profile_id\":42,\"name\":\"updated capacity\"}}";
            var manager = new VehicleManagerV5("unused");
            VehicleCapacityProfileResponse result;
            ResultResponse error;
            if (asynchronous)
            {
                var response = await manager.UpdateVehicleCapacityProfileAsync(profile);
                result = response.Item1;
                error = response.Item2;
            }
            else
            {
                result = manager.UpdateVehicleCapacityProfile(profile, out error);
            }

            Assert.That(_handler.CallerIdDuringRequest, Is.EqualTo("42"));
            Assert.That(R4MeUtils.SerializeObjectToJson(profile, true), Is.EqualTo(before));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method.Method, Is.EqualTo("PATCH"));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.VehicleCapacityProfiles + "/42"));
            var expectedBody = ParseWithoutDates(before);
            expectedBody.Remove("vehicle_capacity_profile_id");
            Assert.That(JToken.DeepEquals(ParseWithoutDates(_handler.RequestBody), expectedBody), Is.True);
            if (fail)
            {
                Assert.That(result, Is.Null);
                Assert.That(error.Status, Is.False);
            }
            else
            {
                Assert.That(error, Is.Null);
                Assert.That(result.Data.VehicleCapacityProfileId, Is.EqualTo(42));
            }
        }

        private static JObject ParseWithoutDates(string json)
        {
            return Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(json, new Newtonsoft.Json.JsonSerializerSettings
            {
                DateParseHandling = Newtonsoft.Json.DateParseHandling.None
            });
        }

        private sealed class UpdateResponseHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public bool Fail { get; set; }
            public Func<string> ReadCallerId { get; set; }
            public string CallerIdDuringRequest { get; private set; }
            public string RequestBody { get; private set; }
            public string MediaType { get; private set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                CallerIdDuringRequest = ReadCallerId();
                Method = request.Method;
                Uri = request.RequestUri;
                MediaType = request.Content.Headers.ContentType.MediaType;
                RequestBody = await request.Content.ReadAsStringAsync();
                if (Fail) throw new InvalidOperationException("fixture failure");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}