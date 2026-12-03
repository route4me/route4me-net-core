using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.Internal;
using Route4MeSDKLibrary.DataTypes.V5.PodWorkflows;
using Route4MeSDKLibrary.Managers;

using Address = Route4MeSDK.DataTypes.Address;
using DataObject = Route4MeSDK.DataTypes.DataObject;
using DataObjectRoute = Route4MeSDK.DataTypes.DataObjectRoute;
using Order = Route4MeSDK.DataTypes.Order;
using OrderCustomFieldCreateResponse = Route4MeSDK.DataTypes.OrderCustomFieldCreateResponse;
using RouteParameters = Route4MeSDK.DataTypes.RouteParameters;
using RouteResponse = Route4MeSDK.DataTypes.RouteResponse;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RequestContractVerificationTests
    {
        private const string SourceKey = "unused-source";
        private const string DestinationKey = "unused-destination";
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            // These public APIs have fixed endpoints. Isolate their cached clients so every
            // request is handled in memory, then restore the previous clients after each case.
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClients.Clear();
                foreach (var origin in new[] { R4MEInfrastructureSettings.MainHost, new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority) })
                {
                    _previousClients.Add(origin, _cachedClients[origin]);
                    _cachedClients.Remove(origin);
                }

                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var previous in _previousClients)
                {
                    var testClient = _cachedClients[previous.Key];
                    _cachedClients.Remove(previous.Key);
                    if (previous.Value != null) _cachedClients.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }

                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VehicleLicenseLookupUsesV5AndReturnsTypedResponse(bool useAsync)
        {
            const string vehicleId = "0123456789abcdef0123456789abcdef";
            _handler.ResponseBody = "{\"data\":{\"vehicle\":{\"vehicle_id\":\"" + vehicleId + "\"}}}";
            var manager = new VehicleManagerV5(SourceKey);
            VehicleResponse response;
            if (useAsync)
            {
                var result = await manager.GetVehicleByLicensePlateAsync("AB 123");
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                response = manager.GetVehicleByLicensePlate("AB 123", out var error);
                Assert.That(error, Is.Null);
            }

            AssertV5Request(HttpMethod.Get, "/modules/api/v5.0/vehicles/license");
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["vehicle_license_plate"], Is.EqualTo("AB 123"));
            Assert.That(_handler.Body, Is.Null);
            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data.Vehicle.VehicleId, Is.EqualTo(vehicleId));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task PodWorkflowSendsJsonBodyAndReturnsTypedResponse(bool useAsync, bool update)
        {
            const string workflowGuid = "01234567-89ab-cdef-0123-456789abcdef";
            _handler.ResponseBody = "{\"data\":{\"workflow_guid\":\"" + workflowGuid + "\",\"title\":\"Proof of delivery\"}}";
            var manager = new PodWorkflowManagerV5(SourceKey);
            var workflow = new PodWorkflow
            {
                Title = "Proof of delivery",
                IsEnabled = true,
                RootMemberId = 123,
                DoneActions = new JArray(new JObject { ["type"] = "photo" })
            };
            PodWorkflowResponse response;
            if (useAsync)
            {
                var result = update
                    ? await manager.UpdatePodWorkflowAsync(workflowGuid, workflow)
                    : await manager.CreatePodWorkflowAsync(workflow);
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                ResultResponse error;
                response = update
                    ? manager.UpdatePodWorkflow(workflowGuid, workflow, out error)
                    : manager.CreatePodWorkflow(workflow, out error);
                Assert.That(error, Is.Null);
            }

            AssertV5Request(update ? HttpMethod.Put : HttpMethod.Post,
                "/modules/api/v5.0/workflows" + (update ? "/" + workflowGuid : ""));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var body = JObject.Parse(_handler.Body);
            Assert.That((string)body["title"], Is.EqualTo(workflow.Title));
            Assert.That((bool)body["is_enabled"], Is.True);
            Assert.That((long)body["root_member_id"], Is.EqualTo(workflow.RootMemberId));
            Assert.That(JToken.DeepEquals(body["done_actions"], workflow.DoneActions), Is.True);
            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data.WorkflowGuid, Is.EqualTo(workflowGuid));
            Assert.That(response.Data.Title, Is.EqualTo(workflow.Title));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OrderTransferAcceptsCustomContentHeader(bool useAsync)
        {
            _handler.ResponseBody = "{\"order_id\":42,\"address_1\":\"Example address\",\"root_member_id\":123}";
            var manager = new Route4MeManager(SourceKey);
            var order = new Order { OrderId = 42, Address1 = "Example address", RootMemberId = 123 };
            Order response;
            if (useAsync)
            {
                var result = await manager.TransferOrderToOtherPrimaryAccountAsync(order, DestinationKey);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.TransferOrderToOtherPrimaryAccount(order, DestinationKey, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.Order));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).GetValues("api_key"), Does.Contain(DestinationKey));
            Assert.That(_handler.ContentHeaders["x-api-key"], Is.EqualTo(new[] { SourceKey }));
            var body = JObject.Parse(_handler.Body);
            Assert.That((long)body["order_id"], Is.EqualTo(order.OrderId));
            Assert.That((long)body["root_member_id"], Is.EqualTo(order.RootMemberId));
            Assert.That((string)body["address_1"], Is.EqualTo(order.Address1));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.OrderId, Is.EqualTo(order.OrderId));
            Assert.That(response.Address1, Is.EqualTo(order.Address1));
            // The synchronous content type is tracked separately in issue #252.
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LegacyOptimizationPredictionSendsBodyAndReturnsTypedResponse(bool useAsync)
        {
            _handler.ResponseBody = "{\"time-prediction\":[{\"model\":\"optimization\",\"value\":12,\"unit\":\"seconds\"}]}";
            var manager = new Route4MeManager(SourceKey);
            var parameters = new OptimizationParameters
            {
                Parameters = new RouteParameters { RouteName = "Fixture prediction" },
                Addresses = CreateLegacyAddresses()
            };
            OptimizationTimePrediction response;
            if (useAsync)
            {
                var result = await manager.GetOptimizationPredictionAsync(parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.GetOptimizationPrediction(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Post, R4MEInfrastructureSettings.TimePrediction);
            Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Fixture prediction"));
            AssertLegacyAddressBody(body);
            Assert.That(response, Is.Not.Null);
            Assert.That(response.TimePrediction, Has.Count.EqualTo(1));
            Assert.That(response.TimePrediction[0].Model, Is.EqualTo("optimization"));
            Assert.That(response.TimePrediction[0].Value, Is.EqualTo(12));
            Assert.That(response.TimePrediction[0].Unit, Is.EqualTo("seconds"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LegacyOptimizationUpdateSendsBodyAndReturnsTypedResponse(bool useAsync)
        {
            const string optimizationId = "fixture-optimization";
            _handler.ResponseBody = "{\"optimization_problem_id\":\"fixture-optimization\",\"parameters\":{\"route_name\":\"Fixture optimization\"}}";
            var manager = new Route4MeManager(SourceKey);
            var parameters = new OptimizationParameters
            {
                OptimizationProblemID = optimizationId,
                Parameters = new RouteParameters { RouteName = "Fixture optimization" },
                Addresses = CreateLegacyAddresses()
            };
            DataObject response;
            if (useAsync)
            {
                var result = await manager.UpdateOptimizationAsync(parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.UpdateOptimization(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Put, R4MEInfrastructureSettings.ApiHost);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["optimization_problem_id"], Is.EqualTo(optimizationId));
            Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Fixture optimization"));
            AssertLegacyAddressBody(body);
            Assert.That(response, Is.Not.Null);
            Assert.That(response.OptimizationProblemId, Is.EqualTo(optimizationId));
            Assert.That(response.Parameters.RouteName, Is.EqualTo("Fixture optimization"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LegacyManualResequenceSendsBodyAndReturnsTypedResponse(bool useAsync)
        {
            const string routeId = "fixture-route";
            _handler.ResponseBody = "{\"route_id\":\"fixture-route\",\"addresses\":[{\"route_destination_id\":101,\"sequence_no\":2},{\"route_destination_id\":102,\"sequence_no\":1}]}";
            var manager = new Route4MeManager(SourceKey);
            var parameters = new RouteParametersQuery { RouteId = routeId, ShiftByTimeZone = false };
            var addresses = new[]
            {
                new Address { RouteDestinationId = 101, SequenceNo = 2 },
                new Address { RouteDestinationId = 102, SequenceNo = 1 }
            };
            DataObjectRoute response;
            if (useAsync)
            {
                var result = await manager.ManuallyResequenceRouteAsync(parameters, addresses);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.ManuallyResequenceRoute(parameters, addresses, out var error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Put, R4MEInfrastructureSettings.RouteHost);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["route_id"], Is.EqualTo(routeId));
            Assert.That(body["addresses"].Count(), Is.EqualTo(2));
            Assert.That((long)body["addresses"][0]["route_destination_id"], Is.EqualTo(101));
            Assert.That((int)body["addresses"][0]["sequence_no"], Is.EqualTo(2));
            Assert.That((long)body["addresses"][1]["route_destination_id"], Is.EqualTo(102));
            Assert.That((int)body["addresses"][1]["sequence_no"], Is.EqualTo(1));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.RouteId, Is.EqualTo(routeId));
            Assert.That(response.Addresses.Select(address => address.RouteDestinationId), Is.EqualTo(new long?[] { 101, 102 }));
            Assert.That(response.Addresses.Select(address => address.SequenceNo), Is.EqualTo(new int?[] { 2, 1 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LegacyRouteDestinationAdditionSendsBodyAndReturnsIds(bool useAsync)
        {
            const string routeId = "fixture-route";
            _handler.ResponseBody = "{\"addresses\":[{\"route_destination_id\":801,\"address\":\"Fixture stop A\",\"lat\":1.25,\"lng\":2.5},{\"route_destination_id\":802,\"address\":\"Fixture stop B\",\"lat\":3.75,\"lng\":4.5}]}";
            var manager = new Route4MeManager(SourceKey);
            int[] response;
            if (useAsync)
            {
                var result = await manager.AddRouteDestinationsAsync(routeId, CreateLegacyAddresses(), true);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.AddRouteDestinations(routeId, CreateLegacyAddresses(), true, out var error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Put, R4MEInfrastructureSettings.RouteHost);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["route_id"], Is.EqualTo(routeId));
            Assert.That((bool)body["optimal_position"], Is.True);
            AssertLegacyAddressBody(body);
            Assert.That(response, Is.EqualTo(new[] { 801, 802 }));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task LegacyOrderAdditionSendsBodyAndReturnsTypedResponse(bool useAsync, bool includeParameters)
        {
            const string routeId = "fixture-route";
            _handler.ResponseBody = "{\"route_id\":\"fixture-route\",\"parameters\":{\"route_name\":\"Fixture orders\"}}";
            var manager = new Route4MeManager(SourceKey);
            var query = new RouteParametersQuery { RouteId = routeId, Redirect = true };
            var parameters = new RouteParameters { RouteName = "Fixture orders", RouteDate = 1609459200 };
            RouteResponse response;
            if (useAsync)
            {
                var result = await manager.AddOrdersToRouteAsync(query, CreateLegacyAddresses(), parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                string error;
                response = includeParameters
                    ? manager.AddOrdersToRoute(query, CreateLegacyAddresses(), parameters, out error)
                    : manager.AddOrdersToRoute(query, CreateLegacyAddresses(), out error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Put, R4MEInfrastructureSettings.RouteHost);
            var queryValues = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(queryValues["route_id"], Is.EqualTo(routeId));
            AssertLegacyAddressBody(body);
            if (includeParameters)
            {
                Assert.That(queryValues["redirect"], Is.EqualTo("1"));
                Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Fixture orders"));
                Assert.That((long)body["parameters"]["route_date"], Is.EqualTo(1609459200));
            }
            else
            {
                Assert.That(body["parameters"], Is.Null);
            }
            Assert.That(response, Is.Not.Null);
            Assert.That(response.RouteID, Is.EqualTo(routeId));
            Assert.That(response.Parameters.RouteName, Is.EqualTo("Fixture orders"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LegacyCustomFieldCreationSendsBodyAndReturnsTypedResponse(bool useAsync)
        {
            _handler.ResponseBody = "{\"result\":\"OK\",\"affected\":1,\"data\":{\"order_custom_field_id\":901,\"order_custom_field_name\":\"fixture_field\"}}";
            var manager = new Route4MeManager(SourceKey);
            var parameters = new OrderCustomFieldParameters
            {
                OrderCustomFieldName = "fixture_field",
                OrderCustomFieldLabel = "Fixture field",
                OrderCustomFieldType = "text",
                RootOwnerMemberId = 123,
                OrderCustomFieldTypeInfo = new Dictionary<string, object> { ["short_label"] = "Fixture" }
            };
            OrderCustomFieldCreateResponse response;
            if (useAsync)
            {
                var result = await manager.CreateOrderCustomUserFieldAsync(parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.CreateOrderCustomUserField(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            var body = AssertLegacyJsonRequest(HttpMethod.Post, R4MEInfrastructureSettings.OrderCustomField);
            Assert.That((string)body["order_custom_field_name"], Is.EqualTo("fixture_field"));
            Assert.That((string)body["order_custom_field_label"], Is.EqualTo("Fixture field"));
            Assert.That((string)body["order_custom_field_type"], Is.EqualTo("text"));
            Assert.That((int)body["root_owner_member_id"], Is.EqualTo(123));
            Assert.That((string)body["order_custom_field_type_info"]["short_label"], Is.EqualTo("Fixture"));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.Result, Is.EqualTo("OK"));
            Assert.That(response.Affected, Is.EqualTo(1));
            Assert.That(response.Data.OrderCustomFieldId, Is.EqualTo(901));
            Assert.That(response.Data.OrderCustomFieldName, Is.EqualTo("fixture_field"));
        }

        private static Address[] CreateLegacyAddresses()
        {
            return new[]
            {
                new Address { AddressString = "Fixture stop A", Latitude = 1.25, Longitude = 2.5, OrderId = 701 },
                new Address { AddressString = "Fixture stop B", Latitude = 3.75, Longitude = 4.5, OrderId = 702 }
            };
        }

        private static void AssertLegacyAddressBody(JObject body)
        {
            Assert.That(body["addresses"].Count(), Is.EqualTo(2));
            Assert.That((string)body["addresses"][0]["address"], Is.EqualTo("Fixture stop A"));
            Assert.That((double)body["addresses"][0]["lat"], Is.EqualTo(1.25));
            Assert.That((double)body["addresses"][0]["lng"], Is.EqualTo(2.5));
            Assert.That((long)body["addresses"][0]["order_id"], Is.EqualTo(701));
            Assert.That((string)body["addresses"][1]["address"], Is.EqualTo("Fixture stop B"));
            Assert.That((double)body["addresses"][1]["lat"], Is.EqualTo(3.75));
            Assert.That((double)body["addresses"][1]["lng"], Is.EqualTo(4.5));
            Assert.That((long)body["addresses"][1]["order_id"], Is.EqualTo(702));
        }

        private JObject AssertLegacyJsonRequest(HttpMethod method, string endpoint)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.EqualTo(SourceKey));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Body, Is.Not.Null.And.Not.Empty);
            return JObject.Parse(_handler.Body);
        }

        private void AssertV5Request(HttpMethod method, string path)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.Scheme, Is.EqualTo("https"));
            Assert.That(_handler.Uri.Host, Is.EqualTo("wh.route4me.com"));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path));
            Assert.That(_handler.Headers["Authorization"], Is.EqualTo(new[] { "Bearer " + SourceKey }));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.Null);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int RequestCount { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Body { get; private set; }
            public string MediaType { get; private set; }
            public Dictionary<string, string[]> Headers { get; private set; }
            public Dictionary<string, string[]> ContentHeaders { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Uri = request.RequestUri;
                Method = request.Method;
                Headers = request.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
                if (request.Content != null)
                {
                    Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                    MediaType = request.Content.Headers.ContentType?.MediaType;
                    ContentHeaders = request.Content.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
            }
        }
    }
}