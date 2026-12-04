using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyManagerNullResponseTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.DeviceLocation).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private ResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryHandler()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new ResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreHandler()
        {
            lock (_cacheLock)
            {
                var client = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null)
                    ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
        }

        [TestCase(false, "{}")]
        [TestCase(true, "{}")]
        [TestCase(false, "{\"data\":null}")]
        [TestCase(true, "{\"data\":null}")]
        [TestCase(false, "{\"data\":[]}")]
        [TestCase(true, "{\"data\":[]}")]
        public async Task AbsentOrEmptyHistoryUsesTheExistingNoHistoryResult(bool asynchronous, string body)
        {
            var result = await Read(asynchronous, body);
            if (asynchronous)
                Assert.That(result, Is.Null);
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Empty);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PopulatedHistoryKeepsPointsAndMetadata(bool asynchronous)
        {
            var result = await Read(asynchronous,
                "{\"data\":[{\"lt\":\"0\",\"ts\":\"123\"},{\"lt\":\"42\"}],\"mmd\":{\"summary\":{\"total_distance\":1.5}}}");
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1.Data.Length, Is.EqualTo(2));
            Assert.That(result.Item1.Data[0].TimeStamp, Is.EqualTo("123"));
            Assert.That(result.Item1.Data[1].Latitude, Is.EqualTo("42"));
            Assert.That(result.Item1.Mmd.Summary.TotalDistance, Is.EqualTo(1.5));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LiteralNullBodyKeepsTheOriginalResult(bool asynchronous)
        {
            var result = await Read(asynchronous, "null");
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Empty);
        }

        [TestCase(false, HttpStatusCode.NotFound, "{}")]
        [TestCase(true, HttpStatusCode.NotFound, "{}")]
        [TestCase(false, HttpStatusCode.OK, "{")]
        [TestCase(true, HttpStatusCode.OK, "{")]
        public async Task FailedRequestKeepsTheOriginalErrorConvention(bool asynchronous, HttpStatusCode status, string body)
        {
            _handler.Status = status;
            var result = await Read(asynchronous, body);
            if (asynchronous)
                Assert.That(result, Is.Null);
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            }
        }

        [TestCase("GetRoute")]
        [TestCase("GetRoutes")]
        [TestCase("UpdateRoute")]
        public void MissingRouteQueryIdentifiesTheArgument(string operation)
        {
            var manager = new Route4MeManager("fixture");
            var error = Assert.Throws<ArgumentNullException>(() =>
            {
                switch (operation)
                {
                    case "GetRoute": manager.GetRoute(null, out _); break;
                    case "GetRoutes": manager.GetRoutes(null, out _); break;
                    case "UpdateRoute": manager.UpdateRoute(null, out _); break;
                    default: throw new ArgumentOutOfRangeException(nameof(operation));
                }
            });
            Assert.That(error.ParamName, Is.EqualTo("routeParameters"));
            Assert.That(_handler.Method, Is.Null);
        }

        [TestCase("GetRoute")]
        [TestCase("GetRoutes")]
        [TestCase("UpdateRoute")]
        public void MissingRouteQueryIdentifiesTheArgumentAsync(string operation)
        {
            var manager = new Route4MeManager("fixture");
            var error = Assert.ThrowsAsync<ArgumentNullException>(async () =>
            {
                switch (operation)
                {
                    case "GetRoute": await manager.GetRouteAsync(null); break;
                    case "GetRoutes": await manager.GetRoutesAsync(null); break;
                    case "UpdateRoute": await manager.UpdateRouteAsync(null); break;
                    default: throw new ArgumentOutOfRangeException(nameof(operation));
                }
            });
            Assert.That(error.ParamName, Is.EqualTo("routeParameters"));
            Assert.That(_handler.Method, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task GetRouteKeepsValidQueries(bool asynchronous)
        {
            _handler.Body = "{\"route_id\":\"route-id\"}";
            var manager = new Route4MeManager("fixture");
            var query = new RouteParametersQuery { RouteId = "route-id" };
            var route = asynchronous ? (await manager.GetRouteAsync(query)).Item1 : manager.GetRoute(query, out _);
            Assert.That(route.RouteId, Is.EqualTo("route-id"));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task GetRoutesKeepsValidQueries(bool asynchronous)
        {
            _handler.Body = "[{\"route_id\":\"route-id\"}]";
            var manager = new Route4MeManager("fixture");
            var query = new RouteParametersQuery { Limit = 1 };
            var routes = asynchronous ? (await manager.GetRoutesAsync(query)).Item1 : manager.GetRoutes(query, out _);
            Assert.That(routes.Length, Is.EqualTo(1));
            Assert.That(routes[0].RouteId, Is.EqualTo("route-id"));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task UpdateRouteKeepsValidQueries(bool asynchronous)
        {
            _handler.Body = "{\"route_id\":\"route-id\"}";
            var manager = new Route4MeManager("fixture");
            var query = new RouteParametersQuery { RouteId = "route-id" };
            var route = asynchronous ? (await manager.UpdateRouteAsync(query)).Item1 : manager.UpdateRoute(query, out _);
            Assert.That(route.RouteId, Is.EqualTo("route-id"));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
        }

        public enum Mutation
        {
            MoveDestination,
            DeleteAvoidanceZone,
            RemoveTerritory,
            RemoveTerritoryByZone
        }

        [Test]
        public async Task RejectedMutationReturnsTheServiceError([Values] Mutation operation, [Values] bool asynchronous)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Body = "{\"errors\":[\"fixture rejection\"]}";
            var result = await Mutate(operation, asynchronous);
            Assert.That(result.Item1, Is.False);
            Assert.That(result.Item2, Does.Contain("fixture rejection"));
        }

        [Test]
        public async Task NullMutationBodyHasNoSuccessfulResult([Values] Mutation operation, [Values] bool asynchronous)
        {
            _handler.Body = "null";
            var result = await Mutate(operation, asynchronous);
            Assert.That(result.Item1, Is.False);
            Assert.That(result.Item2, Is.Empty);
        }

        [Test]
        public async Task MutationPreservesExplicitServiceStatus([Values] Mutation operation, [Values] bool asynchronous, [Values] bool success)
        {
            string field = operation == Mutation.MoveDestination ? "success" : "status";
            _handler.Body = "{\"" + field + "\":" + (success ? "true" : "false") + "}";
            var result = await Mutate(operation, asynchronous);
            Assert.That(result.Item1, Is.EqualTo(success));
            Assert.That(result.Item2, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MoveKeepsTheErrorFromAParsedResponse(bool asynchronous)
        {
            _handler.Body = "{\"success\":false,\"error\":\"move declined\"}";
            var result = await Mutate(Mutation.MoveDestination, asynchronous);
            Assert.That(result.Item1, Is.False);
            Assert.That(result.Item2, Is.EqualTo("move declined"));
        }

        private async Task<Tuple<bool, string>> Mutate(Mutation operation, bool asynchronous)
        {
            var manager = new Route4MeManager("fixture");
            var zone = new AvoidanceZoneQuery { TerritoryId = "zone-id" };
            var territory = new TerritoryQuery { TerritoryId = "territory-id" };
            string error;
            bool value;
            switch (operation)
            {
                case Mutation.MoveDestination:
                    if (asynchronous) return await manager.MoveDestinationToRouteAsync("route-id", 2, 1);
                    value = manager.MoveDestinationToRoute("route-id", 2, 1, out error);
                    break;
                case Mutation.DeleteAvoidanceZone:
                    if (asynchronous) return await manager.DeleteAvoidanceZone(zone);
                    value = manager.DeleteAvoidanceZone(zone, out error);
                    break;
                case Mutation.RemoveTerritory:
                    if (asynchronous) return await manager.RemoveTerritoryAsync(territory);
                    value = manager.RemoveTerritory(territory, out error);
                    break;
                case Mutation.RemoveTerritoryByZone:
                    if (asynchronous) return await manager.RemoveTerritoryAsync(zone);
                    value = manager.RemoveTerritory(zone, out error);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }
            return Tuple.Create(value, error);
        }

        private async Task<Tuple<DeviceLocationHistoryResponse, string>> Read(bool asynchronous, string body)
        {
            _handler.Body = body;
            var manager = new Route4MeManager("fixture");
            var parameters = new GPSParameters { RouteId = "route-id" };
            Tuple<DeviceLocationHistoryResponse, string> result;
            if (asynchronous)
            {
                result = await manager.GetDeviceLocationHistoryAsync(parameters);
            }
            else
            {
                var history = manager.GetDeviceLocationHistory(parameters, out var error);
                result = Tuple.Create(history, error);
            }
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Path, Is.EqualTo("/api/track/get_device_location.php"));
            return result;
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; }
            public HttpMethod Method { get; private set; }
            public string Path { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                Path = request.RequestUri.AbsolutePath;
                var stream = new MemoryStream(Encoding.UTF8.GetBytes(Body));
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StreamContent(stream) });
            }
        }
    }
}