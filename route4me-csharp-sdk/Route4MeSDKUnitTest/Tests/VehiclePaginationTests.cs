using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using VehicleParameters = Route4MeSDK.QueryTypes.V5.VehicleParameters;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class VehiclePaginationTests
    {
        private const string VehicleJson = "{\"vehicle_id\":\"fixture-id\",\"vehicle_alias\":\"fixture alias\",\"member_id\":42}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.VehiclePaginated).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ReadsEnvelope(int mode)
        {
            _handler.Json = "{\"data\":[" + VehicleJson + "],\"total\":12,\"error\":[\"fixture warning\"]}";
            var result = await Read(mode);
            AssertVehicle(result);
            if (result.Page != null)
            {
                Assert.That(result.Page.Total, Is.EqualTo(12));
                Assert.That(result.Page.Error, Is.EqualTo(new[] { "fixture warning" }));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ReadsArray(int mode)
        {
            _handler.Json = "[" + VehicleJson + "]";
            var result = await Read(mode);
            AssertVehicle(result);
            if (result.Page != null)
            {
                Assert.That(result.Page.Total, Is.Zero, "An array does not supply an account-wide total.");
                Assert.That(result.Page.Error, Is.Null);
            }
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public async Task ReadsEmptyShapes(int mode, bool envelope)
        {
            _handler.Json = envelope ? "{\"data\":[],\"total\":0}" : "[]";
            var result = await Read(mode);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Vehicles, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(2)]
        public async Task PreservesEnvelopeMetadata(int mode)
        {
            _handler.Json = "{\"data\":[],\"total\":47,\"error\":[\"fixture warning\"],\"unknown\":{\"x\":1}}";
            VehiclesResponse expected;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Json)))
                expected = stream.ReadObjectNew<VehiclesResponse>();
            var result = await Read(mode);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Page.Total, Is.EqualTo(expected.Total));
            Assert.That(result.Page.Error, Is.EqualTo(expected.Error));
            Assert.That(result.Page.ConvertBooleansToInteger, Is.EqualTo(expected.ConvertBooleansToInteger));
            Assert.That(result.Page.ParametersCollection, Is.EqualTo(expected.ParametersCollection));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PreservesJsonNull(int mode)
        {
            _handler.Json = "null";
            var result = await Read(mode);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Vehicles, Is.Null);
            Assert.That(result.Page, Is.Null);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public async Task DoesNotInventData(int mode, bool explicitNull)
        {
            _handler.Json = explicitNull ? "{\"data\":null,\"total\":7}" : "{\"total\":7}";
            var result = await Read(mode);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Vehicles, Is.Null);
            if (mode % 2 == 0) Assert.That(result.Page.Total, Is.EqualTo(7));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PreservesEmptyBodyBehavior(int mode)
        {
            _handler.Json = "";
            var result = await Read(mode);
            Assert.That(result.Vehicles, Is.Null);
            Assert.That(result.Page, Is.Null);
            if (mode % 2 == 0) Assert.That(result.Error, Is.Null);
            else AssertError(result);
        }

        [TestCase(0, 0)]
        [TestCase(0, 1)]
        [TestCase(0, 2)]
        [TestCase(1, 0)]
        [TestCase(1, 1)]
        [TestCase(1, 2)]
        [TestCase(2, 0)]
        [TestCase(2, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 0)]
        [TestCase(3, 1)]
        [TestCase(3, 2)]
        public async Task RejectsMalformedBodies(int mode, int body)
        {
            _handler.Json = new[] { "[", "{\"data\":1}", "\"invalid\"" }[body];
            AssertError(await Read(mode));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task RejectsHttpFailure(int mode)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "{\"data\":[" + VehicleJson + "],\"total\":12}";
            AssertError(await Read(mode));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PreservesExistingFieldReaders(int mode)
        {
            var items = "[{\"VehicleId\":\"different casing\",\"vehicle_alias\":\"2026-12-01T00:00:00Z\"},null]";
            _handler.Json = mode % 2 == 0 ? "{\"data\":" + items + "}" : items;
            Vehicle[] expected;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Json)))
                expected = mode % 2 == 0 ? stream.ReadObjectNew<VehiclesResponse>().Data : stream.ReadObject<Vehicle[]>();
            var result = await Read(mode);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Vehicles, Has.Length.EqualTo(2));
            Assert.That(result.Vehicles[0].VehicleId, Is.EqualTo(expected[0].VehicleId));
            Assert.That(result.Vehicles[0].VehicleAlias, Is.EqualTo(expected[0].VehicleAlias));
            Assert.That(result.Vehicles[1], Is.Null);
        }

        private async Task<ReadResult> Read(int mode)
        {
            var query = new VehicleParameters { Page = 2, PerPage = 13, Show = "all", SearchQuery = "fixture & query", FieldToOrderBy = "vehicle_alias", OrderDirection = "asc" };
            var result = new ReadResult();
            if (mode % 2 == 0)
            {
                result.Page = mode == 0
                    ? new VehicleManagerV5("unused").GetPaginatedVehiclesList(query, out result.Error)
                    : new Route4MeManagerV5("unused").GetPaginatedVehiclesList(query, out result.Error);
                result.Vehicles = result.Page?.Data;
            }
            else
            {
                var response = mode == 1
                    ? await new VehicleManagerV5("unused").GetPaginatedVehiclesListAsync(query)
                    : await new Route4MeManagerV5("unused").GetPaginatedVehiclesListAsync(query);
                result.Vehicles = response.Item1;
                result.Error = response.Item2;
            }
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.VehiclePaginated));
            var fields = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(fields["page"], Is.EqualTo("2"));
            Assert.That(fields["perPage"], Is.EqualTo("13"));
            Assert.That(fields["per_page"], Is.Null);
            Assert.That(fields["show"], Is.EqualTo("all"));
            Assert.That(fields["search_query"], Is.EqualTo("fixture & query"));
            Assert.That(fields["order_by[0][0]"], Is.EqualTo("vehicle_alias"));
            Assert.That(fields["order_by[0][1]"], Is.EqualTo("asc"));
            Assert.That(query.Page, Is.EqualTo(2));
            Assert.That(query.PerPage, Is.EqualTo(13));
            return result;
        }

        private static void AssertVehicle(ReadResult result)
        {
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Vehicles, Has.Length.EqualTo(1));
            Assert.That(result.Vehicles[0].VehicleId, Is.EqualTo("fixture-id"));
            Assert.That(result.Vehicles[0].VehicleAlias, Is.EqualTo("fixture alias"));
            Assert.That(result.Vehicles[0].MemberId, Is.EqualTo(42));
        }

        private static void AssertError(ReadResult result)
        {
            Assert.That(result.Vehicles, Is.Null);
            Assert.That(result.Page, Is.Null);
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Error.Status, Is.False);
            Assert.That(result.Error.Messages, Contains.Key("Error"));
        }

        private sealed class ReadResult
        {
            public VehiclesResponse Page;
            public Vehicle[] Vehicles;
            public ResultResponse Error;
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}