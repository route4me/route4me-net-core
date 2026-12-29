using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSdkV5UnitTest.V5
{
    /// <summary>
    ///     Offline tests: every method that deletes the schedules of a route sends
    ///     DELETE /recurring-routes/route-schedules/{route_id}, which keeps the route.
    /// </summary>
    [TestFixture]
    public class RouteScheduleDeleteTests
    {
        private const string RouteId = "0A1B2C3D4E5F60718293A4B5C6D7E8F9";

        private const string ExpectedRequest =
            "DELETE https://wh.route4me.com/modules/api/v5.0/recurring-routes/route-schedules/" + RouteId;

        private Func<HttpMessageHandler> _originalFactory;
        private IDictionary _httpClients;
        private Dictionary<object, object> _originalHttpClients;
        private RecordingHandler _handler;
        private SchedulesManagerV5 _manager;

        [SetUp]
        public void Setup()
        {
            // The SDK keeps one HttpClient per host. Set the existing ones aside, so that these tests can't
            // use a client with network access and other tests can't get the recording one.
            _httpClients = (IDictionary)Type
                .GetType("Route4MeSDKLibrary.HttpClientHolderManager, Route4MeSDKLibrary", true)
                .GetField("HttpClientWrappers", BindingFlags.NonPublic | BindingFlags.Static)
                .GetValue(null);
            _originalHttpClients = new Dictionary<object, object>();
            foreach (DictionaryEntry entry in _httpClients) _originalHttpClients.Add(entry.Key, entry.Value);
            _httpClients.Clear();

            _handler = new RecordingHandler();
            _originalFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;

            _manager = new SchedulesManagerV5("00000000000000000000000000000000");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = _originalFactory;
            _httpClients.Clear();
            foreach (var entry in _originalHttpClients) _httpClients.Add(entry.Key, entry.Value);
        }

        [Test]
        public void DeleteRouteSchedule_KeepsRoute()
        {
            var response = _manager.DeleteRouteSchedule(RouteId, out _);

            AssertOnlyScheduleDeleted(response);
        }

        [Test]
        public async Task DeleteRouteScheduleAsync_KeepsRoute()
        {
            var response = await _manager.DeleteRouteScheduleAsync(RouteId);

            AssertOnlyScheduleDeleted(response.Item1);
        }

#pragma warning disable CS0618 // The tests call the obsolete methods on purpose
        [Test]
        public void DeleteRouteScheduleItems_KeepsRoute()
        {
            var response = _manager.DeleteRouteScheduleItems(RouteId, out _);

            AssertOnlyScheduleDeleted(response);
        }

        [Test]
        public async Task DeleteRouteScheduleItemsAsync_KeepsRoute()
        {
            var response = await _manager.DeleteRouteScheduleItemsAsync(RouteId);

            AssertOnlyScheduleDeleted(response.Item1);
        }
#pragma warning restore CS0618

        private void AssertOnlyScheduleDeleted(StatusResponse response)
        {
            Assert.That(_handler.Requests, Is.EqualTo(new[] { ExpectedRequest }));
            Assert.That(response.Status, Is.True);
        }

        /// <summary>
        ///     Records the requests and answers them itself, so nothing reaches the network.
        /// </summary>
        private class RecordingHandler : HttpMessageHandler
        {
            public readonly List<string> Requests = new List<string>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Requests.Add($"{request.Method} {request.RequestUri.GetLeftPart(UriPartial.Path)}");

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream("{\"status\": true}"u8.ToArray()))
                });
            }
        }
    }
}