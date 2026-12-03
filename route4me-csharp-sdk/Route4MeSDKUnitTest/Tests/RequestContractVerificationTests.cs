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

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.PodWorkflows;
using Route4MeSDKLibrary.Managers;

using Order = Route4MeSDK.DataTypes.Order;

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